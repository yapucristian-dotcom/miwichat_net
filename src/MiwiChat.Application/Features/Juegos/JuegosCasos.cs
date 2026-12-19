using System.Text.Json.Nodes;
using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Juegos;

namespace MiwiChat.Application.Features.Juegos;

public sealed record ListarSalasJuegoQuery(string Juego, long UsuarioId) : IRequest<ListaDto<SalaJuegoDto>>;
public sealed class ListarSalasJuegoHandler : IRequestHandler<ListarSalasJuegoQuery, ListaDto<SalaJuegoDto>>
{
    private readonly IJuegoRepositorio _juegos;
    public ListarSalasJuegoHandler(IJuegoRepositorio juegos) => _juegos = juegos;
    public Task<ListaDto<SalaJuegoDto>> Handle(ListarSalasJuegoQuery request, CancellationToken cancellationToken) =>
        _juegos.ListarAsync(request.Juego, request.UsuarioId, cancellationToken);
}

public sealed record CrearSalaJuegoCommand(string Juego, long UsuarioId, string Nombre, string? Modo, long? IdiomaId, long? PaisId, int? Rondas) : IRequest<SalaJuegoDto>;
public sealed class CrearSalaJuegoHandler : IRequestHandler<CrearSalaJuegoCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public CrearSalaJuegoHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(CrearSalaJuegoCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.CrearAsync(request.Juego, request.UsuarioId, request.Nombre, request.Modo, request.IdiomaId, request.PaisId, request.Rondas, cancellationToken);
        await _tiempo.PublicarAsync($"{request.Juego}:salas", EventoSala(request.Juego), new { sala }, cancellationToken);
        return sala;
    }

    internal static string EventoSala(string juego) => juego switch
    {
        "relampago" => "relampago.sala",
        "dibujo" => "dibujo.sala",
        "verdad" => "verdad.sala",
        "rabbit" => "rabbit.sala",
        _ => "crazycat.sala"
    };
}

public sealed record VerSalaJuegoQuery(string Juego, long UsuarioId, long SalaId) : IRequest<SalaJuegoDto>;
public sealed class VerSalaJuegoHandler : IRequestHandler<VerSalaJuegoQuery, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    public VerSalaJuegoHandler(IJuegoRepositorio juegos) => _juegos = juegos;
    public Task<SalaJuegoDto> Handle(VerSalaJuegoQuery request, CancellationToken cancellationToken) =>
        _juegos.ObtenerAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
}

public sealed record UnirseSalaJuegoCommand(string Juego, long UsuarioId, long SalaId) : IRequest<SalaJuegoDto>;
public sealed class UnirseSalaJuegoHandler : IRequestHandler<UnirseSalaJuegoCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public UnirseSalaJuegoHandler(IJuegoRepositorio juegos, IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(UnirseSalaJuegoCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.UnirseAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        await PublicarSalaAsync(_tiempo, request.Juego, sala, cancellationToken);
        if (request.Juego == "verdad")
        {
            var estado = await _verdad.EstadoAsync(request.UsuarioId, request.SalaId, cancellationToken);
            await _tiempo.PublicarAsync($"verdad:{request.SalaId}", "verdad.estado", estado, cancellationToken);
        }

        return sala;
    }

    internal static Task PublicarSalaAsync(IEmisorTiempoReal tiempo, string juego, SalaJuegoDto sala, CancellationToken cancellationToken) =>
        Task.WhenAll(
            tiempo.PublicarAsync($"{juego}:salas", CrearSalaJuegoHandler.EventoSala(juego), new { sala }, cancellationToken),
            tiempo.PublicarAsync($"{juego}:{sala.Id}", CrearSalaJuegoHandler.EventoSala(juego), new { sala }, cancellationToken));
}

public sealed record SalirSalaJuegoCommand(string Juego, long UsuarioId, long SalaId) : IRequest<SalaJuegoDto>;
public sealed class SalirSalaJuegoHandler : IRequestHandler<SalirSalaJuegoCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public SalirSalaJuegoHandler(IJuegoRepositorio juegos, IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(SalirSalaJuegoCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.SalirAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        if (request.Juego == "verdad")
        {
            await _verdad.TrasSalidaAsync(request.SalaId, cancellationToken);
            sala = await _juegos.ObtenerAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
            await _tiempo.PublicarAsync($"verdad:{request.SalaId}", "verdad.estado", await _verdad.EstadoAsync(request.UsuarioId, request.SalaId, cancellationToken), cancellationToken);
        }

        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, request.Juego, sala, cancellationToken);
        return sala;
    }
}

public sealed record ConfigurarSalaCommand(string Juego, long UsuarioId, long SalaId, string? Modo, long? IdiomaId, long? PaisId, int? Rondas) : IRequest<SalaJuegoDto>;
public sealed class ConfigurarSalaHandler : IRequestHandler<ConfigurarSalaCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public ConfigurarSalaHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(ConfigurarSalaCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ConfigurarAsync(request.Juego, request.UsuarioId, request.SalaId, request.Modo, request.IdiomaId, request.PaisId, request.Rondas, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, request.Juego, sala, cancellationToken);
        return sala;
    }
}

public sealed record EquipoCrazycatCommand(long UsuarioId, long SalaId, int Equipo) : IRequest<SalaJuegoDto>;
public sealed class EquipoCrazycatHandler : IRequestHandler<EquipoCrazycatCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public EquipoCrazycatHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(EquipoCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.EquipoAsync("crazycat", request.UsuarioId, request.SalaId, request.Equipo, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "crazycat", sala, cancellationToken);
        return sala;
    }
}

public sealed record ElegirMobileCrazycatCommand(long UsuarioId, long SalaId, string Mobile, bool? Coraza) : IRequest<SalaJuegoDto>;
public sealed class ElegirMobileCrazycatHandler : IRequestHandler<ElegirMobileCrazycatCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public ElegirMobileCrazycatHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(ElegirMobileCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ElegirMobileAsync(request.UsuarioId, request.SalaId, request.Mobile, request.Coraza, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "crazycat", sala, cancellationToken);
        return sala;
    }
}

