using System.Text.RegularExpressions;
using Dapper;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Juegos;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class SalaRepositorio : ISalaRepositorio
{
    private readonly IDbConnectionFactory _db;
    public SalaRepositorio(IDbConnectionFactory db) => _db = db;

    public async Task<ListaDto<SalaChatDto>> ListarAsync(long usuarioId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            UPDATE salas s SET activa = FALSE, actualizado_at = NOW()
            WHERE s.activa
              AND NOT EXISTS (
                SELECT 1 FROM miembros_sala m WHERE m.sala_id = s.id AND m.salido_at IS NULL
              )
            """);
        var filas = await cn.QueryAsync<SalaChatDto>(
            """
            SELECT s.id, s.nombre, s.slug, s.descripcion, s.es_publica, s.activa, s.limite_usuarios,
                   (SELECT COUNT(*) FROM miembros_sala m WHERE m.sala_id = s.id AND m.salido_at IS NULL) AS miembros,
                   EXISTS (SELECT 1 FROM miembros_sala m WHERE m.sala_id = s.id AND m.usuario_id = @usuarioId AND m.salido_at IS NULL) AS estoy_dentro,
                   c.id AS conversacion_id
            FROM salas s
            LEFT JOIN conversaciones c ON c.sala_id = s.id
            WHERE s.activa AND s.es_publica
              AND EXISTS (SELECT 1 FROM miembros_sala m WHERE m.sala_id = s.id AND m.salido_at IS NULL)
            ORDER BY s.id DESC LIMIT 50
            """,
            new { usuarioId });
        return new ListaDto<SalaChatDto> { Data = filas.ToArray() };
    }

    public async Task<SalaChatDto> CrearAsync(long usuarioId, string nombre, string? descripcion, int? limite, CancellationToken cancellationToken)
    {
        var slug = Regex.Replace(nombre.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        slug = $"{slug}-{Random.Shared.Next(1000, 9999)}";
        await using var cn = await _db.OpenAsync(cancellationToken);
        var id = await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO salas (creador_id, nombre, slug, descripcion, limite_usuarios)
            VALUES (@usuarioId, @nombre, @slug, @descripcion, @limite) RETURNING id
            """,
            new { usuarioId, nombre, slug, descripcion, limite = limite ?? 200 });
        var conversacionId = await cn.ExecuteScalarAsync<long>(
            "INSERT INTO conversaciones (tipo, titulo, sala_id) VALUES ('sala', @nombre, @id) RETURNING id",
            new { nombre, id });
        await cn.ExecuteAsync(
            "INSERT INTO miembros_sala (sala_id, usuario_id, rol) VALUES (@id, @usuarioId, 'creador')",
            new { id, usuarioId });
        await cn.ExecuteAsync(
            "INSERT INTO participantes_conversacion (conversacion_id, usuario_id, rol) VALUES (@conversacionId, @usuarioId, 'creador')",
            new { conversacionId, usuarioId });
        return await ObtenerAsync(usuarioId, id, cancellationToken);
    }

    public async Task<SalaChatDto> ObtenerAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return await cn.QuerySingleOrDefaultAsync<SalaChatDto>(
            """
            SELECT s.id, s.nombre, s.slug, s.descripcion, s.es_publica, s.activa, s.limite_usuarios,
                   (SELECT COUNT(*) FROM miembros_sala m WHERE m.sala_id = s.id AND m.salido_at IS NULL) AS miembros,
                   EXISTS (SELECT 1 FROM miembros_sala m WHERE m.sala_id = s.id AND m.usuario_id = @usuarioId AND m.salido_at IS NULL) AS estoy_dentro,
                   c.id AS conversacion_id
            FROM salas s LEFT JOIN conversaciones c ON c.sala_id = s.id
            WHERE s.id = @salaId
            """,
            new { usuarioId, salaId }) ?? throw new NotFoundException("La sala no existe.");
    }

    public async Task<SalaChatDto> UnirseAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        var sala = await ObtenerAsync(usuarioId, salaId, cancellationToken);
        if (sala.Miembros >= sala.LimiteUsuarios) throw new AppException("La sala está llena.", ErrorCodes.Conflict);
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            INSERT INTO miembros_sala (sala_id, usuario_id, rol) VALUES (@salaId, @usuarioId, 'miembro')
            ON CONFLICT (sala_id, usuario_id) DO UPDATE SET salido_at = NULL, actualizado_at = NOW()
            """,
            new { salaId, usuarioId });
        if (sala.ConversacionId is not null)
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO participantes_conversacion (conversacion_id, usuario_id) VALUES (@conversacionId, @usuarioId)
                ON CONFLICT (conversacion_id, usuario_id) DO UPDATE SET salido_at = NULL
                """,
                new { conversacionId = sala.ConversacionId, usuarioId });
        }

        return await ObtenerAsync(usuarioId, salaId, cancellationToken);
    }

    public async Task SalirAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync("UPDATE miembros_sala SET salido_at = NOW() WHERE sala_id = @salaId AND usuario_id = @usuarioId", new { salaId, usuarioId });
        await cn.ExecuteAsync(
            """
            UPDATE participantes_conversacion SET salido_at = NOW()
            WHERE usuario_id = @usuarioId AND conversacion_id = (SELECT id FROM conversaciones WHERE sala_id = @salaId)
            """,
            new { salaId, usuarioId });
        await cn.ExecuteAsync(
            """
            UPDATE salas SET activa = FALSE, actualizado_at = NOW()
            WHERE id = @salaId
              AND NOT EXISTS (
                SELECT 1 FROM miembros_sala m WHERE m.sala_id = @salaId AND m.salido_at IS NULL
              )
            """,
            new { salaId });
    }
}

