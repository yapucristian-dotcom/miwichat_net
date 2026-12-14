using Dapper;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class CatalogoRepositorio : ICatalogoRepositorio
{
    private readonly IDbConnectionFactory _db;
    public CatalogoRepositorio(IDbConnectionFactory db) => _db = db;

    public async Task<IReadOnlyList<CatalogoDto>> PaisesAsync(CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<CatalogoDto>("SELECT id, nombre, codigo_iso, emoji_bandera FROM paises WHERE activo ORDER BY nombre")).ToArray();
    }

    public async Task<IReadOnlyList<CatalogoDto>> CiudadesAsync(long? paisId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<CatalogoDto>(
            "SELECT id, nombre, codigo FROM ciudades WHERE activo AND (@paisId IS NULL OR pais_id = @paisId) ORDER BY nombre",
            new { paisId })).ToArray();
    }

    public async Task<IReadOnlyList<CatalogoDto>> IdiomasAsync(CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<CatalogoDto>("SELECT id, nombre, codigo, nombre_nativo FROM idiomas WHERE activo ORDER BY nombre")).ToArray();
    }

    public async Task<IReadOnlyList<CatalogoDto>> InteresesAsync(CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<CatalogoDto>("SELECT id, nombre, codigo, emoji FROM intereses WHERE activo ORDER BY nombre")).ToArray();
    }
}

public sealed class PerfilRepositorio : IPerfilRepositorio
{
    private readonly IDbConnectionFactory _db;
    public PerfilRepositorio(IDbConnectionFactory db) => _db = db;

    public async Task ActualizarAsync(long usuarioId, PerfilDto datos, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            UPDATE perfiles_usuario SET
                nombre_mostrar = @NombreMostrar,
                fecha_nacimiento = @FechaNacimiento::date,
                genero = NULLIF(@Genero, '')::genero_usuario,
                biografia = @Biografia,
                pais_id = @PaisId,
                ciudad_id = @CiudadId,
                mostrar_edad = @MostrarEdad,
                mostrar_ciudad = @MostrarCiudad,
                actualizado_at = NOW()
            WHERE usuario_id = @usuarioId
            """,
            new
            {
                usuarioId,
                datos.NombreMostrar,
                FechaNacimiento = datos.FechaNacimiento?.ToDateTime(TimeOnly.MinValue),
                datos.Genero,
                datos.Biografia,
                PaisId = datos.Pais?.Id,
                CiudadId = datos.Ciudad?.Id,
                datos.MostrarEdad,
                datos.MostrarCiudad
            });
    }

    public async Task SincronizarIdiomasAsync(long usuarioId, IReadOnlyList<(long IdiomaId, string Nivel, bool Principal)> idiomas, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        await cn.ExecuteAsync("DELETE FROM usuarios_idiomas WHERE usuario_id = @usuarioId", new { usuarioId }, tx);
        foreach (var idioma in idiomas)
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO usuarios_idiomas (usuario_id, idioma_id, nivel, es_principal)
                VALUES (@usuarioId, @idiomaId, @nivel::nivel_idioma, @principal)
                """,
                new { usuarioId, idiomaId = idioma.IdiomaId, nivel = string.IsNullOrWhiteSpace(idioma.Nivel) ? "intermedio" : idioma.Nivel, principal = idioma.Principal }, tx);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task SincronizarInteresesAsync(long usuarioId, IReadOnlyList<long> ids, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        await cn.ExecuteAsync("DELETE FROM usuarios_intereses WHERE usuario_id = @usuarioId", new { usuarioId }, tx);
        foreach (var id in ids.Distinct())
        {
            await cn.ExecuteAsync("INSERT INTO usuarios_intereses (usuario_id, interes_id) VALUES (@usuarioId, @id)", new { usuarioId, id }, tx);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<FotoDto> AgregarFotoAsync(long usuarioId, ArchivoGuardado archivo, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var cantidad = await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM fotos_usuario WHERE usuario_id = @usuarioId AND eliminado_at IS NULL", new { usuarioId });
        if (cantidad >= 6) throw new ValidationException("foto", "Puedes tener hasta 6 fotos.");
        var principal = cantidad == 0;
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO fotos_usuario (usuario_id, url, disco, ruta_almacenamiento, mime_type, tamano_bytes, es_principal, orden)
            VALUES (@usuarioId, @Url, @Disco, @Ruta, @MimeType, @TamanoBytes, @principal, @cantidad)
            RETURNING id
            """,
            new { usuarioId, archivo.Url, archivo.Disco, archivo.Ruta, archivo.MimeType, archivo.TamanoBytes, principal, cantidad });
        if (principal)
        {
            await cn.ExecuteAsync("UPDATE perfiles_usuario SET foto_perfil_url = @url, actualizado_at = NOW() WHERE usuario_id = @usuarioId", new { usuarioId, url = archivo.Url });
        }

        return new FotoDto { Id = id, Url = archivo.Url, EsPrincipal = principal };
    }

    public async Task MarcarFotoPrincipalAsync(long usuarioId, long fotoId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var url = await cn.ExecuteScalarAsync<string?>("SELECT url FROM fotos_usuario WHERE id = @fotoId AND usuario_id = @usuarioId AND eliminado_at IS NULL", new { fotoId, usuarioId })
            ?? throw new NotFoundException("La foto no existe.");
        await cn.ExecuteAsync("UPDATE fotos_usuario SET es_principal = (id = @fotoId) WHERE usuario_id = @usuarioId AND eliminado_at IS NULL", new { fotoId, usuarioId });
        await cn.ExecuteAsync("UPDATE perfiles_usuario SET foto_perfil_url = @url WHERE usuario_id = @usuarioId", new { usuarioId, url });
    }

    public async Task EliminarFotoAsync(long usuarioId, long fotoId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE fotos_usuario SET eliminado_at = NOW(), es_principal = FALSE WHERE id = @fotoId AND usuario_id = @usuarioId", new { fotoId, usuarioId });
        var siguiente = await cn.ExecuteScalarAsync<string?>("SELECT url FROM fotos_usuario WHERE usuario_id = @usuarioId AND eliminado_at IS NULL ORDER BY orden, id LIMIT 1", new { usuarioId });
        await cn.ExecuteAsync("UPDATE perfiles_usuario SET foto_perfil_url = @siguiente WHERE usuario_id = @usuarioId", new { usuarioId, siguiente });
        if (siguiente is not null)
        {
            await cn.ExecuteAsync("UPDATE fotos_usuario SET es_principal = (url = @siguiente) WHERE usuario_id = @usuarioId AND eliminado_at IS NULL", new { usuarioId, siguiente });
        }
    }

    public async Task RecalcularOnboardingAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            UPDATE perfiles_usuario p SET onboarding_completo = (
                p.nombre_mostrar IS NOT NULL AND p.fecha_nacimiento IS NOT NULL AND p.pais_id IS NOT NULL AND p.ciudad_id IS NOT NULL
                AND EXISTS (SELECT 1 FROM usuarios_idiomas ui WHERE ui.usuario_id = p.usuario_id)
                AND EXISTS (SELECT 1 FROM usuarios_intereses ux WHERE ux.usuario_id = p.usuario_id)
                AND EXISTS (SELECT 1 FROM fotos_usuario f WHERE f.usuario_id = p.usuario_id AND f.eliminado_at IS NULL)
            ), actualizado_at = NOW()
            WHERE p.usuario_id = @usuarioId
            """,
            new { usuarioId });
    }

    public async Task<PreferenciasDto> ObtenerPreferenciasAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.QuerySingleAsync<PreferenciasDto>(
            """
            SELECT permitir_mensajes_desconocidos, permitir_imagenes, permitir_videos, permitir_audios, permitir_archivos,
                   quien_puede_enviar_imagenes::text AS quien_puede_enviar_imagenes,
                   quien_puede_enviar_videos::text AS quien_puede_enviar_videos,
                   quien_puede_enviar_audios::text AS quien_puede_enviar_audios,
                   quien_puede_enviar_archivos::text AS quien_puede_enviar_archivos,
                   mostrar_estado_online, mostrar_ultimo_visto, permitir_solicitudes_amistad,
                   recibir_notificaciones, recibir_notificaciones_mensajes, recibir_notificaciones_amistades,
                   modo_privacidad::text AS modo_privacidad,
                   mostrar_en_descubrimiento, mostrar_en_mapa, compartir_ubicacion
            FROM preferencias_usuario WHERE usuario_id = @usuarioId
            """, new { usuarioId });
    }