public sealed record ListoCrazycatCommand(long UsuarioId, long SalaId, bool Listo) : IRequest<SalaJuegoDto>;
public sealed class ListoCrazycatHandler : IRequestHandler<ListoCrazycatCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public ListoCrazycatHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(ListoCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ListoAsync(request.UsuarioId, request.SalaId, request.Listo, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "crazycat", sala, cancellationToken);
        return sala;
    }
}

public sealed record ConfigurarEscenarioCrazycatCommand(long UsuarioId, long SalaId, string? Mapa, int? Segundos, bool? SsSiempre, string? Modo) : IRequest<SalaJuegoDto>;
public sealed class ConfigurarEscenarioCrazycatHandler : IRequestHandler<ConfigurarEscenarioCrazycatCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEmisorTiempoReal _tiempo;
    public ConfigurarEscenarioCrazycatHandler(IJuegoRepositorio juegos, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(ConfigurarEscenarioCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ConfigurarEscenarioAsync(request.UsuarioId, request.SalaId, request.Mapa, request.Segundos, request.SsSiempre, request.Modo, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "crazycat", sala, cancellationToken);
        return sala;
    }
}

public sealed record IniciarPartidaCommand(string Juego, long UsuarioId, long SalaId) : IRequest<SalaJuegoDto>;
public sealed class IniciarPartidaHandler : IRequestHandler<IniciarPartidaCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IVerdadRepositorio _verdad;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public IniciarPartidaHandler(IJuegoRepositorio juegos, IVerdadRepositorio verdad, IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _verdad = verdad;
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(IniciarPartidaCommand request, CancellationToken cancellationToken)
    {
        if (request.Juego == "verdad")
        {
            var salaVerdad = await _verdad.IniciarAsync(request.UsuarioId, request.SalaId, cancellationToken);
            await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "verdad", salaVerdad, cancellationToken);
            await _tiempo.PublicarAsync($"verdad:{request.SalaId}", "verdad.estado", await _verdad.EstadoAsync(request.UsuarioId, request.SalaId, cancellationToken), cancellationToken);
            return salaVerdad;
        }

        var sala = await _juegos.IniciarAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        if (request.Juego is "crazycat" or "rabbit")
        {
            await _estado.ReiniciarAccionesAsync(request.Juego, sala.Id, cancellationToken);
        }
        var participantes = await _juegos.ParticipantesAsync(request.Juego, request.SalaId, cancellationToken);
        if (participantes.Count < 1)
        {
            throw new ValidationException("sala", "No hay jugadores en la sala.");
        }

        var ahora = DateTimeOffset.UtcNow;
        JsonObject vivo = request.Juego switch
        {
            "relampago" => await EstadoRelampagoAsync(sala, participantes, ahora, cancellationToken),
            "dibujo" => await EstadoDibujoAsync(sala, participantes, ahora, cancellationToken),
            "rabbit" => EstadoRabbit(sala, ahora),
            _ => EstadoCrazycat(sala, participantes, ahora)
        };
        await _estado.GuardarAsync(request.Juego, sala.Id, vivo.ToJsonString(), true, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, request.Juego, sala, cancellationToken);
        if (request.Juego is not ("crazycat" or "rabbit"))
        {
            await _tiempo.PublicarAsync($"{request.Juego}:{sala.Id}", $"{request.Juego}.estado", new { partida = VistaPublica(request.Juego, vivo, null) }, cancellationToken);
        }

        return sala;
    }

    private async Task<JsonObject> EstadoRelampagoAsync(SalaJuegoDto sala, IReadOnlyList<(long UsuarioId, string Nombre)> participantes, DateTimeOffset ahora, CancellationToken cancellationToken)
    {
        var preguntas = await _juegos.PreguntasAsync(sala.Modo, sala.Idioma?.Codigo, sala.Pais?.CodigoIso, 10, cancellationToken);
        if (preguntas.Count == 0) throw new ValidationException("sala", "No hay preguntas para este modo.");
        var banco = new JsonArray();
        var ids = new JsonArray();
        foreach (var pregunta in preguntas)
        {
            ids.Add(pregunta.Id);
            banco.Add(new JsonObject
            {
                ["enunciado"] = pregunta.Enunciado,
                ["opciones"] = new JsonArray(pregunta.Opciones.Select(o => (JsonNode)o).ToArray()),
                ["correcta"] = pregunta.Correcta
            });
        }

        var puntos = new JsonObject();
        var nombres = new JsonObject();
        foreach (var (id, nombre) in participantes)
        {
            puntos[id.ToString()] = 0;
            nombres[id.ToString()] = nombre;
        }

        var estado = new JsonObject
        {
            ["pregunta_ids"] = ids,
            ["banco"] = banco,
            ["total"] = preguntas.Count,
            ["puntos"] = puntos,
            ["nombres"] = nombres,
            ["latido"] = ahora.ToString("O")
        };
        RelampagoMotor.AbrirPregunta(estado, 0, ahora);
        return estado;
    }

    private async Task<JsonObject> EstadoDibujoAsync(SalaJuegoDto sala, IReadOnlyList<(long UsuarioId, string Nombre)> participantes, DateTimeOffset ahora, CancellationToken cancellationToken)
    {
        var palabras = await _juegos.PalabrasAsync(sala.Rondas ?? 6, cancellationToken);
        if (palabras.Count == 0) throw new ValidationException("sala", "No hay palabras para dibujar.");
        var jugadores = new JsonArray();
        var nombres = new JsonObject();
        var puntos = new JsonObject();
        foreach (var (id, nombre) in participantes)
        {
            jugadores.Add(id);
            nombres[id.ToString()] = nombre;
            puntos[id.ToString()] = 0;
        }

        var estado = new JsonObject
        {
            ["total"] = Math.Min(sala.Rondas ?? 6, palabras.Count),
            ["ronda"] = 0,
            ["jugadores"] = jugadores,
            ["nombres"] = nombres,
            ["puntos"] = puntos,
            ["palabras"] = new JsonArray(palabras.Select(p => (JsonNode)p).ToArray()),
            ["trazos"] = new JsonArray(),
            ["latido"] = ahora.ToString("O")
        };
        return DibujoMotor.Avanzar(estado, ahora);
    }

    private static JsonObject EstadoRabbit(SalaJuegoDto sala, DateTimeOffset ahora)
    {
        var jugadores = new JsonArray();
        foreach (var participante in sala.Participantes)
        {
            jugadores.Add(new JsonObject
            {
                ["usuario_id"] = participante.UsuarioId,
                ["slot"] = participante.Slot ?? 0
            });
        }

        return new JsonObject
        {
            ["fase"] = "en_juego",
            ["semilla"] = sala.Semilla ?? Random.Shared.Next(),
            ["modo"] = sala.Modo ?? "cooperativo",
            ["jugadores"] = jugadores,
            ["latido"] = ahora.ToString("O")
        };
    }

    private static JsonObject EstadoCrazycat(SalaJuegoDto sala, IReadOnlyList<(long UsuarioId, string Nombre)> participantes, DateTimeOffset ahora)
    {
        var jugadores = new JsonArray();
        foreach (var participante in sala.Participantes)
        {
            jugadores.Add(new JsonObject
            {
                ["usuario_id"] = participante.UsuarioId,
                ["equipo"] = participante.Equipo ?? 0,
                ["slot"] = participante.Slot ?? 0
            });
        }

        return new JsonObject
        {
            ["fase"] = "en_juego",
            ["semilla"] = sala.Semilla ?? Random.Shared.Next(),
            ["jugadores"] = jugadores,
            ["latido"] = ahora.ToString("O")
        };
    }

    public static object VistaPublica(string juego, JsonObject estado, long? usuarioId)
    {
        if (juego == "rabbit")
        {
            return estado;
        }

        if (juego == "dibujo")
        {
            var dibujante = Entero(estado, "dibujante_id") ?? 0;
            var faseDibujo = estado["fase"]?.GetValue<string>();
            var soy = usuarioId == dibujante;
            var acertador = Entero(estado, "acertador_id");
            return new
            {
                fase = faseDibujo,
                ronda = estado["ronda"]?.GetValue<int>() ?? 1,
                total = estado["total"]?.GetValue<int>() ?? 1,
                dibujante_id = dibujante,
                dibujante_nombre = Nombre(estado, dibujante),
                soy_dibujante = soy,
                palabra = soy || faseDibujo != "dibujo" ? estado["palabra"]?.GetValue<string>() : null,
                pista = estado["pista"]?.GetValue<string>() ?? DibujoMotor.Pista(estado["palabra"]?.GetValue<string>() ?? ""),
                acertador_id = acertador,
                acertador_nombre = acertador is long id ? Nombre(estado, id) : null,
                cierra_at = estado["cierra_at"]?.GetValue<string>(),
                revela_hasta = estado["revela_hasta"]?.GetValue<string>(),
                puntos = MarcadorDibujo(estado, dibujante),
                ganadores = Ganadores(estado)
            };
        }

        var fase = estado["fase"]?.GetValue<string>();
        return new
        {
            fase,
            ronda = estado["ronda"]?.GetValue<int>() ?? 1,
            total = estado["total"]?.GetValue<int>() ?? 1,
            enunciado = estado["enunciado"]?.GetValue<string>() ?? "",
            opciones = Opciones(estado),
            correcta = fase == "pregunta" ? null : estado["correcta"]?.GetValue<int>(),
            cierra_at = estado["cierra_at"]?.GetValue<string>(),
            revela_hasta = estado["revela_hasta"]?.GetValue<string>(),
            ganador_ronda_id = Entero(estado, "ganador_ronda_id"),
            puntos = Puntos(estado),
            mi_respuesta = usuarioId is null ? (int?)null : Respuesta(estado, usuarioId.Value),
            mi_acierto = usuarioId is null ? null : Acierto(estado, usuarioId.Value),
            ganadores = Ganadores(estado)
        };
    }

    private static string? Nombre(JsonObject estado, long id) =>
        (estado["nombres"] as JsonObject)?[id.ToString()]?.GetValue<string>();

    private static long? Entero(JsonObject estado, string campo) =>
        estado[campo] is JsonValue valor && valor.TryGetValue<long>(out var id) ? id : null;

    private static IEnumerable<object> MarcadorDibujo(JsonObject estado, long dibujante)
    {
        if (estado["puntos"] is not JsonObject puntos) yield break;
        var dibuja = estado["fase"]?.GetValue<string>() == "dibujo";
        foreach (var par in puntos)
        {
            var id = long.Parse(par.Key);
            yield return new
            {
                usuario_id = id,
                nombre_usuario = Nombre(estado, id) ?? "Jugador",
                puntos = par.Value?.GetValue<int>() ?? 0,
                dibuja = dibuja && id == dibujante
            };
        }
    }

    private static int? Respuesta(JsonObject estado, long id)
    {
        var nodo = (estado["respuestas"] as JsonObject)?[id.ToString()];
        return nodo is JsonValue valor && valor.TryGetValue<int>(out var opcion) ? opcion : null;
    }

    private static bool? Acierto(JsonObject estado, long id)
    {
        var respuesta = Respuesta(estado, id);
        if (respuesta is null) return null;
        return respuesta == (estado["correcta"]?.GetValue<int>() ?? -1);
    }

    private static string[] Opciones(JsonObject estado)
    {
        if (estado["opciones"] is not JsonArray lista) return [];
        return lista.Select(item => item is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : "").ToArray();
    }

    private static IEnumerable<object> Puntos(JsonObject estado)
    {
        if (estado["puntos"] is not JsonObject puntos) yield break;
        var respuestas = estado["respuestas"] as JsonObject;
        foreach (var par in puntos)
        {
            yield return new
            {
                usuario_id = long.Parse(par.Key),
                nombre_usuario = Nombre(estado, long.Parse(par.Key)) ?? "Jugador",
                puntos = par.Value?.GetValue<int>() ?? 0,
                respondio = respuestas?.ContainsKey(par.Key) == true
            };
        }
    }

    private static IEnumerable<long> Ganadores(JsonObject estado)
    {
        if (estado["fase"]?.GetValue<string>() != "fin" || estado["puntos"] is not JsonObject puntos) yield break;
        var max = puntos.Select(p => p.Value?.GetValue<int>() ?? 0).DefaultIfEmpty(0).Max();
        foreach (var par in puntos.Where(p => (p.Value?.GetValue<int>() ?? 0) == max))
        {
            yield return long.Parse(par.Key);
        }
    }
}

