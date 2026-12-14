using System.Data;
using Dapper;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using Npgsql;

namespace MiwiChat.Infrastructure.Postgres;

public sealed class VerdadRepositorio : IVerdadRepositorio
{
    private const int PasesMaximos = 2;
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(90);
    private readonly IDbConnectionFactory _db;
    private readonly IJuegoRepositorio _juegos;
    private readonly IAlmacenArchivos _archivos;
    private readonly ISocialRepositorio _social;

    public VerdadRepositorio(IDbConnectionFactory db, IJuegoRepositorio juegos, IAlmacenArchivos archivos, ISocialRepositorio social)
    {
        _db = db;
        _juegos = juegos;
        _archivos = archivos;
        _social = social;
    }

    public async Task ConfigurarAsync(long usuarioId, long salaId, IReadOnlyList<string> categorias, int rondas, CancellationToken cancellationToken)
    {
        if (rondas is < 1 or > 3) throw new ValidationException("rondas", "Elige entre 1 y 3 vueltas.");
        var codigos = categorias.Select(c => c.Trim().ToLowerInvariant()).Where(c => c.Length > 0).Distinct().ToArray();
        if (codigos.Length == 0) throw new ValidationException("categorias", "Elige al menos una categoría.");
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        await ExigirAnfitrionAsync(cn, tx, usuarioId, salaId);
        await ExigirEsperaAsync(cn, tx, salaId);
        var ids = (await cn.QueryAsync<long>(
            "SELECT id FROM categorias_verdad WHERE activa AND codigo = ANY(@codigos)",
            new { codigos }, tx)).ToArray();
        if (ids.Length != codigos.Length) throw new ValidationException("categorias", "Hay una categoría que no existe.");
        if (await HayEroticaAsync(cn, tx, ids) && !await TodosAdultosAsync(cn, tx, salaId))
        {
            throw new AppException("La categoría erótica solo está disponible si todos tienen 18 años y la fecha de nacimiento en el perfil.", ErrorCodes.Forbidden);
        }

        await cn.ExecuteAsync("DELETE FROM sala_verdad_categorias WHERE sala_id = @salaId", new { salaId }, tx);
        foreach (var id in ids)
        {
            await cn.ExecuteAsync(
                "INSERT INTO sala_verdad_categorias (sala_id, categoria_id) VALUES (@salaId, @id)",
                new { salaId, id }, tx);
        }

        await cn.ExecuteAsync(
            "UPDATE salas_verdad SET rondas = @rondas, actualizado_at = NOW() WHERE id = @salaId",
            new { salaId, rondas }, tx);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task ConsentirAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        if (!await EsAdultoAsync(cn, null, usuarioId))
        {
            throw new AppException("Para aceptar la categoría erótica hace falta tener 18 años y la fecha de nacimiento en el perfil.", ErrorCodes.Forbidden);
        }

        var filas = await cn.ExecuteAsync(
            """
            UPDATE participantes_verdad SET consentimiento_adulto = TRUE
            WHERE sala_id = @salaId AND usuario_id = @usuarioId
            """,
            new { salaId, usuarioId });
        if (filas == 0) throw new AppException("No estás en esta sala.", ErrorCodes.Forbidden);
    }

    public async Task<SalaJuegoDto> IniciarAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        await ExigirAnfitrionAsync(cn, tx, usuarioId, salaId);
        await ExigirEsperaAsync(cn, tx, salaId);
        var jugadores = await OrdenAsync(cn, tx, salaId);
        if (jugadores.Count < 2) throw new ValidationException("sala", "Hacen falta al menos dos personas.");
        var categorias = await IdsCategoriasAsync(cn, tx, salaId);
        if (categorias.Length == 0) throw new ValidationException("categorias", "Elige al menos una categoría.");
        if (await HayEroticaAsync(cn, tx, categorias))
        {
            if (!await TodosAdultosAsync(cn, tx, salaId))
            {
                throw new AppException("La categoría erótica solo está disponible si todos tienen 18 años y la fecha de nacimiento en el perfil.", ErrorCodes.Forbidden);
            }

            if (!await TodosConsintieronAsync(cn, tx, salaId))
            {
                throw new AppException("Cada persona tiene que aceptar la categoría erótica antes de iniciar.", ErrorCodes.Forbidden);
            }
        }

