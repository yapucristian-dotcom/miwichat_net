using Dapper;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using Npgsql;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class CuentaRepositorio : ICuentaRepositorio
{
    private readonly IDbConnectionFactory _db;
    private readonly UsuarioLector _lector;

    public CuentaRepositorio(IDbConnectionFactory db)
    {
        _db = db;
        _lector = new UsuarioLector(db);
    }

    public async Task<CuentaInterna?> BuscarPorCorreoAsync(string correo, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.QuerySingleOrDefaultAsync<CuentaInterna>(
            """
            SELECT id, nombre_usuario, correo_electronico, contrasena, proveedor_autenticacion,
                   identificador_proveedor, rol, estado, eliminado_at
            FROM usuarios WHERE lower(correo_electronico) = @correo AND eliminado_at IS NULL
            """,
            new { correo });
    }

    public async Task<CuentaInterna?> BuscarPorIdAsync(long id, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.QuerySingleOrDefaultAsync<CuentaInterna>(
            """
            SELECT id, nombre_usuario, correo_electronico, contrasena, proveedor_autenticacion,
                   identificador_proveedor, rol, estado, eliminado_at
            FROM usuarios WHERE id = @id AND eliminado_at IS NULL
            """,
            new { id });
    }

    public async Task<CuentaInterna?> BuscarPorProveedorAsync(string proveedor, string identificador, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.QuerySingleOrDefaultAsync<CuentaInterna>(
            """
            SELECT id, nombre_usuario, correo_electronico, contrasena, proveedor_autenticacion,
                   identificador_proveedor, rol, estado, eliminado_at
            FROM usuarios
            WHERE proveedor_autenticacion = @proveedor::proveedor_autenticacion AND identificador_proveedor = @identificador AND eliminado_at IS NULL
            """,
            new { proveedor, identificador });
    }

    public async Task<bool> ExisteNombreAsync(string nombre, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM usuarios WHERE lower(nombre_usuario) = lower(@nombre))", new { nombre });
    }

    public async Task<long> CrearAsync(string nombre, string correo, string? hash, string proveedor, string? identificador, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO usuarios (nombre_usuario, correo_electronico, contrasena, proveedor_autenticacion, identificador_proveedor, rol, estado)
            VALUES (@nombre, @correo, @hash, @proveedor::proveedor_autenticacion, @identificador, 'usuario', 'activo')
            RETURNING id
            """,
            new { nombre, correo, hash, proveedor, identificador });
    }

    public async Task MarcarAccesoAsync(long id, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE usuarios SET ultimo_acceso_at = NOW(), ultimo_visto_at = NOW(), actualizado_at = NOW() WHERE id = @id", new { id });
    }

    public async Task MarcarVerificadoAsync(long id, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE usuarios SET correo_verificado_at = COALESCE(correo_verificado_at, NOW()), actualizado_at = NOW() WHERE id = @id", new { id });
    }

    public async Task ActualizarContrasenaAsync(long id, string hash, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE usuarios SET contrasena = @hash, actualizado_at = NOW() WHERE id = @id", new { id, hash });
    }

    public async Task<string?> EstadoAsync(long id, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<string?>("SELECT estado FROM usuarios WHERE id = @id AND eliminado_at IS NULL", new { id });
    }

    public async Task GuardarRefreshAsync(long usuarioId, string tokenHash, string dispositivo, DateTimeOffset expira, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            INSERT INTO tokens_refresco (usuario_id, token_hash, dispositivo, expira_at)
            VALUES (@usuarioId, @tokenHash, @dispositivo, @expira)
            """,
            new { usuarioId, tokenHash, dispositivo, expira });
    }

    public async Task<long?> ConsumirRefreshAsync(string tokenHash, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteScalarAsync<long?>(
            """
            UPDATE tokens_refresco SET revocado_at = NOW()
            WHERE token_hash = @tokenHash AND revocado_at IS NULL AND expira_at > NOW()
            RETURNING usuario_id
            """,
            new { tokenHash });
    }

    public async Task RevocarRefreshAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE tokens_refresco SET revocado_at = NOW() WHERE usuario_id = @usuarioId AND revocado_at IS NULL", new { usuarioId });
    }

    public Task<UsuarioDto> CargarAsync(long id, long? espectadorId, CancellationToken cancellationToken) =>
        _lector.CargarAsync(id, espectadorId, incluirCorreo: espectadorId == id, cancellationToken);

    public async Task GuardarOtpAsync(string correo, string proposito, string hash, DateTimeOffset expira, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE codigos_otp SET usado_at = NOW() WHERE correo_electronico = @correo AND proposito = @proposito AND usado_at IS NULL", new { correo, proposito });
        await cn.ExecuteAsync(
            "INSERT INTO codigos_otp (correo_electronico, proposito, codigo_hash, expira_at) VALUES (@correo, @proposito, @hash, @expira)",
            new { correo, proposito, hash, expira });
    }

    public async Task<IReadOnlyList<string>> OtpsVigentesAsync(string correo, string proposito, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<string>(
            """
            SELECT codigo_hash FROM codigos_otp
            WHERE correo_electronico = @correo AND proposito = @proposito AND usado_at IS NULL AND expira_at > NOW()
            ORDER BY id DESC
            """,
            new { correo, proposito });
        return filas.ToArray();
    }

    public async Task MarcarOtpUsadoAsync(string correo, string proposito, string hash, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "UPDATE codigos_otp SET usado_at = NOW() WHERE correo_electronico = @correo AND proposito = @proposito AND codigo_hash = @hash",
            new { correo, proposito, hash });
    }

    public async Task<int> InvalidarSanctumAsync(CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.ExecuteAsync("TRUNCATE TABLE personal_access_tokens");
    }
}