public sealed record EstadoPartidaQuery(string Juego, long UsuarioId, long SalaId, long DespuesTrazoId = 0) : IRequest<object>;
public sealed class EstadoPartidaHandler : IRequestHandler<EstadoPartidaQuery, object>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    public EstadoPartidaHandler(IJuegoRepositorio juegos, IEstadoPartida estado)
    {
        _juegos = juegos;
        _estado = estado;
    }

    public async Task<object> Handle(EstadoPartidaQuery request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        var json = await _estado.LeerAsync(request.Juego, request.SalaId, cancellationToken)
            ?? throw new NotFoundException("La partida no ha empezado.");
        var nodo = JsonNode.Parse(json) as JsonObject ?? new JsonObject();
        nodo["latido"] = DateTimeOffset.UtcNow.ToString("O");
        await _estado.GuardarAsync(request.Juego, request.SalaId, nodo.ToJsonString(), true, cancellationToken);
        var partida = IniciarPartidaHandler.VistaPublica(request.Juego, nodo, request.UsuarioId);
        if (request.Juego != "dibujo")
        {
            return new { sala, partida };
        }

        var trazos = await _estado.TrazosDesdeAsync("dibujo", request.SalaId, request.DespuesTrazoId, cancellationToken);
        return new
        {
            sala,
            partida,
            chat = Array.Empty<object>(),
            trazos = trazos.Trazos.Select(item => JsonNode.Parse(item)).ToArray(),
            trazos_desde = trazos.Desde,
            trazos_ultimo = trazos.Ultimo
        };
    }
}