    public async Task ActualizarPreferenciasAsync(long usuarioId, PreferenciasDto datos, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            UPDATE preferencias_usuario SET
                permitir_mensajes_desconocidos = @PermitirMensajesDesconocidos,
                permitir_imagenes = @PermitirImagenes,
                permitir_videos = @PermitirVideos,
                permitir_audios = @PermitirAudios,
                permitir_archivos = @PermitirArchivos,
                quien_puede_enviar_imagenes = @QuienPuedeEnviarImagenes::permiso_contenido,
                quien_puede_enviar_videos = @QuienPuedeEnviarVideos::permiso_contenido,
                quien_puede_enviar_audios = @QuienPuedeEnviarAudios::permiso_contenido,
                quien_puede_enviar_archivos = @QuienPuedeEnviarArchivos::permiso_contenido,
                mostrar_estado_online = @MostrarEstadoOnline,
                mostrar_ultimo_visto = @MostrarUltimoVisto,
                permitir_solicitudes_amistad = @PermitirSolicitudesAmistad,
                recibir_notificaciones = @RecibirNotificaciones,
                recibir_notificaciones_mensajes = @RecibirNotificacionesMensajes,
                recibir_notificaciones_amistades = @RecibirNotificacionesAmistades,
                modo_privacidad = @ModoPrivacidad::modo_privacidad,
                mostrar_en_descubrimiento = @MostrarEnDescubrimiento,
                mostrar_en_mapa = @MostrarEnMapa,
                compartir_ubicacion = @CompartirUbicacion,
                actualizado_at = NOW()
            WHERE usuario_id = @usuarioId
            """,
            new
            {
                usuarioId,
                datos.PermitirMensajesDesconocidos,
                datos.PermitirImagenes,
                datos.PermitirVideos,
                datos.PermitirAudios,
                datos.PermitirArchivos,
                datos.QuienPuedeEnviarImagenes,
                datos.QuienPuedeEnviarVideos,
                datos.QuienPuedeEnviarAudios,
                datos.QuienPuedeEnviarArchivos,
                datos.MostrarEstadoOnline,
                datos.MostrarUltimoVisto,
                datos.PermitirSolicitudesAmistad,
                datos.RecibirNotificaciones,
                datos.RecibirNotificacionesMensajes,
                datos.RecibirNotificacionesAmistades,
                datos.ModoPrivacidad,
                datos.MostrarEnDescubrimiento,
                datos.MostrarEnMapa,
                datos.CompartirUbicacion
            });
    }
}