public sealed class JuegoRepositorio : IJuegoRepositorio
{
    private static readonly SemaphoreSlim CandadoTabla = new(1, 1);
    private static bool _tablaLista;
    private readonly IDbConnectionFactory _db;
    public JuegoRepositorio(IDbConnectionFactory db) => _db = db;

    public async Task<ListaDto<SalaJuegoDto>> ListarAsync(string juego, long usuarioId, CancellationToken cancellationToken)
    {
        var tabla = Tabla(juego);
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "verdad") await VerdadEsquema.AsegurarAsync(cn);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        // Una salida simultánea puede dejar la sala abierta y sin jugadores.
        // Al listar se cierra: una sala sin nadie no sigue activa.
        await cn.ExecuteAsync(
            $"""
            UPDATE {tabla} s
            SET estado = 'terminada', terminado_at = COALESCE(s.terminado_at, NOW()), actualizado_at = NOW()
            WHERE s.estado <> 'terminada'
              AND NOT EXISTS (SELECT 1 FROM {Participantes(juego)} p WHERE p.sala_id = s.id)
            """);
        var ids = await cn.QueryAsync<long>($"SELECT id FROM {tabla} WHERE estado <> 'terminada' ORDER BY id DESC LIMIT 40");
        var salas = new List<SalaJuegoDto>();
        foreach (var id in ids) salas.Add(await ObtenerAsync(juego, usuarioId, id, cancellationToken));
        return new ListaDto<SalaJuegoDto> { Data = salas };
    }

    public async Task<SalaJuegoDto> CrearAsync(string juego, long usuarioId, string nombre, string? modo, long? idiomaId, long? paisId, int? rondas, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "verdad") await VerdadEsquema.AsegurarAsync(cn);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        await AsegurarLibreAsync(cn, juego, usuarioId);
        long id;
        if (juego == "relampago")
        {
            id = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO salas_relampago (anfitrion_id, nombre, modo, idioma_id, pais_id) VALUES (@usuarioId, @nombre, @modo, @idiomaId, @paisId) RETURNING id",
                new { usuarioId, nombre, modo = modo ?? "general", idiomaId, paisId });
            await cn.ExecuteAsync("INSERT INTO participantes_relampago (sala_id, usuario_id) VALUES (@id, @usuarioId)", new { id, usuarioId });
        }
        else if (juego == "dibujo")
        {
            id = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO salas_dibujo (anfitrion_id, nombre, rondas) VALUES (@usuarioId, @nombre, @rondas) RETURNING id",
                new { usuarioId, nombre, rondas = rondas ?? 6 });
            await cn.ExecuteAsync("INSERT INTO participantes_dibujo (sala_id, usuario_id) VALUES (@id, @usuarioId)", new { id, usuarioId });
        }
        else if (juego == "verdad")
        {
            id = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO salas_verdad (anfitrion_id, nombre, rondas) VALUES (@usuarioId, @nombre, 1) RETURNING id",
                new { usuarioId, nombre });
            await cn.ExecuteAsync("INSERT INTO participantes_verdad (sala_id, usuario_id) VALUES (@id, @usuarioId)", new { id, usuarioId });
            await cn.ExecuteAsync(
                """
                INSERT INTO sala_verdad_categorias (sala_id, categoria_id)
                SELECT @id, id FROM categorias_verdad WHERE codigo IN ('personales', 'divertidas')
                """,
                new { id });
        }
        else if (juego == "rabbit")
        {
            var modoRabbit = modo is "competitivo" ? "competitivo" : "cooperativo";
            id = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO salas_rabbit (anfitrion_id, nombre, modo, semilla) VALUES (@usuarioId, @nombre, @modo, @semilla) RETURNING id",
                new { usuarioId, nombre, modo = modoRabbit, semilla = Random.Shared.Next(1, int.MaxValue) });
            await cn.ExecuteAsync("INSERT INTO participantes_rabbit (sala_id, usuario_id, slot) VALUES (@id, @usuarioId, 0)", new { id, usuarioId });
        }
        else
        {
            id = await cn.ExecuteScalarAsync<long>(
                "INSERT INTO salas_crazycat (anfitrion_id, nombre, semilla, mapa) VALUES (@usuarioId, @nombre, @semilla, 'crazy') RETURNING id",
                new { usuarioId, nombre, semilla = Random.Shared.Next(1, int.MaxValue) });
            await cn.ExecuteAsync("INSERT INTO participantes_crazycat (sala_id, usuario_id, equipo, slot) VALUES (@id, @usuarioId, 0, 0)", new { id, usuarioId });
        }

        return await ObtenerAsync(juego, usuarioId, id, cancellationToken);
    }

    public async Task<SalaJuegoDto> ObtenerAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "verdad") await VerdadEsquema.AsegurarAsync(cn);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        var tabla = Tabla(juego);
        var sala = await cn.QuerySingleOrDefaultAsync<SalaJuegoDto>(
            juego switch
            {
                "relampago" => "SELECT id, nombre, estado, modo, anfitrion_id, NULL::int AS rondas, NULL::int AS semilla FROM salas_relampago WHERE id = @salaId",
                "dibujo" => "SELECT id, nombre, estado, NULL AS modo, anfitrion_id, rondas, NULL::int AS semilla FROM salas_dibujo WHERE id = @salaId",
                "verdad" => "SELECT id, nombre, estado, NULL AS modo, anfitrion_id, rondas, NULL::int AS semilla FROM salas_verdad WHERE id = @salaId",
                "rabbit" => "SELECT id, nombre, estado, modo, anfitrion_id, NULL::int AS rondas, semilla FROM salas_rabbit WHERE id = @salaId",
                _ => "SELECT id, nombre, estado, modo, anfitrion_id, NULL::int AS rondas, semilla, mapa, segundos_turno, version_reglas, ss_siempre FROM salas_crazycat WHERE id = @salaId"
            },
            new { salaId }) ?? throw new NotFoundException("La sala no existe.");
        var participantes = (await cn.QueryAsync<ParticipanteJuegoDto>(
            juego == "crazycat"
                ? """
                  SELECT p.usuario_id, u.nombre_usuario, perfil.foto_perfil_url, (p.usuario_id = s.anfitrion_id) AS es_anfitrion, p.equipo, p.slot, p.mobile, p.coraza, p.listo,
                         COALESCE(r.dano, 0) AS dano, COALESCE(r.disparos, 0) AS disparos, COALESCE(r.aciertos, 0) AS aciertos, COALESCE(r.oro, 0) AS oro, COALESCE(r.xp, 0) AS xp
                  FROM participantes_crazycat p
                  JOIN salas_crazycat s ON s.id = p.sala_id
                  JOIN usuarios u ON u.id = p.usuario_id
                  LEFT JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
                  LEFT JOIN resultados_crazycat r ON r.sala_id = p.sala_id AND r.usuario_id = p.usuario_id AND r.partida = s.partida
                  WHERE p.sala_id = @salaId ORDER BY p.slot
                  """
                : juego == "rabbit"
                ? """
                  SELECT p.usuario_id, u.nombre_usuario, perfil.foto_perfil_url, (p.usuario_id = s.anfitrion_id) AS es_anfitrion, p.slot
                  FROM participantes_rabbit p
                  JOIN salas_rabbit s ON s.id = p.sala_id
                  JOIN usuarios u ON u.id = p.usuario_id
                  LEFT JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
                  WHERE p.sala_id = @salaId ORDER BY p.slot
                  """
                : $"""
                  SELECT p.usuario_id, u.nombre_usuario, perfil.foto_perfil_url, (p.usuario_id = s.anfitrion_id) AS es_anfitrion
                  FROM {Participantes(juego)} p
                  JOIN {tabla} s ON s.id = p.sala_id
                  JOIN usuarios u ON u.id = p.usuario_id
                  LEFT JOIN perfiles_usuario perfil ON perfil.usuario_id = u.id
                  WHERE p.sala_id = @salaId ORDER BY p.id
                  """,
            new { salaId })).ToArray();
        await CompletarInsigniasAsync(cn, juego, participantes);
        sala.Participantes = participantes;
        if (juego == "relampago")
        {
            var extra = await cn.QuerySingleOrDefaultAsync<SalaIdiomaPais>(
                """
                SELECT i.id AS idioma_id, i.codigo AS idioma_codigo, i.nombre AS idioma_nombre,
                       p.id AS pais_id, p.codigo_iso AS pais_codigo, p.nombre AS pais_nombre
                FROM salas_relampago s
                LEFT JOIN idiomas i ON i.id = s.idioma_id
                LEFT JOIN paises p ON p.id = s.pais_id
                WHERE s.id = @salaId
                """,
                new { salaId });
            if (extra?.IdiomaId is long idiomaId)
            {
                sala.Idioma = new CatalogoDto { Id = idiomaId, Codigo = extra.IdiomaCodigo, Nombre = extra.IdiomaNombre ?? "" };
            }

            if (extra?.PaisId is long paisId)
            {
                sala.Pais = new PaisDto { Id = paisId, CodigoIso = extra.PaisCodigo, Nombre = extra.PaisNombre ?? "" };
            }
        }

        sala.Jugadores = participantes.Length;
        sala.Cupos = juego == "crazycat" ? CuposPorEquipo(sala.Modo) * 2 : juego == "rabbit" ? 4 : 8;
        sala.SoyAnfitrion = sala.AnfitrionId == usuarioId;
        sala.EstoyDentro = participantes.Any(p => p.UsuarioId == usuarioId);
        return sala;
    }

    public async Task<SalaJuegoDto> UnirseAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        var sala = await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
        if (sala.EstoyDentro) return sala;
        if (sala.Estado != "esperando") throw new AppException("La partida ya empezó.", ErrorCodes.Conflict);
        if (sala.Jugadores >= sala.Cupos) throw new AppException("La sala está llena.", ErrorCodes.Conflict);
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        if (juego == "crazycat" && !sala.EstoyDentro)
        {
            var cupos = CuposPorEquipo(sala.Modo);
            var azules = sala.Participantes.Count(p => (p.Equipo ?? 0) == 0);
            var rosas = sala.Participantes.Count(p => (p.Equipo ?? 0) == 1);
            var equipo = azules <= rosas ? 0 : 1;
            var ocupados = sala.Participantes.Select(p => p.Slot ?? -1).ToHashSet();
            var slot = SlotLibre(ocupados, equipo, cupos);
            if (slot < 0)
            {
                equipo = equipo == 0 ? 1 : 0;
                slot = SlotLibre(ocupados, equipo, cupos);
            }
            if (slot < 0) throw new ValidationException("equipo", "La sala no tiene cupos libres.");
            await cn.ExecuteAsync(
                """
                INSERT INTO participantes_crazycat (sala_id, usuario_id, equipo, slot)
                VALUES (@salaId, @usuarioId, @equipo, @slot)
                ON CONFLICT (sala_id, usuario_id) DO NOTHING
                """,
                new { salaId, usuarioId, equipo, slot });
        }
        else if (juego == "rabbit")
        {
            var ocupados = sala.Participantes.Select(p => p.Slot ?? -1).ToHashSet();
            var slot = -1;
            for (var i = 0; i < 4; i++)
            {
                if (!ocupados.Contains(i))
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0) throw new AppException("La sala está llena.", ErrorCodes.Conflict);
            await cn.ExecuteAsync(
                """
                INSERT INTO participantes_rabbit (sala_id, usuario_id, slot)
                VALUES (@salaId, @usuarioId, @slot)
                ON CONFLICT (sala_id, usuario_id) DO NOTHING
                """,
                new { salaId, usuarioId, slot });
        }
        else
        {
            await cn.ExecuteAsync(
                $"INSERT INTO {Participantes(juego)} (sala_id, usuario_id) VALUES (@salaId, @usuarioId) ON CONFLICT (sala_id, usuario_id) DO NOTHING",
                new { salaId, usuarioId });
        }

        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> SalirAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        // El candado ordena las salidas. Si dos personas se van a la vez,
        // la segunda espera y ve la sala ya vacía para poder cerrarla.
        await cn.ExecuteAsync(
            $"SELECT id FROM {Tabla(juego)} WHERE id = @salaId FOR UPDATE",
            new { salaId }, tx);
        var eraAnfitrion = await cn.ExecuteScalarAsync<bool>(
            $"SELECT EXISTS(SELECT 1 FROM {Tabla(juego)} WHERE id = @salaId AND anfitrion_id = @usuarioId)",
            new { salaId, usuarioId }, tx);
        var borrados = await cn.ExecuteAsync(
            $"DELETE FROM {Participantes(juego)} WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { salaId, usuarioId }, tx);
        if (borrados > 0)
        {
            var quedan = await cn.ExecuteScalarAsync<long>(
                $"SELECT COUNT(*) FROM {Participantes(juego)} WHERE sala_id = @salaId",
                new { salaId }, tx);
            if (quedan == 0)
            {
                await cn.ExecuteAsync(
                    $"UPDATE {Tabla(juego)} SET estado = 'terminada', terminado_at = NOW(), actualizado_at = NOW() WHERE id = @salaId",
                    new { salaId }, tx);
            }
            else if (eraAnfitrion)
            {
                var nuevo = await cn.ExecuteScalarAsync<long>(
                    $"SELECT usuario_id FROM {Participantes(juego)} WHERE sala_id = @salaId ORDER BY id ASC LIMIT 1",
                    new { salaId }, tx);
                var enJuego = await cn.ExecuteScalarAsync<bool>(
                    $"SELECT estado::text = 'en_juego' FROM {Tabla(juego)} WHERE id = @salaId",
                    new { salaId }, tx);
                if (enJuego)
                {
                    // Si el anfitrión se va durante la partida, no hay quien
                    // simule. La sala vuelve a espera y el siguiente jugador
                    // queda como anfitrión. El snapshot de Redis se descarta
                    // al salir de en_juego.
                    await cn.ExecuteAsync(
                        $"UPDATE {Tabla(juego)} SET anfitrion_id = @nuevo, estado = 'esperando', terminado_at = NULL, actualizado_at = NOW() WHERE id = @salaId",
                        new { salaId, nuevo }, tx);
                }
                else
                {
                    await cn.ExecuteAsync(
                        $"UPDATE {Tabla(juego)} SET anfitrion_id = @nuevo, actualizado_at = NOW() WHERE id = @salaId",
                        new { salaId, nuevo }, tx);
                }
            }
        }

        await tx.CommitAsync(cancellationToken);
        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> ConfigurarAsync(string juego, long usuarioId, long salaId, string? modo, long? idiomaId, long? paisId, int? rondas, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        await AsegurarAnfitrionAsync(cn, juego, usuarioId, salaId);
        if (juego == "relampago")
        {
            await cn.ExecuteAsync("UPDATE salas_relampago SET modo = COALESCE(@modo, modo), idioma_id = @idiomaId, pais_id = @paisId, actualizado_at = NOW() WHERE id = @salaId", new { modo, idiomaId, paisId, salaId });
        }
        else if (juego == "dibujo" && rondas is not null)
        {
            if (rondas is < 3 or > 12) throw new ValidationException("rondas", "Elige entre 3 y 12 rondas.");
            await cn.ExecuteAsync("UPDATE salas_dibujo SET rondas = @rondas, actualizado_at = NOW() WHERE id = @salaId", new { rondas, salaId });
        }
        else if (juego == "rabbit")
        {
            await RabbitEsquema.AsegurarAsync(cn);
            if (modo is not null && modo is not ("cooperativo" or "competitivo"))
            {
                throw new ValidationException("modo", "Elige cooperativo o competitivo.");
            }

            var sala = await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
            if (sala.Estado != "esperando")
            {
                throw new AppException("El modo se cambia antes de empezar.", ErrorCodes.Conflict);
            }

            if (modo is not null)
            {
                await cn.ExecuteAsync("UPDATE salas_rabbit SET modo = @modo, actualizado_at = NOW() WHERE id = @salaId", new { modo, salaId });
            }
        }

        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> EquipoAsync(string juego, long usuarioId, long salaId, int equipo, CancellationToken cancellationToken)
    {
        var sala = await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
        if (sala.Estado != "esperando") throw new AppException("La partida ya empezó.", ErrorCodes.Conflict);
        var ocupados = sala.Participantes.Where(p => p.UsuarioId != usuarioId).Select(p => p.Slot ?? -1).ToHashSet();
        var slot = SlotLibre(ocupados, equipo, CuposPorEquipo(sala.Modo));
        if (slot < 0) throw new ValidationException("equipo", "Ese equipo no tiene cupo libre.");
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "UPDATE participantes_crazycat SET equipo = @equipo, slot = @slot, actualizado_at = NOW() WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { equipo, slot, salaId, usuarioId });
        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> ElegirMobileAsync(long usuarioId, long salaId, string mobile, bool? coraza, CancellationToken cancellationToken)
    {
        var permitidos = new HashSet<string> { "ovillotanque", "pezcohete", "cajapulta", "michilaser", "gatelite" };
        if (!permitidos.Contains(mobile))
        {
            throw new ValidationException("mobile", "Ese mobile no existe.");
        }

        var sala = await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
        if (sala.Estado != "esperando" || !sala.EstoyDentro)
        {
            throw new AppException("Ahora no puedes cambiar de mobile.", ErrorCodes.Conflict);
        }

        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "UPDATE participantes_crazycat SET mobile = @mobile, coraza = COALESCE(@coraza, coraza), listo = false WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { mobile, coraza, salaId, usuarioId });
        return await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> ListoAsync(long usuarioId, long salaId, bool listo, CancellationToken cancellationToken)
    {
        var sala = await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
        if (sala.Estado != "esperando" || !sala.EstoyDentro)
        {
            throw new AppException("La sala ya no espera jugadores.", ErrorCodes.Conflict);
        }

        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            "UPDATE participantes_crazycat SET listo = @listo WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { listo, salaId, usuarioId });
        return await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> ConfigurarEscenarioAsync(long usuarioId, long salaId, string? mapa, int? segundos, bool? ssSiempre, string? modo, CancellationToken cancellationToken)
    {
        if (mapa != null && mapa is not ("crazy" or "bahia_bigote" or "tejados_lima"))
        {
            throw new ValidationException("mapa", "Ese mapa no existe.");
        }

        if (segundos != null && (segundos < 8 || segundos > 90))
        {
            throw new ValidationException("segundos_turno", "El turno dura entre 8 y 90 segundos.");
        }

        if (modo != null && modo is not ("1v1" or "2v2" or "3v3" or "4v4"))
        {
            throw new ValidationException("modo", "El modo tiene que ser 1v1, 2v2, 3v3 o 4v4.");
        }

        var sala = await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
        if (sala.AnfitrionId != usuarioId || sala.Estado != "esperando")
        {
            throw new AppException("Solo el anfitrión cambia el mapa antes de empezar.", ErrorCodes.Conflict);
        }

        if (mapa == null && segundos == null && ssSiempre == null && modo == null)
        {
            return sala;
        }

        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync(
            """
            UPDATE salas_crazycat SET
                mapa = COALESCE(@mapa, mapa),
                segundos_turno = COALESCE(@segundos, segundos_turno),
                ss_siempre = COALESCE(@ssSiempre, ss_siempre),
                modo = COALESCE(@modo, modo),
                actualizado_at = NOW()
            WHERE id = @salaId
            """,
            new { mapa, segundos, ssSiempre, modo, salaId });

        return await ObtenerAsync("crazycat", usuarioId, salaId, cancellationToken);
    }

    public async Task GuardarResultadosCrazycatAsync(long salaId, IReadOnlyList<MarcaCrazycat> marcas, CancellationToken cancellationToken)
    {
        if (marcas.Count == 0)
        {
            return;
        }

        await using var cn = await _db.OpenAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        var partida = await cn.ExecuteScalarAsync<int>(
            "SELECT partida FROM salas_crazycat WHERE id = @salaId",
            new { salaId }, tx);
        foreach (var marca in marcas)
        {
            var usuarioId = await cn.ExecuteScalarAsync<long?>(
                "SELECT usuario_id FROM participantes_crazycat WHERE sala_id = @salaId AND slot = @slot",
                new { salaId, slot = marca.Slot }, tx);
            if (usuarioId is null)
            {
                continue;
            }

            var insertado = await cn.QuerySingleOrDefaultAsync<long?>(
                """
                INSERT INTO resultados_crazycat (sala_id, partida, usuario_id, dano, disparos, aciertos, oro, xp)
                VALUES (@salaId, @partida, @usuarioId, @dano, @disparos, @aciertos, @oro, @xp)
                ON CONFLICT (sala_id, partida, usuario_id) DO NOTHING
                RETURNING usuario_id
                """,
                new
                {
                    salaId,
                    partida,
                    usuarioId,
                    dano = marca.Dano,
                    disparos = marca.Disparos,
                    aciertos = marca.Aciertos,
                    oro = marca.Oro,
                    xp = marca.Xp
                },
                tx);
            if (insertado is null)
            {
                continue;
            }

            await cn.ExecuteAsync(
                """
                INSERT INTO recompensas_crazycat (usuario_id, dano_total, disparos_total, aciertos_total, oro, xp)
                VALUES (@usuarioId, @dano, @disparos, @aciertos, @oro, @xp)
                ON CONFLICT (usuario_id) DO UPDATE SET
                    dano_total = recompensas_crazycat.dano_total + EXCLUDED.dano_total,
                    disparos_total = recompensas_crazycat.disparos_total + EXCLUDED.disparos_total,
                    aciertos_total = recompensas_crazycat.aciertos_total + EXCLUDED.aciertos_total,
                    oro = recompensas_crazycat.oro + EXCLUDED.oro,
                    xp = recompensas_crazycat.xp + EXCLUDED.xp
                """,
                new
                {
                    usuarioId,
                    dano = marca.Dano,
                    disparos = marca.Disparos,
                    aciertos = marca.Aciertos,
                    oro = marca.Oro,
                    xp = marca.Xp
                },
                tx);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<SalaJuegoDto> IniciarAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        await AsegurarAnfitrionAsync(cn, juego, usuarioId, salaId);
        if (juego == "crazycat")
        {
            await cn.ExecuteAsync(
                "UPDATE salas_crazycat SET estado = 'en_juego', semilla = @semilla, partida = partida + 1, iniciado_at = NOW(), actualizado_at = NOW() WHERE id = @salaId",
                new { salaId, semilla = Random.Shared.Next(1, int.MaxValue) });
        }
        else if (juego == "rabbit")
        {
            await RabbitEsquema.AsegurarAsync(cn);
            await cn.ExecuteAsync(
                "UPDATE salas_rabbit SET estado = 'en_juego', semilla = @semilla, iniciado_at = NOW(), actualizado_at = NOW() WHERE id = @salaId",
                new { salaId, semilla = Random.Shared.Next(1, int.MaxValue) });
        }
        else
        {
            await cn.ExecuteAsync($"UPDATE {Tabla(juego)} SET estado = 'en_juego', iniciado_at = NOW(), actualizado_at = NOW() WHERE id = @salaId", new { salaId });
        }
        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<SalaJuegoDto> TerminarAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        if (juego == "rabbit") await RabbitEsquema.AsegurarAsync(cn);
        var dentro = await cn.ExecuteScalarAsync<bool>(
            $"SELECT EXISTS(SELECT 1 FROM {Participantes(juego)} WHERE sala_id = @salaId AND usuario_id = @usuarioId)",
            new { salaId, usuarioId });
        if (!dentro) throw new AppException("No estás en esta sala.", ErrorCodes.Forbidden);
        await cn.ExecuteAsync(
            $"UPDATE {Tabla(juego)} SET estado = 'esperando', terminado_at = NULL, actualizado_at = NOW() WHERE id = @salaId AND estado = 'en_juego'",
            new { salaId });
        return await ObtenerAsync(juego, usuarioId, salaId, cancellationToken);
    }

    public async Task<IReadOnlyList<long>> IdsEnJuegoAsync(string juego, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<long>($"SELECT id FROM {Tabla(juego)} WHERE estado = 'en_juego'")).ToArray();
    }

    public async Task<IReadOnlyList<(long UsuarioId, string Nombre)>> ParticipantesAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var filas = await cn.QueryAsync<(long UsuarioId, string Nombre)>(
            $"SELECT p.usuario_id, u.nombre_usuario FROM {Participantes(juego)} p JOIN usuarios u ON u.id = p.usuario_id WHERE p.sala_id = @salaId",
            new { salaId });
        return filas.ToArray();
    }

    public async Task<IReadOnlyList<(long Id, string Enunciado, string[] Opciones, int Correcta)>> PreguntasAsync(string? ambito, string? idioma, string? pais, int cantidad, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        var modo = string.IsNullOrWhiteSpace(ambito) ? "general" : ambito;
        var filtro = modo switch
        {
            "idioma" when !string.IsNullOrWhiteSpace(idioma) => "ambito = 'idioma' AND idioma_codigo = @idioma",
            "pais" when !string.IsNullOrWhiteSpace(pais) => "ambito = 'pais' AND pais_codigo_iso = @pais",
            _ => "ambito = 'general'"
        };
        var elegidas = await LeerPreguntasAsync(cn, filtro, idioma, pais, cantidad, []);
        if (elegidas.Count >= cantidad || filtro == "ambito = 'general'")
        {
            return elegidas;
        }

        var extra = await LeerPreguntasAsync(cn, "ambito = 'general'", null, null, cantidad - elegidas.Count, elegidas.Select(p => p.Id).ToArray());
        return elegidas.Concat(extra).ToArray();
    }

    private static async Task<List<(long Id, string Enunciado, string[] Opciones, int Correcta)>> LeerPreguntasAsync(System.Data.IDbConnection cn, string filtro, string? idioma, string? pais, int cantidad, long[] excluir)
    {
        var filas = await cn.QueryAsync(
            $"""
            SELECT id, enunciado, opcion_a, opcion_b, opcion_c, opcion_d, correcta
            FROM preguntas_relampago
            WHERE {filtro} AND NOT (id = ANY(@excluir))
            ORDER BY RANDOM() LIMIT @cantidad
            """,
            new { idioma, pais, cantidad, excluir });
        return filas.Select(f => ((long)f.id, (string)f.enunciado, new[] { (string)f.opcion_a, (string)f.opcion_b, (string)f.opcion_c, (string)f.opcion_d }, (int)f.correcta)).ToList();
    }

    public async Task<IReadOnlyList<string>> PalabrasAsync(int cantidad, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        return (await cn.QueryAsync<string>("SELECT palabra FROM palabras_dibujo ORDER BY RANDOM() LIMIT @cantidad", new { cantidad })).ToArray();
    }

    public async Task CerrarAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await cn.ExecuteAsync($"UPDATE {Tabla(juego)} SET estado = 'terminada', terminado_at = NOW() WHERE id = @salaId AND estado = 'en_juego'", new { salaId });
    }

    public async Task SumarPartidasTerminadasAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await _db.OpenAsync(cancellationToken);
        await AsegurarTablaAsync(cn);
        await cn.ExecuteAsync(
            $"""
            INSERT INTO insignias_juego (usuario_id, juego, partidas)
            SELECT usuario_id, @juego, 1
            FROM {Participantes(juego)}
            WHERE sala_id = @salaId
            ON CONFLICT (usuario_id, juego)
            DO UPDATE SET partidas = insignias_juego.partidas + 1
            """,
            new { juego, salaId });
    }

    private static async Task CompletarInsigniasAsync(System.Data.IDbConnection cn, string juego, ParticipanteJuegoDto[] participantes)
    {
        if (participantes.Length == 0)
        {
            return;
        }

        await AsegurarTablaAsync(cn);
        var marcas = await cn.QueryAsync<(long UsuarioId, int Partidas)>(
            "SELECT usuario_id, partidas FROM insignias_juego WHERE juego = @juego AND usuario_id = ANY(@ids)",
            new { juego, ids = participantes.Select(p => p.UsuarioId).ToArray() });
        var porUsuario = marcas.ToDictionary(m => m.UsuarioId, m => m.Partidas);
        foreach (var participante in participantes)
        {
            participante.Partidas = porUsuario.TryGetValue(participante.UsuarioId, out var partidas) ? partidas : 0;
            participante.Insignia = InsigniasJuego.De(participante.Partidas);
        }
    }

    private static async Task AsegurarTablaAsync(System.Data.IDbConnection cn)
    {
        if (_tablaLista)
        {
            return;
        }

        await CandadoTabla.WaitAsync();
        try
        {
            if (_tablaLista)
            {
                return;
            }

            await cn.ExecuteAsync(
                """
                CREATE TABLE IF NOT EXISTS public.insignias_juego (
                    usuario_id bigint NOT NULL REFERENCES public.usuarios(id) ON DELETE CASCADE,
                    juego text NOT NULL,
                    partidas integer NOT NULL DEFAULT 0,
                    PRIMARY KEY (usuario_id, juego)
                )
                """);
            _tablaLista = true;
        }
        finally
        {
            CandadoTabla.Release();
        }
    }

    private static async Task AsegurarLibreAsync(System.Data.IDbConnection cn, string juego, long usuarioId)
    {
        var ocupado = await cn.ExecuteScalarAsync<bool>(
            $"SELECT EXISTS(SELECT 1 FROM {Participantes(juego)} p JOIN {Tabla(juego)} s ON s.id = p.sala_id WHERE p.usuario_id = @usuarioId AND s.estado <> 'terminada')",
            new { usuarioId });
        if (ocupado) throw new AppException("Ya estás en una sala de este juego.", ErrorCodes.Conflict);
    }

    private static async Task AsegurarAnfitrionAsync(System.Data.IDbConnection cn, string juego, long usuarioId, long salaId)
    {
        var ok = await cn.ExecuteScalarAsync<bool>($"SELECT EXISTS(SELECT 1 FROM {Tabla(juego)} WHERE id = @salaId AND anfitrion_id = @usuarioId)", new { salaId, usuarioId });
        if (!ok) throw new AppException("Solo el anfitrión puede hacer eso.", ErrorCodes.Forbidden);
    }

    private sealed class SalaIdiomaPais
    {
        public long? IdiomaId { get; set; }
        public string? IdiomaCodigo { get; set; }
        public string? IdiomaNombre { get; set; }
        public long? PaisId { get; set; }
        public string? PaisCodigo { get; set; }
        public string? PaisNombre { get; set; }
    }

    private static string Tabla(string juego) => juego switch
    {
        "relampago" => "salas_relampago",
        "dibujo" => "salas_dibujo",
        "crazycat" => "salas_crazycat",
        "verdad" => "salas_verdad",
        "rabbit" => "salas_rabbit",
        _ => throw new ValidationException("juego", "Juego desconocido.")
    };

    /// <summary>Equipo azul usa los asientos 0-3 y el rosa los 4-7.</summary>
    private static int CuposPorEquipo(string? modo) => modo switch
    {
        "1v1" => 1,
        "2v2" => 2,
        "3v3" => 3,
        _ => 4
    };

    private static int SlotLibre(IReadOnlySet<int> ocupados, int equipo, int cupos)
    {
        var abiertos = cupos is < 1 or > 4 ? 4 : cupos;
        var inicio = equipo == 0 ? 0 : 4;
        for (var slot = inicio; slot < inicio + abiertos; slot++)
        {
            if (!ocupados.Contains(slot)) return slot;
        }

        return -1;
    }

    private static string Participantes(string juego) => juego switch
    {
        "relampago" => "participantes_relampago",
        "dibujo" => "participantes_dibujo",
        "crazycat" => "participantes_crazycat",
        "verdad" => "participantes_verdad",
        "rabbit" => "participantes_rabbit",
        _ => throw new ValidationException("juego", "Juego desconocido.")
    };
}