public sealed class UsuarioLector
{
    private readonly IDbConnectionFactory _db;

    public UsuarioLector(IDbConnectionFactory db) => _db = db;

    public async Task<UsuarioDto> CargarAsync(long id, long? espectadorId, bool incluirCorreo, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var fila = await cn.QuerySingleOrDefaultAsync(
            """
            SELECT u.id, u.nombre_usuario, u.correo_electronico, u.rol::text AS rol, u.estado::text AS estado,
                   (u.correo_verificado_at IS NOT NULL) AS correo_verificado, u.ultimo_visto_at,
                   p.nombre_mostrar, p.fecha_nacimiento, p.genero::text AS genero, p.biografia, p.foto_perfil_url,
                   p.mostrar_edad, p.mostrar_ciudad, p.onboarding_completo,
                   pais.id AS pais_id, pais.codigo_iso, pais.nombre AS pais_nombre, pais.emoji_bandera,
                   ciudad.id AS ciudad_id, ciudad.nombre AS ciudad_nombre
            FROM usuarios u
            LEFT JOIN perfiles_usuario p ON p.usuario_id = u.id
            LEFT JOIN paises pais ON pais.id = p.pais_id
            LEFT JOIN ciudades ciudad ON ciudad.id = p.ciudad_id
            WHERE u.id = @id AND u.eliminado_at IS NULL
            """,
            new { id });
        if (fila is null) throw new NotFoundException("El usuario no existe.");

        var usuario = Mapear(fila, incluirCorreo);
        usuario.Preferencias = await cn.QuerySingleOrDefaultAsync<PreferenciasDto>(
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
            FROM preferencias_usuario WHERE usuario_id = @id
            """, new { id });
        usuario.Idiomas = (await cn.QueryAsync<IdiomaUsuarioDto>(
            """
            SELECT i.id, i.nombre, i.codigo, ui.nivel::text AS nivel, ui.es_principal
            FROM usuarios_idiomas ui JOIN idiomas i ON i.id = ui.idioma_id
            WHERE ui.usuario_id = @id
            """, new { id })).ToArray();
        usuario.Intereses = (await cn.QueryAsync<InteresDto>(
            """
            SELECT i.id, i.nombre, i.codigo, i.emoji
            FROM usuarios_intereses ui JOIN intereses i ON i.id = ui.interes_id
            WHERE ui.usuario_id = @id
            """, new { id })).ToArray();
        usuario.Fotos = (await cn.QueryAsync<FotoDto>(
            """
            SELECT id, url, miniatura_url, es_principal FROM fotos_usuario
            WHERE usuario_id = @id AND eliminado_at IS NULL ORDER BY orden, id
            """, new { id })).ToArray();

        if (espectadorId is not null && espectadorId != id)
        {
            var amistad = await cn.QuerySingleOrDefaultAsync<(string Estado, bool)>(
                """
                SELECT estado::text AS estado, solicitante_id = @espectador AS soy
                FROM amistades
                WHERE (solicitante_id = @espectador AND receptor_id = @id)
                   OR (solicitante_id = @id AND receptor_id = @espectador)
                ORDER BY id DESC LIMIT 1
                """,
                new { id, espectador = espectadorId });
            if (!string.IsNullOrEmpty(amistad.Estado))
            {
                usuario.AmistadEstado = amistad.Estado;
                usuario.EsAmigo = amistad.Estado == "aceptada";
            }
        }

        return usuario;
    }

    public static UsuarioDto Mapear(dynamic fila, bool incluirCorreo)
    {
        return new UsuarioDto
        {
            Id = (long)fila.id,
            NombreUsuario = (string)fila.nombre_usuario,
            CorreoElectronico = incluirCorreo ? (string?)fila.correo_electronico : null,
            Rol = (string?)fila.rol,
            Estado = (string?)fila.estado,
            CorreoVerificado = (bool)fila.correo_verificado,
            UltimoVistoAt = (DateTime?)fila.ultimo_visto_at,
            Perfil = new PerfilDto
            {
                NombreMostrar = (string?)fila.nombre_mostrar,
                FechaNacimiento = fila.fecha_nacimiento is DateTime fecha ? DateOnly.FromDateTime(fecha) : fila.fecha_nacimiento as DateOnly?,
                Genero = (string?)fila.genero,
                Biografia = (string?)fila.biografia,
                FotoPerfilUrl = (string?)fila.foto_perfil_url,
                MostrarEdad = (bool?)fila.mostrar_edad ?? true,
                MostrarCiudad = (bool?)fila.mostrar_ciudad ?? true,
                OnboardingCompleto = (bool?)fila.onboarding_completo ?? false,
                Pais = fila.pais_id is null ? null : new PaisDto
                {
                    Id = (long)fila.pais_id,
                    CodigoIso = (string?)fila.codigo_iso,
                    Nombre = (string)fila.pais_nombre,
                    EmojiBandera = (string?)fila.emoji_bandera
                },
                Ciudad = fila.ciudad_id is null ? null : new CiudadDto { Id = (long)fila.ciudad_id, Nombre = (string)fila.ciudad_nombre }
            }
        };
    }
}