public sealed record ResponderRelampagoCommand(long UsuarioId, long SalaId, int Ronda, int Opcion) : IRequest<object>;
public sealed class ResponderRelampagoHandler : IRequestHandler<ResponderRelampagoCommand, object>
{
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly IJuegoRepositorio _juegos;
    public ResponderRelampagoHandler(IEstadoPartida estado, IEmisorTiempoReal tiempo, IJuegoRepositorio juegos)
    {
        _estado = estado;
        _tiempo = tiempo;
        _juegos = juegos;
    }

    public async Task<object> Handle(ResponderRelampagoCommand request, CancellationToken cancellationToken)
    {
        if (request.Opcion is < 0 or > 3) throw new ValidationException("opcion", "Elige una de las cuatro respuestas.");
        var nodo = await LeerAsync(_estado, "relampago", request.SalaId, cancellationToken);
        if (nodo["fase"]?.GetValue<string>() != "pregunta") throw new ValidationException("opcion", "La pregunta ya cerró.");
        if ((nodo["ronda"]?.GetValue<int>() ?? 0) != request.Ronda) throw new ValidationException("ronda", "Esa pregunta ya no está activa.");
        var respuestas = nodo["respuestas"] as JsonObject ?? new JsonObject();
        var clave = request.UsuarioId.ToString();
        if (respuestas.ContainsKey(clave)) throw new ValidationException("opcion", "Ya respondiste.");
        respuestas[clave] = request.Opcion;
        nodo["respuestas"] = respuestas;
        var yaHayGanador = nodo["ganador_ronda_id"] is JsonValue ganador && ganador.TryGetValue<long>(out _);
        if (request.Opcion == (nodo["correcta"]?.GetValue<int>() ?? -1) && !yaHayGanador)
        {
            var puntos = nodo["puntos"] as JsonObject ?? new JsonObject();
            puntos[clave] = (puntos[clave]?.GetValue<int>() ?? 0) + 1;
            nodo["puntos"] = puntos;
            nodo["ganador_ronda_id"] = request.UsuarioId;
            nodo["fase"] = "resultado";
            nodo["revela_hasta"] = DateTimeOffset.UtcNow.AddSeconds(RelampagoMotor.SegundosResultado).ToString("O");
            nodo["cierra_at"] = null;
        }

        await _estado.GuardarAsync("relampago", request.SalaId, nodo.ToJsonString(), true, cancellationToken);
        var sala = await _juegos.ObtenerAsync("relampago", request.UsuarioId, request.SalaId, cancellationToken);
        await _tiempo.PublicarAsync($"relampago:{request.SalaId}", "relampago.estado", new { sala, partida = IniciarPartidaHandler.VistaPublica("relampago", nodo, null) }, cancellationToken);
        return new { sala, partida = IniciarPartidaHandler.VistaPublica("relampago", nodo, request.UsuarioId) };
    }

    internal static async Task<JsonObject> LeerAsync(IEstadoPartida estado, string juego, long salaId, CancellationToken cancellationToken)
    {
        var json = await estado.LeerAsync(juego, salaId, cancellationToken) ?? throw new NotFoundException("La partida no ha empezado.");
        return JsonNode.Parse(json) as JsonObject ?? throw new NotFoundException("La partida no tiene estado.");
    }
}

public sealed record AdivinarDibujoCommand(long UsuarioId, long SalaId, int Ronda, string Texto) : IRequest<object>;
public sealed class AdivinarDibujoHandler : IRequestHandler<AdivinarDibujoCommand, object>
{
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly IJuegoRepositorio _juegos;
    public AdivinarDibujoHandler(IEstadoPartida estado, IEmisorTiempoReal tiempo, IJuegoRepositorio juegos)
    {
        _estado = estado;
        _tiempo = tiempo;
        _juegos = juegos;
    }

