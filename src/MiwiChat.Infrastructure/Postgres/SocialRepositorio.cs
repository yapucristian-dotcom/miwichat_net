using Dapper;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class SocialRepositorio : ISocialRepositorio
{
    private readonly IDbConnectionFactory _db;
    private readonly UsuarioLector _lector;
    public SocialRepositorio(IDbConnectionFactory db)
    {
        _db = db;
        _lector = new UsuarioLector(db);
    }

    public async Task<ListaDto<UsuarioDto>> DescubrirAsync(long usuarioId, DescubrirFiltro filtro, CancellationToken cancellationToken)
    {
        var porPagina = Math.Clamp(filtro.PorPagina, 1, 50);
        var offset = (Math.Max(filtro.Pagina, 1) - 1) * porPagina;
        await using var cn = await _db.OpenAsync(cancellationToken);
        var ids = await cn.QueryAsync<long>(
            """
            SELECT u.id FROM usuarios u
            JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
            JOIN preferencias_usuario pref ON pref.usuario_id = u.id
            WHERE u.estado = 'activo' AND u.eliminado_at IS NULL AND u.id <> @usuarioId
              AND perfil.onboarding_completo AND pref.mostrar_en_descubrimiento AND pref.modo_privacidad <> 'privado'
              AND NOT EXISTS (SELECT 1 FROM bloqueos b WHERE (b.bloqueador_id = @usuarioId AND b.bloqueado_id = u.id) OR (b.bloqueado_id = @usuarioId AND b.bloqueador_id = u.id))
              AND (@paisId IS NULL OR perfil.pais_id = @paisId)
              AND (@ciudadId IS NULL OR perfil.ciudad_id = @ciudadId)
              AND (NULLIF(@genero, '') IS NULL OR perfil.genero = NULLIF(@genero, '')::genero_usuario)
              AND (@edadMin IS NULL OR EXTRACT(YEAR FROM AGE(CURRENT_DATE, perfil.fecha_nacimiento)) >= @edadMin)
              AND (@edadMax IS NULL OR EXTRACT(YEAR FROM AGE(CURRENT_DATE, perfil.fecha_nacimiento)) <= @edadMax)
              AND (@idiomaId IS NULL OR EXISTS (SELECT 1 FROM usuarios_idiomas ui WHERE ui.usuario_id = u.id AND ui.idioma_id = @idiomaId))
              AND (NOT @online OR u.id = ANY(@idsEnLinea))
            ORDER BY u.ultimo_visto_at DESC NULLS LAST
            LIMIT @porPagina OFFSET @offset
            """,
            new { usuarioId, filtro.PaisId, filtro.CiudadId, filtro.Genero, filtro.EdadMin, filtro.EdadMax, filtro.IdiomaId, filtro.Online, filtro.IdsEnLinea, porPagina, offset });
        var usuarios = new List<UsuarioDto>();
        foreach (var id in ids) usuarios.Add(await _lector.CargarAsync(id, usuarioId, false, cancellationToken));
        return new ListaDto<UsuarioDto> { Data = usuarios };
    }

    public Task<UsuarioDto> PerfilPublicoAsync(long usuarioId, long otroId, CancellationToken cancellationToken) =>
        _lector.CargarAsync(otroId, usuarioId, false, cancellationToken);

    public async Task<ListaDto<UsuarioDto>> MatchingAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var ids = await cn.QueryAsync<(long Id, int Puntuacion)>(
            """
            SELECT u.id,
                   (CASE WHEN perfil.pais_id = mio.pais_id THEN 3 ELSE 0 END)
                 + (CASE WHEN perfil.ciudad_id = mio.ciudad_id AND mio.ciudad_id IS NOT NULL THEN 2 ELSE 0 END)
                 + (SELECT COUNT(*) FROM usuarios_idiomas a JOIN usuarios_idiomas b ON a.idioma_id = b.idioma_id WHERE a.usuario_id = u.id AND b.usuario_id = @usuarioId) * 2
                 + (SELECT COUNT(*) FROM usuarios_intereses a JOIN usuarios_intereses b ON a.interes_id = b.interes_id WHERE a.usuario_id = u.id AND b.usuario_id = @usuarioId) AS puntuacion
            FROM usuarios u
            JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
            JOIN preferencias_usuario pref ON pref.usuario_id = u.id
            LEFT JOIN perfiles_usuario mio ON mio.usuario_id = @usuarioId
            WHERE u.estado = 'activo' AND u.eliminado_at IS NULL AND u.id <> @usuarioId
              AND perfil.onboarding_completo AND pref.mostrar_en_descubrimiento AND pref.modo_privacidad <> 'privado'
            ORDER BY puntuacion DESC, u.ultimo_visto_at DESC NULLS LAST
            LIMIT 20
            """,
            new { usuarioId });
        var usuarios = new List<UsuarioDto>();
        foreach (var fila in ids)
        {
            var usuario = await _lector.CargarAsync(fila.Id, usuarioId, false, cancellationToken);
            usuario.Afinidad = fila.Puntuacion;
            usuarios.Add(usuario);
        }

        return new ListaDto<UsuarioDto> { Data = usuarios };
    }

    public async Task<long?> ElegirAleatorioAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<long?>(
            """
            SELECT u.id FROM usuarios u
            JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
            JOIN preferencias_usuario pref ON pref.usuario_id = u.id
            WHERE u.estado = 'activo' AND u.id <> @usuarioId AND perfil.onboarding_completo
              AND pref.permitir_mensajes_desconocidos AND pref.modo_privacidad <> 'privado'
            ORDER BY RANDOM() LIMIT 1
            """,
            new { usuarioId });
    }

    public async Task<ListaDto<AmistadDto>> AmistadesAsync(long usuarioId, string vista, CancellationToken cancellationToken)
    {
        var estado = vista switch
        {
            "recibidas" => "pendiente",
            "enviadas" => "pendiente",
            _ => "aceptada"
        };
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<(long Id, string Estado, long SolicitanteId, long ReceptorId)>(
            """
            SELECT id, estado::text AS estado, solicitante_id, receptor_id FROM amistades
            WHERE estado = @estado::estado_amistad
              AND ((@vista = 'recibidas' AND receptor_id = @usuarioId)
                OR (@vista = 'enviadas' AND solicitante_id = @usuarioId)
                OR (@vista = 'aceptadas' AND (solicitante_id = @usuarioId OR receptor_id = @usuarioId)))
            ORDER BY id DESC
            """,
            new { usuarioId, estado, vista = vista == "index" ? "aceptadas" : vista });
        var lista = new List<AmistadDto>();
        foreach (var fila in filas)
        {
            var otro = fila.SolicitanteId == usuarioId ? fila.ReceptorId : fila.SolicitanteId;
            lista.Add(new AmistadDto
            {
                Id = fila.Id,
                Estado = fila.Estado,
                SoySolicitante = fila.SolicitanteId == usuarioId,
                Usuario = await _lector.CargarAsync(otro, usuarioId, false, cancellationToken)
            });
        }

        return new ListaDto<AmistadDto> { Data = lista };
    }

    public async Task<AmistadDto> SolicitarAmistadAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        if (usuarioId == otroId) throw new ValidationException("usuario", "No puedes agregarte a ti mismo.");
        await using var cn = await _db.OpenAsync(cancellationToken);
        var permite = await cn.ExecuteScalarAsync<bool?>("SELECT permitir_solicitudes_amistad FROM preferencias_usuario WHERE usuario_id = @otroId", new { otroId });
        if (permite == false) throw new AppException("Este usuario no acepta solicitudes.", ErrorCodes.Forbidden);
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO amistades (solicitante_id, receptor_id, estado)
            VALUES (@usuarioId, @otroId, 'pendiente')
            ON CONFLICT (solicitante_id, receptor_id) DO UPDATE SET estado = 'pendiente', actualizado_at = NOW()
            RETURNING id
            """,
            new { usuarioId, otroId });
        return new AmistadDto
        {
            Id = id,
            Estado = "pendiente",
            SoySolicitante = true,
            Usuario = await _lector.CargarAsync(otroId, usuarioId, false, cancellationToken)
        };
    }

    public async Task<AmistadDto> ResponderAmistadAsync(long usuarioId, long amistadId, bool aceptar, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var fila = await cn.QuerySingleOrDefaultAsync<(long SolicitanteId, long ReceptorId)>(
            "SELECT solicitante_id, receptor_id FROM amistades WHERE id = @amistadId AND receptor_id = @usuarioId",
            new { amistadId, usuarioId });
        if (fila.ReceptorId == 0) throw new NotFoundException("La solicitud no existe.");
        var estado = aceptar ? "aceptada" : "rechazada";
        await cn.ExecuteAsync("UPDATE amistades SET estado = @estado::estado_amistad, respondido_at = NOW(), actualizado_at = NOW() WHERE id = @amistadId", new { estado, amistadId });
        return new AmistadDto
        {
            Id = amistadId,
            Estado = estado,
            SoySolicitante = false,
            Usuario = await _lector.CargarAsync(fila.SolicitanteId, usuarioId, false, cancellationToken)
        };
    }

    public async Task CancelarAmistadAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "DELETE FROM amistades WHERE (solicitante_id = @usuarioId AND receptor_id = @otroId) OR (solicitante_id = @otroId AND receptor_id = @usuarioId)",
            new { usuarioId, otroId });
    }

    public async Task<ListaDto<BloqueoDto>> BloqueosAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var ids = await cn.QueryAsync<(long Id, long BloqueadoId)>("SELECT id, bloqueado_id FROM bloqueos WHERE bloqueador_id = @usuarioId ORDER BY id DESC", new { usuarioId });
        var lista = new List<BloqueoDto>();
        foreach (var fila in ids)
        {
            lista.Add(new BloqueoDto { Id = fila.Id, Usuario = await _lector.CargarAsync(fila.BloqueadoId, usuarioId, false, cancellationToken) });
        }

        return new ListaDto<BloqueoDto> { Data = lista };
    }

    public async Task<BloqueoDto> BloquearAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO bloqueos (bloqueador_id, bloqueado_id) VALUES (@usuarioId, @otroId)
            ON CONFLICT (bloqueador_id, bloqueado_id) DO UPDATE SET actualizado_at = NOW()
            RETURNING id
            """,
            new { usuarioId, otroId });
        return new BloqueoDto { Id = id, Usuario = await _lector.CargarAsync(otroId, usuarioId, false, cancellationToken) };
    }

    public async Task DesbloquearAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("DELETE FROM bloqueos WHERE bloqueador_id = @usuarioId AND bloqueado_id = @otroId", new { usuarioId, otroId });
    }

    public async Task<bool> SonAmigosAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1 FROM amistades
                WHERE estado = 'aceptada'
                  AND ((solicitante_id = @usuarioId AND receptor_id = @otroId)
                    OR (solicitante_id = @otroId AND receptor_id = @usuarioId)))
            """,
            new { usuarioId, otroId });
    }

    public async Task<bool> HayBloqueoAsync(long usuarioId, long otroId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1 FROM bloqueos
                WHERE (bloqueador_id = @usuarioId AND bloqueado_id = @otroId)
                   OR (bloqueador_id = @otroId AND bloqueado_id = @usuarioId))
            """,
            new { usuarioId, otroId });
    }

    public async Task<ReporteDto> ReportarAsync(long usuarioId, long otroId, string tipo, string? descripcion, long? mensajeId, long? salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO reportes (reportante_id, reportado_id, tipo, descripcion, mensaje_id, sala_id)
            VALUES (@usuarioId, @otroId, @tipo::tipo_reporte, @descripcion, @mensajeId, @salaId)
            RETURNING id
            """,
            new { usuarioId, otroId, tipo, descripcion, mensajeId, salaId });
        return new ReporteDto { Id = id, Tipo = tipo, Estado = "pendiente", Descripcion = descripcion, CreadoAt = DateTimeOffset.UtcNow };
    }

    public async Task<ListaDto<ReporteDto>> ReportesAsync(string? estado, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<ReporteDto>(
            "SELECT id, tipo::text AS tipo, estado::text AS estado, descripcion, notas_revision, creado_at, resuelto_at FROM reportes WHERE (@estado IS NULL OR estado = NULLIF(@estado, '')::estado_reporte) ORDER BY id DESC LIMIT 50",
            new { estado });
        return new ListaDto<ReporteDto> { Data = filas.ToArray() };
    }

    public async Task<ReporteDto> ResolverReporteAsync(long revisorId, long reporteId, string estado, string? notas, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<ReporteDto>(
            """
            UPDATE reportes SET estado = @estado::estado_reporte, notas_revision = @notas, revisor_id = @revisorId,
                   resuelto_at = CASE WHEN @estado IN ('resuelto', 'rechazado') THEN NOW() ELSE resuelto_at END,
                   actualizado_at = NOW()
            WHERE id = @reporteId
            RETURNING id, tipo::text AS tipo, estado::text AS estado, descripcion, notas_revision, creado_at, resuelto_at
            """,
            new { revisorId, reporteId, estado, notas });
        return filas.FirstOrDefault() ?? throw new NotFoundException("El reporte no existe.");
    }
}
