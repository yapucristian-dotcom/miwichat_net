using Dapper;
using Microsoft.Extensions.Options;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Infrastructure.Archivos;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class ChatRepositorio : IChatRepositorio
{
    private readonly IDbConnectionFactory _db;
    private readonly UsuarioLector _lector;
    private readonly MediosOptions _medios;
    public ChatRepositorio(IDbConnectionFactory db, IOptions<MediosOptions> medios)
    {
        _db = db;
        _medios = medios.Value;
        _lector = new UsuarioLector(db);
    }

    public async Task<IReadOnlyList<ConversacionDto>> ListarAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<ConversacionFila>(
            """
            SELECT c.id, c.tipo::text AS tipo, c.titulo, c.ultimo_mensaje_at, c.sala_id, s.nombre AS sala_nombre,
                   otro.usuario_id AS otro_id,
                   (SELECT COUNT(*) FROM mensajes m
                     WHERE m.conversacion_id = c.id AND m.usuario_id <> @usuarioId
                       AND m.id > COALESCE(pc.ultimo_mensaje_leido_id, 0)) AS no_leidos
            FROM participantes_conversacion pc
            JOIN conversaciones c ON c.id = pc.conversacion_id
            LEFT JOIN salas s ON s.id = c.sala_id
            LEFT JOIN LATERAL (
                SELECT pc2.usuario_id
                FROM participantes_conversacion pc2
                WHERE pc2.conversacion_id = c.id AND pc2.usuario_id <> @usuarioId AND pc2.salido_at IS NULL
                ORDER BY pc2.id
                LIMIT 1
            ) otro ON TRUE
            WHERE pc.usuario_id = @usuarioId AND pc.salido_at IS NULL AND pc.oculto = FALSE
            ORDER BY c.ultimo_mensaje_at DESC NULLS LAST, c.id DESC
            """,
            new { usuarioId });
        var lista = new List<ConversacionDto>();
        foreach (var fila in filas)
        {
            lista.Add(await ArmarAsync(cn, fila, usuarioId, cancellationToken));
        }

        return lista;
    }

    public async Task<ConversacionDto> AbrirPrivadaAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await AsegurarContactoAsync(usuarioId, otroId, cancellationToken);
        var ids = new[] { usuarioId, otroId }.Order().ToArray();
        var clave = $"{ids[0]}:{ids[1]}";
        await using var cn = await _db.OpenAsync(cancellationToken);
        var existente = await cn.ExecuteScalarAsync<long?>("SELECT id FROM conversaciones WHERE clave_privada = @clave", new { clave });
        if (existente is null)
        {
            existente = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO conversaciones (tipo, clave_privada) VALUES ('privada', @clave) RETURNING id",
                new { clave });
            await cn.ExecuteAsync(
                "INSERT INTO participantes_conversacion (conversacion_id, usuario_id, rol) VALUES (@id, @usuarioId, 'miembro'), (@id, @otroId, 'miembro')",
                new { id = existente, usuarioId, otroId });
        }
        else
        {
            await cn.ExecuteAsync("UPDATE participantes_conversacion SET salido_at = NULL, oculto = FALSE WHERE conversacion_id = @id AND (usuario_id = @usuarioId OR usuario_id = @otroId)", new { id = existente, usuarioId, otroId });
        }

        return await ObtenerAsync(usuarioId, existente.Value, cancellationToken);
    }

    public async Task<ConversacionDto> ObtenerAsync(long usuarioId, long conversacionId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await AsegurarParticipanteAsync(cn, usuarioId, conversacionId);
        var fila = await cn.QuerySingleAsync<ConversacionFila>(
            """
            SELECT c.id, c.tipo::text AS tipo, c.titulo, c.ultimo_mensaje_at, c.sala_id, s.nombre AS sala_nombre,
                   otro.usuario_id AS otro_id, 0 AS no_leidos
            FROM conversaciones c
            LEFT JOIN salas s ON s.id = c.sala_id
            LEFT JOIN LATERAL (
                SELECT pc2.usuario_id
                FROM participantes_conversacion pc2
                WHERE pc2.conversacion_id = c.id AND pc2.usuario_id <> @usuarioId AND pc2.salido_at IS NULL
                ORDER BY pc2.id
                LIMIT 1
            ) otro ON TRUE
            WHERE c.id = @conversacionId
            """,
            new { usuarioId, conversacionId });
        return await ArmarAsync(cn, fila, usuarioId, cancellationToken);
    }

    public async Task<MensajesPaginaDto> MensajesAsync(long usuarioId, long conversacionId, long? antesId, CancellationToken cancellationToken)
    {
        var conversacion = await ObtenerAsync(usuarioId, conversacionId, cancellationToken);
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = (await cn.QueryAsync<MensajeFila>(
            """
            SELECT m.id, m.conversacion_id, m.usuario_id, m.tipo::text AS tipo, m.contenido, m.archivo_url, m.nombre_archivo,
                   m.mime_type, m.tamano_bytes, m.duracion_segundos, m.mensaje_responde_id, m.editado, m.creado_at,
                   u.nombre_usuario,
                   EXISTS (SELECT 1 FROM lecturas_mensaje l WHERE l.mensaje_id = m.id AND l.usuario_id <> m.usuario_id) AS leido
            FROM mensajes m JOIN usuarios u ON u.id = m.usuario_id
            WHERE m.conversacion_id = @conversacionId AND m.eliminado = FALSE
              AND (@antesId IS NULL OR m.id < @antesId)
            ORDER BY m.id DESC LIMIT 31
            """,
            new { conversacionId, antesId })).ToArray();
        var tieneMas = filas.Length > 30;
        var pagina = filas.Take(30).Reverse().Select(MapearMensaje).ToArray();
        return new MensajesPaginaDto
        {
            Conversacion = conversacion,
            Mensajes = pagina,
            Meta = new MetaMensajesDto { TieneMas = tieneMas, SiguienteAntesId = tieneMas ? pagina.FirstOrDefault()?.Id : null }
        };
    }

    public async Task<MensajeDto> EnviarAsync(long usuarioId, long conversacionId, string? contenido, string tipo, ArchivoGuardado? archivo, long? respondeId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await AsegurarParticipanteAsync(cn, usuarioId, conversacionId);
        if (contenido is { Length: > 4000 }) throw new ValidationException("contenido", "El mensaje es demasiado largo.");
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO mensajes (conversacion_id, usuario_id, tipo, contenido, archivo_url, nombre_archivo, mime_type, tamano_bytes, disco, ruta_almacenamiento, duracion_segundos, mensaje_responde_id)
            VALUES (@conversacionId, @usuarioId, @tipo::tipo_mensaje, @contenido, @url, @nombre, @mime, @tamano, COALESCE(@disco, 'local'), @ruta, @duracion, @respondeId)
            RETURNING id
            """,
            new
            {
                conversacionId,
                usuarioId,
                tipo,
                contenido,
                url = archivo?.Url,
                nombre = archivo?.NombreArchivo,
                mime = archivo?.MimeType,
                tamano = archivo?.TamanoBytes,
                disco = archivo?.Disco,
                ruta = archivo?.Ruta,
                duracion = archivo?.DuracionSegundos,
                respondeId
            });
        await cn.ExecuteAsync("UPDATE conversaciones SET ultimo_mensaje_id = @id, ultimo_mensaje_at = NOW(), actualizado_at = NOW() WHERE id = @conversacionId", new { id, conversacionId });
        await cn.ExecuteAsync("UPDATE participantes_conversacion SET oculto = FALSE, archivado = FALSE WHERE conversacion_id = @conversacionId AND salido_at IS NULL", new { conversacionId });
        var fila = await cn.QuerySingleAsync<MensajeFila>(
            """
            SELECT m.id, m.conversacion_id, m.usuario_id, m.tipo::text AS tipo, m.contenido, m.archivo_url, m.nombre_archivo,
                   m.mime_type, m.tamano_bytes, m.duracion_segundos, m.mensaje_responde_id, m.editado, m.creado_at,
                   u.nombre_usuario, FALSE AS leido
            FROM mensajes m JOIN usuarios u ON u.id = m.usuario_id WHERE m.id = @id
            """,
            new { id });
        return MapearMensaje(fila);
    }

    public async Task<MensajeDto> MarcarLeidoAsync(long usuarioId, long mensajeId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var mensaje = await cn.QuerySingleOrDefaultAsync<MensajeFila>(
            """
            SELECT m.id, m.conversacion_id, m.usuario_id, m.tipo::text AS tipo, m.contenido, m.archivo_url, m.nombre_archivo,
                   m.mime_type, m.tamano_bytes, m.duracion_segundos, m.mensaje_responde_id, m.editado, m.creado_at,
                   u.nombre_usuario, TRUE AS leido
            FROM mensajes m JOIN usuarios u ON u.id = m.usuario_id WHERE m.id = @mensajeId
            """,
            new { mensajeId }) ?? throw new NotFoundException("El mensaje no existe.");
        await AsegurarParticipanteAsync(cn, usuarioId, mensaje.ConversacionId);
        await cn.ExecuteAsync(
            """
            INSERT INTO lecturas_mensaje (mensaje_id, usuario_id) VALUES (@mensajeId, @usuarioId)
            ON CONFLICT (mensaje_id, usuario_id) DO NOTHING
            """,
            new { mensajeId, usuarioId });
        await cn.ExecuteAsync(
            "UPDATE participantes_conversacion SET ultimo_mensaje_leido_id = GREATEST(COALESCE(ultimo_mensaje_leido_id, 0), @mensajeId) WHERE conversacion_id = @conversacionId AND usuario_id = @usuarioId",
            new { mensajeId, conversacionId = mensaje.ConversacionId, usuarioId });
        return MapearMensaje(mensaje);
    }

    public async Task<string> TraducirAsync(long usuarioId, long mensajeId, long idiomaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var contenido = await cn.ExecuteScalarAsync<string?>("SELECT contenido FROM mensajes WHERE id = @mensajeId", new { mensajeId })
            ?? throw new NotFoundException("El mensaje no existe.");
        var codigo = await cn.ExecuteScalarAsync<string?>("SELECT codigo FROM idiomas WHERE id = @idiomaId", new { idiomaId }) ?? "es";
        var traducido = $"[{codigo}] {contenido}";
        await cn.ExecuteAsync(
            """
            INSERT INTO traducciones_mensaje (mensaje_id, idioma_id, contenido)
            VALUES (@mensajeId, @idiomaId, @traducido)
            ON CONFLICT (mensaje_id, idioma_id) DO UPDATE SET contenido = EXCLUDED.contenido, actualizado_at = NOW()
            """,
            new { mensajeId, idiomaId, traducido });
        return traducido;
    }

    public async Task<IReadOnlyList<long>> DestinatariosAsync(long conversacionId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<long>("SELECT usuario_id FROM participantes_conversacion WHERE conversacion_id = @conversacionId AND salido_at IS NULL", new { conversacionId })).ToArray();
    }

    private async Task AsegurarContactoAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var bloqueo = await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM bloqueos WHERE (bloqueador_id = @usuarioId AND bloqueado_id = @otroId) OR (bloqueador_id = @otroId AND bloqueado_id = @usuarioId))",
            new { usuarioId, otroId });
        if (bloqueo) throw new AppException("No puedes enviar mensajes a este usuario.", ErrorCodes.Forbidden);
        var amigo = await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM amistades WHERE estado = 'aceptada' AND ((solicitante_id = @usuarioId AND receptor_id = @otroId) OR (solicitante_id = @otroId AND receptor_id = @usuarioId)))",
            new { usuarioId, otroId });
        if (amigo) return;
        var permite = await cn.ExecuteScalarAsync<bool?>("SELECT permitir_mensajes_desconocidos FROM preferencias_usuario WHERE usuario_id = @otroId", new { otroId });
        if (permite == false) throw new AppException("Este usuario no acepta mensajes de desconocidos.", ErrorCodes.Forbidden);
    }

    private static async Task AsegurarParticipanteAsync(System.Data.IDbConnection cn, long usuarioId, long conversacionId)
    {
        var ok = await cn.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM participantes_conversacion WHERE conversacion_id = @conversacionId AND usuario_id = @usuarioId AND salido_at IS NULL)", new { conversacionId, usuarioId });
        if (!ok) throw new AppException("No participas en esta conversacion.", ErrorCodes.Forbidden);
    }

    private async Task<ConversacionDto> ArmarAsync(System.Data.IDbConnection cn, ConversacionFila fila, long usuarioId, CancellationToken cancellationToken)
    {
        UsuarioDto? otro = null;
        if (fila.OtroId is not null)
        {
            otro = await _lector.CargarAsync(fila.OtroId.Value, usuarioId, false, cancellationToken);
        }

        MensajeDto? ultimo = null;
        var ultimoId = await cn.ExecuteScalarAsync<long?>("SELECT ultimo_mensaje_id FROM conversaciones WHERE id = @id", new { fila.Id });
        if (ultimoId is not null)
        {
            var mensaje = await cn.QuerySingleOrDefaultAsync<MensajeFila>(
                """
                SELECT m.id, m.conversacion_id, m.usuario_id, m.tipo::text AS tipo, m.contenido, m.archivo_url, m.nombre_archivo,
                       m.mime_type, m.tamano_bytes, m.duracion_segundos, m.mensaje_responde_id, m.editado, m.creado_at,
                       u.nombre_usuario, FALSE AS leido
                FROM mensajes m JOIN usuarios u ON u.id = m.usuario_id WHERE m.id = @ultimoId
                """,
                new { ultimoId });
            if (mensaje is not null) ultimo = MapearMensaje(mensaje);
        }

        return new ConversacionDto
        {
            Id = fila.Id,
            Tipo = fila.Tipo,
            Titulo = fila.Titulo,
            NoLeidos = fila.NoLeidos,
            UltimoMensajeAt = fila.UltimoMensajeAt,
            Otro = otro,
            UltimoMensaje = ultimo,
            Sala = fila.SalaId is null ? null : new SalaBreveDto { Id = fila.SalaId.Value, Nombre = fila.SalaNombre ?? "" }
        };
    }

    private string? UrlAbsoluta(string? url)
    {
        url = UrlsMedios.ReescribirLegado(url);
        if (string.IsNullOrWhiteSpace(url) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        var publica = _medios.UrlPublica?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(publica))
        {
            return url;
        }

        return publica + (url.StartsWith('/') ? url : "/" + url);
    }

    private MensajeDto MapearMensaje(MensajeFila fila) => new()
    {
        Id = fila.Id,
        ConversacionId = fila.ConversacionId,
        UsuarioId = fila.UsuarioId,
        Tipo = fila.Tipo == "archivo" && (fila.MimeType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) == true || fila.NombreArchivo?.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) == true) ? "audio" : fila.Tipo,
        Contenido = fila.Contenido,
        ArchivoUrl = UrlAbsoluta(fila.ArchivoUrl),
        NombreArchivo = fila.NombreArchivo,
        MimeType = fila.MimeType,
        TamanoBytes = fila.TamanoBytes,
        DuracionSegundos = fila.DuracionSegundos,
        MensajeRespondeId = fila.MensajeRespondeId,
        Editado = fila.Editado,
        CreadoAt = fila.CreadoAt,
        Leido = fila.Leido,
        Autor = new UsuarioDto { Id = fila.UsuarioId, NombreUsuario = fila.NombreUsuario }
    };

    private sealed class ConversacionFila
    {
        public long Id { get; set; }
        public string Tipo { get; set; } = "privada";
        public string? Titulo { get; set; }
        public DateTime? UltimoMensajeAt { get; set; }
        public long? SalaId { get; set; }
        public string? SalaNombre { get; set; }
        public long? OtroId { get; set; }
        public int NoLeidos { get; set; }
    }

    private sealed class MensajeFila
    {
        public long Id { get; set; }
        public long ConversacionId { get; set; }
        public long UsuarioId { get; set; }
        public string Tipo { get; set; } = "texto";
        public string? Contenido { get; set; }
        public string? ArchivoUrl { get; set; }
        public string? NombreArchivo { get; set; }
        public string? MimeType { get; set; }
        public int? TamanoBytes { get; set; }
        public int? DuracionSegundos { get; set; }
        public long? MensajeRespondeId { get; set; }
        public bool Editado { get; set; }
        public DateTime CreadoAt { get; set; }
        public bool Leido { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
    }
}