    public async Task<object> Handle(AdivinarDibujoCommand request, CancellationToken cancellationToken)
    {
        var nodo = await ResponderRelampagoHandler.LeerAsync(_estado, "dibujo", request.SalaId, cancellationToken);
        var sala = await _juegos.ObtenerAsync("dibujo", request.UsuarioId, request.SalaId, cancellationToken);
        if (nodo["fase"]?.GetValue<string>() != "dibujo") throw new ValidationException("texto", "Ahora no se puede adivinar.");
        if ((nodo["ronda"]?.GetValue<int>() ?? 0) != request.Ronda) throw new ValidationException("ronda", "Esa ronda ya no está activa.");
        var dibujante = nodo["dibujante_id"]?.GetValue<long>() ?? 0;
        if (dibujante == request.UsuarioId) throw new ValidationException("texto", "El dibujante no adivina.");
        var palabra = nodo["palabra"]?.GetValue<string>() ?? "";
        if (DibujoMotor.Normalizar(request.Texto) != DibujoMotor.Normalizar(palabra))
        {
            return new { sala, acierto = false, partida = IniciarPartidaHandler.VistaPublica("dibujo", nodo, request.UsuarioId) };
        }

        nodo["fase"] = "resultado";
        nodo["acertador_id"] = request.UsuarioId;
        nodo["revela_hasta"] = DateTimeOffset.UtcNow.AddSeconds(DibujoMotor.SegundosResultado).ToString("O");
        var puntos = nodo["puntos"] as JsonObject ?? new JsonObject();
        Sumar(puntos, request.UsuarioId, 1);
        Sumar(puntos, dibujante, 1);
        nodo["puntos"] = puntos;
        await _estado.GuardarAsync("dibujo", request.SalaId, nodo.ToJsonString(), true, cancellationToken);
        var vista = new { sala, acierto = true, partida = IniciarPartidaHandler.VistaPublica("dibujo", nodo, request.UsuarioId) };
        await _tiempo.PublicarAsync($"dibujo:{request.SalaId}", "dibujo.estado", vista, cancellationToken);
        return vista;
    }

    private static void Sumar(JsonObject puntos, long id, int delta)
    {
        var clave = id.ToString();
        puntos[clave] = (puntos[clave]?.GetValue<int>() ?? 0) + delta;
    }
}

public sealed record TrazoDibujoCommand(long UsuarioId, long SalaId, JsonElementCompat Trazo, bool Borrar) : IRequest<JsonObject?>;
public sealed record JsonElementCompat(string Json);
public sealed class TrazoDibujoHandler : IRequestHandler<TrazoDibujoCommand, JsonObject?>
{
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public TrazoDibujoHandler(IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task<JsonObject?> Handle(TrazoDibujoCommand request, CancellationToken cancellationToken)
    {
        var nodo = await ResponderRelampagoHandler.LeerAsync(_estado, "dibujo", request.SalaId, cancellationToken);
        if (nodo["fase"]?.GetValue<string>() != "dibujo")
        {
            throw new ValidationException("sala", "Ahora no se puede dibujar.");
        }

        if ((nodo["dibujante_id"]?.GetValue<long>() ?? 0) != request.UsuarioId)
        {
            throw new AppException("Solo dibuja quien tiene el turno.", Common.Errors.ErrorCodes.Forbidden);
        }

        if (request.Borrar)
        {
            await _estado.ReiniciarTrazosAsync("dibujo", request.SalaId, cancellationToken);
            await _tiempo.PublicarAsync($"dibujo:{request.SalaId}", "dibujo.trazo", new { borrar = true, trazo = (object?)null }, cancellationToken);
            return null;
        }

        var entrada = JsonNode.Parse(request.Trazo.Json) as JsonObject ?? new JsonObject();
        var puntos = new JsonArray();
        if (entrada["puntos"] is JsonArray crudos)
        {
            foreach (var item in crudos)
            {
                if (item is not JsonObject punto) continue;
                var x = Numero(punto["x"]);
                var y = Numero(punto["y"]);
                if (x is null or < 0 or > 1 || y is null or < 0 or > 1) continue;
                puntos.Add(new JsonObject { ["x"] = Math.Round(x.Value, 4), ["y"] = Math.Round(y.Value, 4) });
            }
        }

        if (puntos.Count < 2)
        {
            throw new ValidationException("puntos", "El trazo necesita al menos dos puntos.");
        }

        var vivos = await _estado.TrazosDesdeAsync("dibujo", request.SalaId, 0, cancellationToken);
        if (vivos.Ultimo - vivos.Desde + 1 >= 120)
        {
            throw new ValidationException("trazo", "El lienzo está lleno. Borra para seguir.");
        }

        var cuerpo = new JsonObject
        {
            ["color"] = Texto(entrada["color"]) ?? "#1A1A1A",
            ["grosor"] = Math.Clamp((int)(Numero(entrada["grosor"]) ?? 4), 1, 16),
            ["puntos"] = puntos
        };
        var cid = Texto(entrada["cid"]);
        if (!string.IsNullOrWhiteSpace(cid))
        {
            cuerpo["cid"] = cid[..Math.Min(cid.Length, 40)];
        }
        var id = await _estado.AgregarTrazoAsync("dibujo", request.SalaId, cuerpo.ToJsonString(), cancellationToken);
        cuerpo["id"] = id;
        await _tiempo.PublicarAsync($"dibujo:{request.SalaId}", "dibujo.trazo", new { borrar = false, trazo = cuerpo }, cancellationToken);
        return cuerpo;
    }

    private static double? Numero(JsonNode? nodo)
    {
        if (nodo is not JsonValue valor) return null;
        if (valor.TryGetValue<double>(out var doble)) return doble;
        if (valor.TryGetValue<int>(out var entero)) return entero;
        return null;
    }

    private static string? Texto(JsonNode? nodo) =>
        nodo is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : null;
}

public sealed record ChatPartidaCommand(string Juego, long UsuarioId, long SalaId, string? Texto, ArchivoEntrante? Audio, string? Cid) : IRequest<object>;
public sealed class ChatPartidaHandler : IRequestHandler<ChatPartidaCommand, object>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly IAlmacenArchivos _archivos;
    public ChatPartidaHandler(IJuegoRepositorio juegos, IEstadoPartida estado, IEmisorTiempoReal tiempo, IAlmacenArchivos archivos)
    {
        _juegos = juegos;
        _estado = estado;
        _tiempo = tiempo;
        _archivos = archivos;
    }

