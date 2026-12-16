using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.Options;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Infrastructure.Archivos;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class MapaRepositorio : IMapaRepositorio
{
    private readonly IDbConnectionFactory _db;
    private readonly UsuarioLector _lector;
    public MapaRepositorio(IDbConnectionFactory db)
    {
        _db = db;
        _lector = new UsuarioLector(db);
    }

    public async Task ActualizarUbicacionAsync(long usuarioId, double latitud, double longitud, int? precision, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            INSERT INTO ubicaciones_usuario (usuario_id, latitud, longitud, precision_metros, actualizada_at, ubicacion)
            VALUES (@usuarioId, @latitud, @longitud, @precision, NOW(), ST_SetSRID(ST_MakePoint(@longitud, @latitud), 4326)::geography)
            ON CONFLICT (usuario_id) DO UPDATE SET
                latitud = EXCLUDED.latitud, longitud = EXCLUDED.longitud, precision_metros = EXCLUDED.precision_metros,
                actualizada_at = NOW(), ubicacion = EXCLUDED.ubicacion, actualizado_at = NOW()
            """,
            new { usuarioId, latitud, longitud, precision });
    }

    public async Task<ListaDto<object>> PaisesAsync(CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync(
            """
            SELECT p.id, p.nombre, p.codigo_iso, p.emoji_bandera, COUNT(perfil.usuario_id) AS usuarios
            FROM paises p
            LEFT JOIN perfiles_usuario perfil ON perfil.pais_id = p.id
            GROUP BY p.id ORDER BY usuarios DESC, p.nombre
            """);
        return new ListaDto<object> { Data = filas.Cast<object>().ToArray() };
    }

    public async Task<object> PaisAsync(long paisId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var pais = await cn.QuerySingleOrDefaultAsync("SELECT id, nombre, codigo_iso, emoji_bandera FROM paises WHERE id = @paisId", new { paisId })
            ?? throw new NotFoundException("El país no existe.");
        var ciudades = await cn.QueryAsync("SELECT id, nombre FROM ciudades WHERE pais_id = @paisId AND activo ORDER BY nombre", new { paisId });
        return new { pais, ciudades };
    }

    public async Task<ListaDto<UsuarioDto>> CercaAsync(long usuarioId, double? latitud, double? longitud, double radioKm, int pagina, CancellationToken cancellationToken)
    {
        var radio = Math.Clamp(radioKm <= 0 ? 50 : radioKm, 1, 200) * 1000;
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (latitud is null || longitud is null)
        {
            var propia = await cn.QuerySingleOrDefaultAsync<(double Lat, double Lng)>(
                "SELECT latitud, longitud FROM ubicaciones_usuario WHERE usuario_id = @usuarioId", new { usuarioId });
            latitud = propia.Lat;
            longitud = propia.Lng;
        }

        if (latitud is null) return new ListaDto<UsuarioDto>();
        var ids = await cn.QueryAsync<(long Id, int Distancia)>(
            """
            SELECT u.id, ST_Distance(ubic.ubicacion, ST_SetSRID(ST_MakePoint(@longitud, @latitud), 4326)::geography)::int AS distancia
            FROM usuarios u
            JOIN ubicaciones_usuario ubic ON ubic.usuario_id = u.id
            JOIN preferencias_usuario pref ON pref.usuario_id = u.id
            WHERE u.id <> @usuarioId AND u.estado = 'activo' AND pref.mostrar_en_mapa AND ubic.visible
              AND ST_DWithin(ubic.ubicacion, ST_SetSRID(ST_MakePoint(@longitud, @latitud), 4326)::geography, @radio)
            ORDER BY distancia LIMIT 20 OFFSET @offset
            """,
            new { usuarioId, latitud, longitud, radio, offset = Math.Max(pagina - 1, 0) * 20 });
        var usuarios = new List<UsuarioDto>();
        foreach (var fila in ids)
        {
            var usuario = await _lector.CargarAsync(fila.Id, usuarioId, false, cancellationToken);
            usuario.DistanciaMetros = fila.Distancia;
            usuarios.Add(usuario);
        }

        return new ListaDto<UsuarioDto> { Data = usuarios };
    }
}

public sealed class NotificacionRepositorio : INotificacionRepositorio
{
    private readonly IDbConnectionFactory _db;
    private readonly MediosOptions _medios;
    public NotificacionRepositorio(IDbConnectionFactory db, IOptions<MediosOptions> medios)
    {
        _db = db;
        _medios = medios.Value;
    }

    public async Task<NotificacionDto> CrearAsync(long usuarioId, string tipo, string titulo, string? cuerpo, object? datos, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO notificaciones (usuario_id, tipo, titulo, cuerpo, datos)
            VALUES (@usuarioId, @tipo::tipo_notificacion, @titulo, @cuerpo, CAST(@datos AS jsonb))
            RETURNING id
            """,
            new { usuarioId, tipo, titulo, cuerpo, datos = datos is null ? null : System.Text.Json.JsonSerializer.Serialize(datos) });
        return new NotificacionDto { Id = id, Tipo = tipo, Titulo = titulo, Cuerpo = cuerpo, CreadoAt = DateTimeOffset.UtcNow, Datos = datos };
    }

    public async Task<PaginaNotificacionesDto> ListarAsync(long usuarioId, long? antesId, int limite, CancellationToken cancellationToken)
    {
        var tamano = Math.Clamp(limite, 1, 50);
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = (await cn.QueryAsync<NotificacionFila>(
            """
            SELECT n.id, n.titulo, n.tipo::text AS tipo, n.cuerpo, n.leida_at, n.creado_at, n.datos::text AS datos,
                   perfil.foto_perfil_url
            FROM notificaciones n
            LEFT JOIN LATERAL (
                SELECT CASE
                    WHEN (n.datos->>'usuario_id') ~ '^[0-9]+$' THEN (n.datos->>'usuario_id')::bigint
                    WHEN n.tipo::text = 'nuevo_mensaje' AND (n.datos->>'conversacion_id') ~ '^[0-9]+$' THEN (
                        SELECT pc.usuario_id
                        FROM participantes_conversacion pc
                        WHERE pc.conversacion_id = (n.datos->>'conversacion_id')::bigint
                          AND pc.usuario_id <> n.usuario_id
                        ORDER BY pc.salido_at NULLS FIRST, pc.id
                        LIMIT 1
                    )
                    WHEN n.tipo::text IN ('solicitud_amistad', 'solicitud_aceptada') AND (n.datos->>'amistad_id') ~ '^[0-9]+$' THEN (
                        SELECT CASE WHEN a.solicitante_id = n.usuario_id THEN a.receptor_id ELSE a.solicitante_id END
                        FROM amistades a
                        WHERE a.id = (n.datos->>'amistad_id')::bigint
                    )
                    ELSE NULL
                END AS actor_id
            ) actor ON TRUE
            LEFT JOIN perfiles_usuario perfil ON perfil.usuario_id = actor.actor_id
            WHERE n.usuario_id = @usuarioId
              AND (@antesId IS NULL OR n.id < @antesId)
            ORDER BY n.id DESC
            LIMIT @cantidad
            """,
            new { usuarioId, antesId, cantidad = tamano + 1 })).ToArray();
        var hayMas = filas.Length > tamano;
        var pagina = filas.Take(tamano).Select(Mapear).ToArray();
        var noLeidas = await cn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM notificaciones WHERE usuario_id = @usuarioId AND leida_at IS NULL",
            new { usuarioId });
        return new PaginaNotificacionesDto { Data = pagina, HayMas = hayMas, NoLeidas = (int)noLeidas };
    }

    private NotificacionDto Mapear(NotificacionFila fila)
    {
        object? datos = null;
        if (!string.IsNullOrEmpty(fila.Datos))
        {
            try
            {
                datos = JsonNode.Parse(fila.Datos);
            }
            catch (JsonException)
            {
                datos = new JsonObject();
            }
        }

        return new NotificacionDto
        {
            Id = fila.Id,
            Titulo = fila.Titulo,
            Tipo = fila.Tipo,
            Cuerpo = fila.Cuerpo,
            LeidaAt = fila.LeidaAt,
            CreadoAt = fila.CreadoAt,
            Datos = datos,
            FotoPerfilUrl = UrlAbsoluta(fila.FotoPerfilUrl)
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

    private sealed class NotificacionFila
    {
        public long Id { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string? Tipo { get; set; }
        public string? Cuerpo { get; set; }
        public DateTimeOffset? LeidaAt { get; set; }
        public DateTimeOffset? CreadoAt { get; set; }
        public string? Datos { get; set; }
        public string? FotoPerfilUrl { get; set; }
    }

    public async Task MarcarLeidaAsync(long usuarioId, long notificacionId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE notificaciones SET leida_at = NOW() WHERE id = @notificacionId AND usuario_id = @usuarioId", new { notificacionId, usuarioId });
    }

    public async Task MarcarTodasAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE notificaciones SET leida_at = NOW() WHERE usuario_id = @usuarioId AND leida_at IS NULL", new { usuarioId });
    }

    public async Task RegistrarDispositivoAsync(long usuarioId, string token, string plataforma, string? modelo, string? version, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            INSERT INTO dispositivos_usuario (usuario_id, token_notificacion, plataforma, modelo, version_app, activo, ultimo_acceso_at)
            VALUES (@usuarioId, @token, @plataforma::plataforma_dispositivo, @modelo, @version, TRUE, NOW())
            ON CONFLICT (token_notificacion) DO UPDATE SET usuario_id = EXCLUDED.usuario_id, activo = TRUE, ultimo_acceso_at = NOW(), actualizado_at = NOW()
            """,
            new { usuarioId, token, plataforma, modelo, version });
    }

    public async Task DesactivarDispositivoAsync(long usuarioId, string? token, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "UPDATE dispositivos_usuario SET activo = FALSE WHERE usuario_id = @usuarioId AND (@token IS NULL OR token_notificacion = @token)",
            new { usuarioId, token });
    }

    public async Task<IReadOnlyList<string>> TokensAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<string>("SELECT token_notificacion FROM dispositivos_usuario WHERE usuario_id = @usuarioId AND activo", new { usuarioId })).ToArray();
    }
}