        await cn.ExecuteAsync("DELETE FROM turnos_verdad WHERE sala_id = @salaId", new { salaId }, tx);
        await cn.ExecuteAsync("UPDATE participantes_verdad SET pases_usados = 0 WHERE sala_id = @salaId", new { salaId }, tx);
        await cn.ExecuteAsync(
            """
            UPDATE salas_verdad
            SET estado = 'en_juego', fase = 'elegir', vuelta = 1, turno_usuario_id = @turno,
                vence_at = @vence, iniciado_at = NOW(), terminado_at = NULL, actualizado_at = NOW()
            WHERE id = @salaId
            """,
            new { salaId, turno = jugadores[0], vence = DateTimeOffset.UtcNow.Add(Plazo) }, tx);
        await tx.CommitAsync(cancellationToken);
        return await _juegos.ObtenerAsync("verdad", usuarioId, salaId, cancellationToken);
    }

    public Task<EstadoVerdadDto> EstadoAsync(long usuarioId, long salaId, CancellationToken cancellationToken) =>
        LeerEstadoAsync(usuarioId, salaId, cancellationToken);

    public async Task<EstadoVerdadDto> ElegirAsync(long usuarioId, long salaId, string modalidad, CancellationToken cancellationToken)
    {
        var modo = modalidad.Trim().ToLowerInvariant();
        if (modo is not ("verdad" or "reto")) throw new ValidationException("modalidad", "Elige verdad o reto.");
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        var sala = await BloquearAsync(cn, tx, salaId);
        ExigirTurno(sala, usuarioId, "elegir");
        var carta = modo == "verdad"
            ? await SacarPreguntaAsync(cn, tx, salaId)
            : await SacarRetoAsync(cn, tx, salaId);
        if (carta is null)
        {
            var cerro = await CerrarPorFaltaAsync(cn, tx, salaId);
            await tx.CommitAsync(cancellationToken);
            if (cerro) await _juegos.SumarPartidasTerminadasAsync("verdad", salaId, cancellationToken);
            return await LeerEstadoAsync(usuarioId, salaId, cancellationToken);
        }

        var numero = await cn.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(numero), 0) + 1 FROM turnos_verdad WHERE sala_id = @salaId", new { salaId }, tx);
        await cn.ExecuteAsync(
            """
            INSERT INTO turnos_verdad (sala_id, usuario_id, numero, modalidad, pregunta_id, reto_id, estado)
            VALUES (@salaId, @usuarioId, @numero, @modo, @preguntaId, @retoId, 'pendiente')
            """,
            new { salaId, usuarioId, numero, modo, carta.Value.PreguntaId, carta.Value.RetoId }, tx);
        await cn.ExecuteAsync(
            "UPDATE salas_verdad SET fase = 'responder', vence_at = @vence, actualizado_at = NOW() WHERE id = @salaId",
            new { salaId, vence = DateTimeOffset.UtcNow.Add(Plazo) }, tx);
        await tx.CommitAsync(cancellationToken);
        return await LeerEstadoAsync(usuarioId, salaId, cancellationToken);
    }

    public async Task<EstadoVerdadDto> ResponderAsync(long usuarioId, long salaId, string? texto, ArchivoEntrante? archivo, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        var sala = await BloquearAsync(cn, tx, salaId);
        ExigirTurno(sala, usuarioId, "responder");
        var turno = await TurnoPendienteAsync(cn, tx, salaId, usuarioId);
        var tipo = turno.Tipo ?? "texto";
        string? url = null;
        string? mime = null;
        var limpio = texto?.Trim();
        if (tipo == "texto")
        {
            if (string.IsNullOrWhiteSpace(limpio)) throw new ValidationException("texto", "Escribe una respuesta.");
            if (limpio.Length > 300) throw new ValidationException("texto", "La respuesta admite hasta 300 caracteres.");
        }
        else
        {
            if (archivo is null || archivo.Contenido.Length == 0) throw new ValidationException("archivo", "Adjunta la respuesta del reto.");
            ValidarArchivo(tipo, archivo);
            var guardado = await _archivos.GuardarAsync($"verdad/{salaId}", archivo, cancellationToken);
            url = guardado.Url;
            mime = guardado.MimeType;
            limpio = null;
        }

        var filas = await cn.ExecuteAsync(
            """
            UPDATE turnos_verdad
            SET estado = 'respondido', texto = @limpio, url = @url, mime = @mime, respondido_at = NOW()
            WHERE id = @id AND estado = 'pendiente'
            """,
            new { turno.Id, limpio, url, mime }, tx);
        if (filas == 0) throw new AppException("Este turno ya fue respondido.", ErrorCodes.Conflict);
        var termino = await AvanzarAsync(cn, tx, salaId, sala.TurnoUsuarioId, sala.Vuelta, sala.Rondas);
        await tx.CommitAsync(cancellationToken);
        if (termino) await _juegos.SumarPartidasTerminadasAsync("verdad", salaId, cancellationToken);
        return await LeerEstadoAsync(usuarioId, salaId, cancellationToken);
    }

    public async Task<EstadoVerdadDto> RechazarAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        var sala = await BloquearAsync(cn, tx, salaId);
        ExigirTurno(sala, usuarioId, "responder");
        var turno = await TurnoPendienteAsync(cn, tx, salaId, usuarioId);
        if (turno.Modalidad != "reto") throw new ValidationException("turno", "Solo se puede rechazar un reto.");
        var pases = await cn.ExecuteScalarAsync<int>(
            "SELECT pases_usados FROM participantes_verdad WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { salaId, usuarioId }, tx);
        if (pases >= PasesMaximos) throw new AppException("Ya usaste tus dos pases de esta partida.", ErrorCodes.Conflict);
        await cn.ExecuteAsync(
            "UPDATE turnos_verdad SET estado = 'rechazado', respondido_at = NOW() WHERE id = @id AND estado = 'pendiente'",
            new { turno.Id }, tx);
        await cn.ExecuteAsync(
            "UPDATE participantes_verdad SET pases_usados = pases_usados + 1 WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { salaId, usuarioId }, tx);
        await cn.ExecuteAsync(
            "UPDATE salas_verdad SET fase = 'elegir', vence_at = @vence, actualizado_at = NOW() WHERE id = @salaId",
            new { salaId, vence = DateTimeOffset.UtcNow.Add(Plazo) }, tx);
        await tx.CommitAsync(cancellationToken);
        return await LeerEstadoAsync(usuarioId, salaId, cancellationToken);
    }

    public async Task ReportarAsync(long usuarioId, long salaId, long? turnoId, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        var dentro = await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM participantes_verdad WHERE sala_id = @salaId AND usuario_id = @usuarioId)",
            new { salaId, usuarioId });
        if (!dentro) throw new AppException("No estás en esta sala.", ErrorCodes.Forbidden);
        var reportado = await cn.ExecuteScalarAsync<long?>(
            """
            SELECT COALESCE(
                (SELECT usuario_id FROM turnos_verdad WHERE sala_id = @salaId AND (@turnoId IS NULL OR id = @turnoId) ORDER BY id DESC LIMIT 1),
                (SELECT anfitrion_id FROM salas_verdad WHERE id = @salaId))
            """,
            new { salaId, turnoId });
        if (reportado is null || reportado == usuarioId)
        {
            throw new ValidationException("reporte", "No hay otra persona a quien reportar en este turno.");
        }

        await _social.ReportarAsync(
            usuarioId,
            reportado.Value,
            "contenido_inapropiado",
            $"Contenido de Verdad o Reto. Sala {salaId}. Turno {turnoId?.ToString() ?? "actual"}.",
            null,
            null,
            cancellationToken);
    }

    public async Task TrasSalidaAsync(long salaId, CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        await using var tx = await cn.BeginTransactionAsync(cancellationToken);
        var sala = await cn.QuerySingleOrDefaultAsync<SalaFila>(
            "SELECT id, anfitrion_id, estado, rondas, vuelta, turno_usuario_id, fase, vence_at FROM salas_verdad WHERE id = @salaId FOR UPDATE",
            new { salaId }, tx);
        if (sala is null || sala.Estado != "en_juego" || sala.Fase is "fin" or null)
        {
            await tx.CommitAsync(cancellationToken);
            return;
        }

        var orden = await OrdenAsync(cn, tx, salaId);
        var termino = false;
        if (orden.Count < 2)
        {
            termino = await CerrarPorFaltaAsync(cn, tx, salaId);
        }
        else if (sala.TurnoUsuarioId is long turno && !orden.Contains(turno))
        {
            await cn.ExecuteAsync(
                "UPDATE turnos_verdad SET estado = 'vencido', respondido_at = NOW() WHERE sala_id = @salaId AND estado = 'pendiente'",
                new { salaId }, tx);
            termino = await AvanzarAsync(cn, tx, salaId, turno, sala.Vuelta, sala.Rondas, orden);
        }

        await tx.CommitAsync(cancellationToken);
        if (termino) await _juegos.SumarPartidasTerminadasAsync("verdad", salaId, cancellationToken);
    }

    public async Task<IReadOnlyList<long>> VencerAsync(CancellationToken cancellationToken)
    {
        await using var cn = await AbrirAsync(cancellationToken);
        var ids = (await cn.QueryAsync<long>(
            """
            SELECT id FROM salas_verdad
            WHERE estado = 'en_juego' AND fase IN ('elegir', 'responder') AND vence_at IS NOT NULL AND vence_at <= NOW()
            """)).ToArray();
        var tocadas = new List<long>();
        foreach (var salaId in ids)
        {
            await using var tx = await cn.BeginTransactionAsync(cancellationToken);
            var sala = await cn.QuerySingleOrDefaultAsync<SalaFila>(
                """
                SELECT id, anfitrion_id, estado, rondas, vuelta, turno_usuario_id, fase, vence_at
                FROM salas_verdad WHERE id = @salaId
                  AND estado = 'en_juego' AND fase IN ('elegir', 'responder') AND vence_at <= NOW()
                FOR UPDATE SKIP LOCKED
                """,
                new { salaId }, tx);
            var termino = false;
            if (sala?.TurnoUsuarioId is long turno)
            {
                await cn.ExecuteAsync(
                    "UPDATE turnos_verdad SET estado = 'vencido', respondido_at = NOW() WHERE sala_id = @salaId AND estado = 'pendiente'",
                    new { salaId }, tx);
                termino = await AvanzarAsync(cn, tx, salaId, turno, sala.Vuelta, sala.Rondas);
                tocadas.Add(salaId);
            }

            await tx.CommitAsync(cancellationToken);
            if (termino) await _juegos.SumarPartidasTerminadasAsync("verdad", salaId, cancellationToken);
        }

        return tocadas;
    }

    private async Task<EstadoVerdadDto> LeerEstadoAsync(long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("verdad", usuarioId, salaId, cancellationToken);
        await using var cn = await AbrirAsync(cancellationToken);
        var meta = await cn.QuerySingleAsync<SalaFila>(
            "SELECT id, anfitrion_id, estado, rondas, vuelta, turno_usuario_id, fase, vence_at FROM salas_verdad WHERE id = @salaId",
            new { salaId });
        var categorias = (await cn.QueryAsync<string>(
            """
            SELECT c.codigo FROM sala_verdad_categorias sc
            JOIN categorias_verdad c ON c.id = sc.categoria_id
            WHERE sc.sala_id = @salaId ORDER BY c.id
            """,
            new { salaId })).ToArray();
        var consentidos = (await cn.QueryAsync<long>(
            "SELECT usuario_id FROM participantes_verdad WHERE sala_id = @salaId AND consentimiento_adulto",
            new { salaId })).ToArray();
        var pases = await cn.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(pases_usados), 0) FROM participantes_verdad WHERE sala_id = @salaId AND usuario_id = @usuarioId",
            new { salaId, usuarioId });
        var cartas = (await cn.QueryAsync<CartaVerdadDto>(
            """
            SELECT t.id, t.usuario_id, u.nombre_usuario, t.modalidad, t.estado,
                   COALESCE(p.texto, r.descripcion) AS texto_carta,
                   COALESCE(r.tipo_respuesta, 'texto') AS tipo_respuesta,
                   t.texto AS respuesta, t.url, t.mime
            FROM turnos_verdad t
            JOIN usuarios u ON u.id = t.usuario_id
            LEFT JOIN preguntas_verdad p ON p.id = t.pregunta_id
            LEFT JOIN retos_verdad r ON r.id = t.reto_id
            WHERE t.sala_id = @salaId
            ORDER BY t.id
            """,
            new { salaId })).ToArray();
        var pendiente = cartas.LastOrDefault(c => c.Estado == "pendiente");
        var nombre = sala.Participantes.FirstOrDefault(p => p.UsuarioId == meta.TurnoUsuarioId)?.NombreUsuario;
        return new EstadoVerdadDto
        {
            Sala = sala,
            Fase = meta.Fase,
            TurnoUsuarioId = meta.TurnoUsuarioId,
            TurnoNombre = nombre,
            VenceAt = meta.VenceAt,
            Vuelta = meta.Vuelta,
            Rondas = meta.Rondas,
            Categorias = categorias,
            EroticaDisponible = await SalaPuedeEroticaAsync(cn, null, salaId),
            Consentidos = consentidos,
            PasesUsados = pases,
            PasesMaximos = PasesMaximos,
            Carta = meta.Fase == "responder" ? pendiente : null,
            Respuestas = cartas.Where(c => c.Estado is "respondido" or "rechazado" or "vencido").ToArray()
        };
    }

    private async Task<bool> AvanzarAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId, long? turnoActual, int vuelta, int rondas, IReadOnlyList<long>? orden = null)
    {
        orden ??= await OrdenAsync(cn, tx, salaId);
        if (orden.Count == 0)
        {
            return await CerrarPorFaltaAsync(cn, tx, salaId);
        }

        var indice = turnoActual is long actual ? orden.ToList().IndexOf(actual) : -1;
        var siguiente = indice + 1;
        if (siguiente >= orden.Count)
        {
            siguiente = 0;
            vuelta++;
        }

        if (vuelta > rondas)
        {
            var cerro = await cn.ExecuteAsync(
                "UPDATE salas_verdad SET fase = 'fin', turno_usuario_id = NULL, vence_at = NULL, actualizado_at = NOW() WHERE id = @salaId AND fase <> 'fin'",
                new { salaId }, tx);
            return cerro > 0;
        }

        await cn.ExecuteAsync(
            """
            UPDATE salas_verdad
            SET fase = 'elegir', vuelta = @vuelta, turno_usuario_id = @turno, vence_at = @vence, actualizado_at = NOW()
            WHERE id = @salaId
            """,
            new { salaId, vuelta, turno = orden[siguiente], vence = DateTimeOffset.UtcNow.Add(Plazo) }, tx);
        return false;
    }

    private static async Task<bool> CerrarPorFaltaAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId)
    {
        var cambio = await cn.ExecuteAsync(
            "UPDATE salas_verdad SET fase = 'fin', turno_usuario_id = NULL, vence_at = NULL, actualizado_at = NOW() WHERE id = @salaId AND fase IS DISTINCT FROM 'fin'",
            new { salaId }, tx);
        return cambio > 0;
    }

    private static async Task<(long? PreguntaId, long? RetoId, string? Tipo)?> SacarPreguntaAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId)
    {
        var id = await cn.ExecuteScalarAsync<long?>(
            """
            SELECT p.id FROM preguntas_verdad p
            JOIN sala_verdad_categorias sc ON sc.categoria_id = p.categoria_id
            WHERE sc.sala_id = @salaId AND p.activa
            ORDER BY EXISTS (
                SELECT 1 FROM turnos_verdad t WHERE t.sala_id = @salaId AND t.pregunta_id = p.id
            ), RANDOM()
            LIMIT 1
            """,
            new { salaId }, tx);
        return id is null ? null : (id, null, "texto");
    }

    private static async Task<(long? PreguntaId, long? RetoId, string? Tipo)?> SacarRetoAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId)
    {
        var fila = await cn.QuerySingleOrDefaultAsync<RetoElegido>(
            """
            SELECT r.id, r.tipo_respuesta AS tipo FROM retos_verdad r
            JOIN sala_verdad_categorias sc ON sc.categoria_id = r.categoria_id
            WHERE sc.sala_id = @salaId AND r.activa
            ORDER BY EXISTS (
                SELECT 1 FROM turnos_verdad t WHERE t.sala_id = @salaId AND t.reto_id = r.id
            ), RANDOM()
            LIMIT 1
            """,
            new { salaId }, tx);
        return fila is null ? null : (null, fila.Id, fila.Tipo);
    }

    private static async Task<TurnoFila> TurnoPendienteAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId, long usuarioId)
    {
        return await cn.QuerySingleOrDefaultAsync<TurnoFila>(
            """
            SELECT t.id, t.modalidad, COALESCE(r.tipo_respuesta, 'texto') AS tipo
            FROM turnos_verdad t
            LEFT JOIN retos_verdad r ON r.id = t.reto_id
            WHERE t.sala_id = @salaId AND t.usuario_id = @usuarioId AND t.estado = 'pendiente'
            ORDER BY t.id DESC LIMIT 1
            """,
            new { salaId, usuarioId }, tx) ?? throw new AppException("No hay un reto o verdad pendiente.", ErrorCodes.Conflict);
    }

    private static void ValidarArchivo(string tipo, ArchivoEntrante archivo)
    {
        var mime = (archivo.ContentType ?? "").ToLowerInvariant();
        var nombre = archivo.Nombre.ToLowerInvariant();
        var tamano = archivo.Contenido.Length;
        var ok = tipo switch
        {
            "audio" => tamano <= 2 * 1024 * 1024 && (mime.StartsWith("audio/") || nombre.EndsWith(".wav") || nombre.EndsWith(".m4a") || nombre.EndsWith(".mp3")),
            "foto" => tamano <= 8 * 1024 * 1024 && (mime is "image/jpeg" or "image/png" or "image/webp" || nombre.EndsWith(".jpg") || nombre.EndsWith(".jpeg") || nombre.EndsWith(".png") || nombre.EndsWith(".webp")),
            "video" => tamano <= 20 * 1024 * 1024 && (mime is "video/mp4" or "video/quicktime" || nombre.EndsWith(".mp4") || nombre.EndsWith(".mov")),
            _ => false
        };
        if (!ok) throw new ValidationException("archivo", "El archivo no cumple el tipo o el tamaño de este reto.");
    }

    private static void ExigirTurno(SalaFila sala, long usuarioId, string fase)
    {
        if (sala.Estado != "en_juego" || sala.Fase != fase || sala.TurnoUsuarioId != usuarioId)
        {
            throw new AppException("No es tu turno.", ErrorCodes.Conflict);
        }
    }

    private static async Task ExigirAnfitrionAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long usuarioId, long salaId)
    {
        var ok = await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM salas_verdad WHERE id = @salaId AND anfitrion_id = @usuarioId)",
            new { salaId, usuarioId }, tx);
        if (!ok) throw new AppException("Solo el anfitrión puede hacer eso.", ErrorCodes.Forbidden);
    }

    private static async Task ExigirEsperaAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId)
    {
        var estado = await cn.ExecuteScalarAsync<string>("SELECT estado FROM salas_verdad WHERE id = @salaId", new { salaId }, tx);
        if (estado is null) throw new NotFoundException("La sala no existe.");
        if (estado != "esperando") throw new AppException("La partida ya empezó.", ErrorCodes.Conflict);
    }

    private static async Task<bool> HayEroticaAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long[] ids) =>
        await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM categorias_verdad WHERE id = ANY(@ids) AND es_adulta)",
            new { ids }, tx);

    private static async Task<bool> SalaPuedeEroticaAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long salaId) =>
        await TodosAdultosAsync(cn, tx, salaId) && await TodosConsintieronAsync(cn, tx, salaId);

    private static async Task<bool> TodosAdultosAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long salaId)
    {
        var jugadores = (await cn.QueryAsync<long>(
            "SELECT usuario_id FROM participantes_verdad WHERE sala_id = @salaId",
            new { salaId }, tx)).ToArray();
        if (jugadores.Length == 0) return false;
        foreach (var jugador in jugadores)
        {
            if (!await EsAdultoAsync(cn, tx, jugador)) return false;
        }

        return true;
    }

    private static async Task<bool> TodosConsintieronAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long salaId)
    {
        var hay = await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM participantes_verdad WHERE sala_id = @salaId)",
            new { salaId }, tx);
        if (!hay) return false;
        return !await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM participantes_verdad WHERE sala_id = @salaId AND NOT consentimiento_adulto)",
            new { salaId }, tx);
    }

    private static async Task<bool> EsAdultoAsync(NpgsqlConnection cn, NpgsqlTransaction? tx, long usuarioId)
    {
        var crudo = await cn.ExecuteScalarAsync<object>(
            "SELECT fecha_nacimiento FROM perfiles_usuario WHERE usuario_id = @usuarioId",
            new { usuarioId }, tx);
        DateOnly? nacimiento = crudo switch
        {
            DateOnly dia => dia,
            DateTime fecha => DateOnly.FromDateTime(fecha),
            _ => null
        };
        if (nacimiento is null) return false;
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var edad = hoy.Year - nacimiento.Value.Year;
        if (nacimiento.Value > hoy.AddYears(-edad)) edad--;
        return edad >= 18;
    }

    private static async Task<long[]> IdsCategoriasAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId) =>
        (await cn.QueryAsync<long>("SELECT categoria_id FROM sala_verdad_categorias WHERE sala_id = @salaId", new { salaId }, tx)).ToArray();

    private static async Task<IReadOnlyList<long>> OrdenAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId) =>
        (await cn.QueryAsync<long>("SELECT usuario_id FROM participantes_verdad WHERE sala_id = @salaId ORDER BY id", new { salaId }, tx)).ToArray();

    private static async Task<SalaFila> BloquearAsync(NpgsqlConnection cn, NpgsqlTransaction tx, long salaId) =>
        await cn.QuerySingleOrDefaultAsync<SalaFila>(
            "SELECT id, anfitrion_id, estado, rondas, vuelta, turno_usuario_id, fase, vence_at FROM salas_verdad WHERE id = @salaId FOR UPDATE",
            new { salaId }, tx) ?? throw new NotFoundException("La sala no existe.");

    private async Task<NpgsqlConnection> AbrirAsync(CancellationToken cancellationToken)
    {
        var cn = await _db.OpenAsync(cancellationToken);
        await VerdadEsquema.AsegurarAsync(cn);
        return cn;
    }

    private sealed class SalaFila
    {
        public long Id { get; set; }
        public long AnfitrionId { get; set; }
        public string Estado { get; set; } = "";
        public int Rondas { get; set; }
        public int Vuelta { get; set; }
        public long? TurnoUsuarioId { get; set; }
        public string? Fase { get; set; }
        public DateTimeOffset? VenceAt { get; set; }
    }

    private sealed class RetoElegido
    {
        public long Id { get; set; }
        public string Tipo { get; set; } = "";
    }

    private sealed class TurnoFila
    {
        public long Id { get; set; }
        public string Modalidad { get; set; } = "";
        public string? Tipo { get; set; }
    }
}