    public async Task<object> Handle(ChatPartidaCommand request, CancellationToken cancellationToken)
    {
        if (request.Juego == "rabbit")
        {
            throw new ValidationException("juego", "Rabbit Panic no tiene chat de partida.");
        }

        if (request.Juego == "crazycat" && request.Audio is not null)
        {
            return await AudioCrazycatAsync(request, cancellationToken);
        }

        if (request.Juego == "crazycat")
        {
            return await TextoCrazycatAsync(request, cancellationToken);
        }

        var nodo = await ResponderRelampagoHandler.LeerAsync(_estado, request.Juego, request.SalaId, cancellationToken);
        string? url = null;
        int? duracion = null;
        if (request.Audio is not null)
        {
            duracion = DuracionNota(request.Audio);
            var guardado = await _archivos.GuardarAsync($"{request.Juego}/{request.SalaId}", request.Audio, cancellationToken);
            url = guardado.Url;
        }

        var mensaje = new
        {
            id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            usuario_id = request.UsuarioId,
            nombre_usuario = (nodo["nombres"] as JsonObject)?[request.UsuarioId.ToString()]?.GetValue<string>() ?? "Jugador",
            tipo = url is null ? "say" : "say_audio",
            texto = request.Texto,
            url,
            duracion,
            cid = string.IsNullOrWhiteSpace(request.Cid) ? null : request.Cid
        };
        var evento = request.Juego == "dibujo" ? "dibujo.chat" : "relampago.chat";
        await _tiempo.PublicarAsync($"{request.Juego}:{request.SalaId}", evento, new { mensaje }, cancellationToken);
        return new { chat = mensaje, url, duracion };
    }

    private async Task<object> TextoCrazycatAsync(ChatPartidaCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("crazycat", request.UsuarioId, request.SalaId, cancellationToken);
        if (!sala.EstoyDentro || sala.Estado is not ("esperando" or "en_juego"))
        {
            throw new ValidationException("sala", "No estás en esta sala.");
        }

        var texto = (request.Texto ?? "").Replace('\n', ' ').Trim();
        if (texto.Length == 0)
        {
            throw new ValidationException("texto", "Escribe un mensaje.");
        }

        if (texto.Length > 80)
        {
            texto = texto[..80];
        }

        var participante = sala.Participantes.First(p => p.UsuarioId == request.UsuarioId);
        var mensaje = new
        {
            id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            usuario_id = request.UsuarioId,
            nombre_usuario = participante.NombreUsuario,
            texto
        };
        await _tiempo.PublicarAsync($"crazycat:{request.SalaId}", "crazycat.chat", new { mensaje }, cancellationToken);
        return new { chat = mensaje };
    }

    private async Task<object> AudioCrazycatAsync(ChatPartidaCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("crazycat", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado != "en_juego" || !sala.EstoyDentro)
        {
            throw new ValidationException("sala", "No estás en esta partida.");
        }

        var duracion = DuracionNota(request.Audio!);
        var guardado = await _archivos.GuardarAsync($"crazycat/{request.SalaId}", request.Audio!, cancellationToken);
        var payload = new JsonObject
        {
            ["url"] = guardado.Url,
            ["duracion"] = duracion
        };
        if (!string.IsNullOrWhiteSpace(request.Cid))
        {
            payload["cid"] = request.Cid;
        }

        var participante = sala.Participantes.First(p => p.UsuarioId == request.UsuarioId);
        var cuerpo = new JsonObject
        {
            ["usuario_id"] = request.UsuarioId,
            ["slot"] = participante.Slot ?? 0,
            ["tipo"] = "say_audio",
            ["payload"] = payload
        };
        var id = await _estado.AgregarAccionAsync("crazycat", request.SalaId, cuerpo.ToJsonString(), cancellationToken);
        cuerpo["id"] = id;
        await _tiempo.PublicarAsync($"crazycat:{request.SalaId}", "crazycat.accion", cuerpo, cancellationToken);
        return new { url = guardado.Url, duracion, id };
    }

    private static int DuracionNota(ArchivoEntrante audio)
    {
        if (!NotasDeVoz.EsAudio(audio.Nombre, audio.ContentType))
        {
            throw new ValidationException("archivo", "Solo se aceptan notas de voz.");
        }

        if (audio.Contenido.Length > 512 * 1024)
        {
            throw new ValidationException("archivo", "El audio no puede superar 512 KB.");
        }

        var segundos = NotasDeVoz.Segundos(audio.Contenido) ?? 1;
        if (segundos > 7)
        {
            throw new ValidationException("archivo", "La nota de voz no puede durar mas de 7 segundos.");
        }

        return Math.Max(1, segundos);
    }
}

public sealed record AccionCrazycatCommand(long UsuarioId, long SalaId, string Tipo, string Json) : IRequest;
public sealed class AccionCrazycatHandler : IRequestHandler<AccionCrazycatCommand>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public AccionCrazycatHandler(IJuegoRepositorio juegos, IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task Handle(AccionCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("crazycat", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado != "en_juego" || !sala.EstoyDentro)
        {
            throw new ValidationException("sala", "No estás en esta partida.");
        }

        var participante = sala.Participantes.First(p => p.UsuarioId == request.UsuarioId);
        var raiz = JsonNode.Parse(string.IsNullOrWhiteSpace(request.Json) ? "{}" : request.Json) as JsonObject ?? new JsonObject();
        var tipo = raiz["tipo"] is JsonValue valorTipo && valorTipo.TryGetValue<string>(out var nombre) && !string.IsNullOrWhiteSpace(nombre)
            ? nombre
            : request.Tipo;
        ValidadorAccionCrazycat.Revisar(tipo, raiz["payload"]);
        var cuerpo = new JsonObject
        {
            ["usuario_id"] = request.UsuarioId,
            ["slot"] = participante.Slot ?? 0,
            ["tipo"] = tipo,
            ["payload"] = raiz["payload"]?.DeepClone() ?? new JsonObject()
        };
        // El asiento lo pone el servidor. Reescribir aquí el estado de la
        // partida pisaba el snapshot del anfitrión y el gato del invitado
        // volvía a la posición anterior.
        var id = await _estado.AgregarAccionAsync("crazycat", request.SalaId, cuerpo.ToJsonString(), cancellationToken);
        cuerpo["id"] = id;
        await _tiempo.PublicarAsync($"crazycat:{request.SalaId}", "crazycat.accion", cuerpo, cancellationToken);
    }
}

public sealed record SincronizarCrazycatQuery(long UsuarioId, long SalaId, long DespuesId, bool SinSocket) : IRequest<SincronizacionCrazycatDto>;
public sealed class SincronizacionCrazycatDto
{
    public bool Terminada { get; set; }
    public bool EnJuego { get; set; }
    public JsonNode? Estado { get; set; }
    public JsonNode[] Data { get; set; } = [];
}

public sealed class SincronizarCrazycatHandler : IRequestHandler<SincronizarCrazycatQuery, SincronizacionCrazycatDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    public SincronizarCrazycatHandler(IJuegoRepositorio juegos, IEstadoPartida estado)
    {
        _juegos = juegos;
        _estado = estado;
    }

    public async Task<SincronizacionCrazycatDto> Handle(SincronizarCrazycatQuery request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("crazycat", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado == "terminada")
        {
            return new SincronizacionCrazycatDto { Terminada = true };
        }

        if (sala.Estado != "en_juego" || !sala.EstoyDentro)
        {
            return new SincronizacionCrazycatDto();
        }

        if (request.SinSocket)
        {
            await _estado.MarcarSinSocketAsync("crazycat", request.SalaId, cancellationToken);
        }

        var crudo = await _estado.LeerAsync("crazycat", request.SalaId, cancellationToken);
        return new SincronizacionCrazycatDto
        {
            EnJuego = true,
            Estado = string.IsNullOrWhiteSpace(crudo) ? null : JsonNode.Parse(crudo),
            Data = await AccionesCrazycatHandler.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken)
        };
    }
}

public sealed record PublicarEstadoCrazycatCommand(long UsuarioId, long SalaId, long DespuesId, string Json) : IRequest<EstadoCrazycatDto>;
public sealed class EstadoCrazycatDto
{
    public JsonNode[] Data { get; set; } = [];
    public bool SinSocket { get; set; }
}

public sealed class PublicarEstadoCrazycatHandler : IRequestHandler<PublicarEstadoCrazycatCommand, EstadoCrazycatDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    public PublicarEstadoCrazycatHandler(IJuegoRepositorio juegos, IEstadoPartida estado)
    {
        _juegos = juegos;
        _estado = estado;
    }

    public async Task<EstadoCrazycatDto> Handle(PublicarEstadoCrazycatCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("crazycat", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado != "en_juego") throw new ValidationException("sala", "La partida no está en juego.");
        if (!sala.SoyAnfitrion) throw new ValidationException("sala", "Solo el anfitrión publica el estado.");
        var raiz = JsonNode.Parse(string.IsNullOrWhiteSpace(request.Json) ? "{}" : request.Json) as JsonObject;
        var estadoNodo = raiz?["estado"];
        if (estadoNodo is JsonObject publicado
            && publicado["seed"] is JsonValue semillaValor
            && semillaValor.TryGetValue<int>(out var semillaPublicada)
            && sala.Semilla is int semillaSala
            && semillaPublicada != semillaSala)
        {
            return new EstadoCrazycatDto
            {
                Data = await AccionesCrazycatHandler.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken),
                SinSocket = await _estado.HaySinSocketAsync("crazycat", request.SalaId, cancellationToken)
            };
        }

        var faseNueva = FaseCrazycat(estadoNodo);
        var previa = await _estado.LeerAsync("crazycat", request.SalaId, cancellationToken);
        var fasePrevia = string.IsNullOrWhiteSpace(previa) ? null : FaseCrazycat(JsonNode.Parse(previa));
        if (faseNueva == "gameOver" && fasePrevia != "gameOver")
        {
            await _juegos.SumarPartidasTerminadasAsync("crazycat", request.SalaId, cancellationToken);
            await _juegos.GuardarResultadosCrazycatAsync(request.SalaId, ResultadosCrazycat.Leer(estadoNodo), cancellationToken);
        }

        var estado = estadoNodo?.ToJsonString() ?? "{}";
        await _estado.GuardarAsync("crazycat", request.SalaId, estado, true, cancellationToken);
        return new EstadoCrazycatDto
        {
            Data = await AccionesCrazycatHandler.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken),
            SinSocket = await _estado.HaySinSocketAsync("crazycat", request.SalaId, cancellationToken)
        };
    }

    private static string? FaseCrazycat(JsonNode? nodo) =>
        nodo is JsonObject objeto && objeto["phase"] is JsonValue valor && valor.TryGetValue<string>(out var fase)
            ? fase
            : null;
}

public sealed record AccionesCrazycatQuery(long UsuarioId, long SalaId, long DespuesId) : IRequest<ListaDto<object>>;
public sealed class AccionesCrazycatHandler : IRequestHandler<AccionesCrazycatQuery, ListaDto<object>>
{
    private readonly IEstadoPartida _estado;
    public AccionesCrazycatHandler(IEstadoPartida estado) => _estado = estado;
    public async Task<ListaDto<object>> Handle(AccionesCrazycatQuery request, CancellationToken cancellationToken)
    {
        var filas = await _estado.AccionesDesdeAsync("crazycat", request.SalaId, request.DespuesId, cancellationToken);
        return new ListaDto<object> { Data = filas.Select(f => (object)(JsonNode.Parse(f) ?? new JsonObject())).ToArray() };
    }

    internal static async Task<JsonNode[]> PlanasAsync(IEstadoPartida estado, long salaId, long despuesId, CancellationToken cancellationToken)
    {
        var filas = await estado.AccionesDesdeAsync("crazycat", salaId, despuesId, cancellationToken);
        return filas.Select(Aplanar).ToArray();
    }

    private static JsonObject Aplanar(string crudo)
    {
        var nodo = JsonNode.Parse(crudo) as JsonObject ?? new JsonObject();
        var cuerpo = nodo["cuerpo"] as JsonObject;
        var datos = cuerpo?["datos"] as JsonObject;
        var plano = new JsonObject();
        var origen = datos ?? cuerpo;
        if (origen is not null)
        {
            foreach (var par in origen)
            {
                if (par.Key is "datos" or "usuario_id") continue;
                plano[par.Key] = par.Value?.DeepClone();
            }
        }

        if (nodo["id"] is not null) plano["id"] = nodo["id"]!.DeepClone();
        if (cuerpo?["usuario_id"] is not null) plano["usuario_id"] = cuerpo["usuario_id"]!.DeepClone();
        return plano;
    }
}

public sealed record TerminarPartidaCommand(string Juego, long UsuarioId, long SalaId) : IRequest<SalaJuegoDto>;
public sealed class TerminarPartidaHandler : IRequestHandler<TerminarPartidaCommand, SalaJuegoDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IVerdadRepositorio _verdad;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public TerminarPartidaHandler(IJuegoRepositorio juegos, IVerdadRepositorio verdad, IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _verdad = verdad;
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task<SalaJuegoDto> Handle(TerminarPartidaCommand request, CancellationToken cancellationToken)
    {
        var actual = await _juegos.ObtenerAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        if (!actual.EstoyDentro) return actual;
        if (!actual.SoyAnfitrion && !await PartidaEnFinAsync(request.Juego, request.SalaId, cancellationToken))
        {
            var salida = await _juegos.SalirAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
            await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, request.Juego, salida, cancellationToken);
            return salida;
        }

        var sala = await _juegos.TerminarAsync(request.Juego, request.UsuarioId, request.SalaId, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, request.Juego, sala, cancellationToken);
        return sala;
    }

    private async Task<bool> PartidaEnFinAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        if (juego == "verdad")
        {
            var estado = await _verdad.EstadoAsync(0, salaId, cancellationToken);
            return estado.Fase == "fin";
        }

        if (juego == "crazycat")
        {
            var guardado = await _estado.LeerAsync(juego, salaId, cancellationToken);
            return guardado is not null
                && JsonNode.Parse(guardado) is JsonObject crazy
                && crazy["phase"]?.GetValue<string>() == "gameOver";
        }

        if (juego == "rabbit")
        {
            var guardado = await _estado.LeerAsync(juego, salaId, cancellationToken);
            var fase = guardado is not null && JsonNode.Parse(guardado) is JsonObject rabbit
                ? rabbit["fase"]?.GetValue<string>()
                : null;
            return fase is "victoria" or "derrota";
        }

        if (juego is not ("relampago" or "dibujo")) return false;
        var json = await _estado.LeerAsync(juego, salaId, cancellationToken);
        return json is not null && JsonNode.Parse(json) is JsonObject nodo && nodo["fase"]?.GetValue<string>() == "fin";
    }
}

public sealed record AvanzarJuegosCommand : IRequest<int>;
public sealed class AvanzarJuegosHandler : IRequestHandler<AvanzarJuegosCommand, int>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IVerdadRepositorio _verdad;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public AvanzarJuegosHandler(IJuegoRepositorio juegos, IVerdadRepositorio verdad, IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _verdad = verdad;
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task<int> Handle(AvanzarJuegosCommand request, CancellationToken cancellationToken)
    {
        var avanzadas = 0;
        var ahora = DateTimeOffset.UtcNow;
        foreach (var juego in new[] { "relampago", "dibujo" })
        {
            foreach (var id in await _juegos.IdsEnJuegoAsync(juego, cancellationToken))
            {
                var json = await _estado.LeerAsync(juego, id, cancellationToken);
                if (json is null) continue;
                var nodo = JsonNode.Parse(json) as JsonObject;
                if (nodo is null) continue;
                if (!await _estado.TieneLatidoAsync(juego, id, cancellationToken))
                {
                    await _juegos.CerrarAsync(juego, id, cancellationToken);
                    continue;
                }

                var vencida = juego == "relampago" ? RelampagoMotor.Vencida(nodo, ahora) : DibujoMotor.Vencida(nodo, ahora);
                if (!vencida) continue;
                var siguiente = juego == "relampago" ? RelampagoMotor.Avanzar(nodo, ahora) : DibujoMotor.Avanzar(nodo, ahora);
                if (juego == "dibujo" && siguiente["fase"]?.GetValue<string>() == "dibujo")
                {
                    await _estado.ReiniciarTrazosAsync(juego, id, cancellationToken);
                }

                var termino = siguiente["fase"]?.GetValue<string>() == "fin";
                if (termino)
                {
                    await _juegos.SumarPartidasTerminadasAsync(juego, id, cancellationToken);
                }

                await _estado.GuardarAsync(juego, id, siguiente.ToJsonString(), termino, cancellationToken);
                await _tiempo.PublicarAsync($"{juego}:{id}", $"{juego}.estado", new { partida = IniciarPartidaHandler.VistaPublica(juego, siguiente, null) }, cancellationToken);
                avanzadas++;
            }
        }

        foreach (var id in await _verdad.VencerAsync(cancellationToken))
        {
            var estado = await _verdad.EstadoAsync(0, id, cancellationToken);
            await _tiempo.PublicarAsync($"verdad:{id}", "verdad.estado", estado, cancellationToken);
            await UnirseSalaJuegoHandler.PublicarSalaAsync(_tiempo, "verdad", estado.Sala, cancellationToken);
            avanzadas++;
        }

        return avanzadas;
    }
}
