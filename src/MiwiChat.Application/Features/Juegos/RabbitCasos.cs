using System.Text.Json.Nodes;
using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Juegos;

public sealed record AccionRabbitCommand(long UsuarioId, long SalaId, string Json) : IRequest;
public sealed class AccionRabbitHandler : IRequestHandler<AccionRabbitCommand>
{
    private static readonly HashSet<string> Direcciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "arriba", "abajo", "izquierda", "derecha"
    };

    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    private readonly IEmisorTiempoReal _tiempo;
    public AccionRabbitHandler(IJuegoRepositorio juegos, IEstadoPartida estado, IEmisorTiempoReal tiempo)
    {
        _juegos = juegos;
        _estado = estado;
        _tiempo = tiempo;
    }

    public async Task Handle(AccionRabbitCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("rabbit", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado != "en_juego" || !sala.EstoyDentro)
        {
            throw new ValidationException("sala", "No estás en esta partida.");
        }

        var participante = sala.Participantes.First(p => p.UsuarioId == request.UsuarioId);
        var raiz = JsonNode.Parse(string.IsNullOrWhiteSpace(request.Json) ? "{}" : request.Json) as JsonObject ?? new JsonObject();
        var tipo = Texto(raiz["tipo"]) ?? "dir";
        if (tipo != "dir")
        {
            throw new ValidationException("tipo", "Esa acción no existe.");
        }

        var direccion = Texto(raiz["direccion"]) ?? Texto((raiz["payload"] as JsonObject)?["direccion"]);
        if (direccion is null || !Direcciones.Contains(direccion))
        {
            throw new ValidationException("direccion", "Elige arriba, abajo, izquierda o derecha.");
        }

        var seq = Entero(raiz["seq"]) ?? Entero((raiz["payload"] as JsonObject)?["seq"]) ?? 0;
        var cuerpo = new JsonObject
        {
            ["usuario_id"] = request.UsuarioId,
            ["slot"] = participante.Slot ?? 0,
            ["tipo"] = "dir",
            ["direccion"] = direccion.ToLowerInvariant(),
            ["seq"] = seq
        };
        var id = await _estado.AgregarAccionAsync("rabbit", request.SalaId, cuerpo.ToJsonString(), cancellationToken);
        cuerpo["id"] = id;
        await _tiempo.PublicarAsync($"rabbit:{request.SalaId}", "rabbit.accion", cuerpo, cancellationToken);
    }

    private static string? Texto(JsonNode? nodo) =>
        nodo is JsonValue valor && valor.TryGetValue<string>(out var texto) ? texto : null;

    private static int? Entero(JsonNode? nodo) =>
        nodo is JsonValue valor && valor.TryGetValue<int>(out var numero) ? numero : null;
}

public sealed record SincronizarRabbitQuery(long UsuarioId, long SalaId, long DespuesId) : IRequest<SincronizacionRabbitDto>;
public sealed class SincronizacionRabbitDto
{
    public bool Terminada { get; set; }
    public bool EnJuego { get; set; }
    public JsonNode? Estado { get; set; }
    public JsonNode[] Data { get; set; } = [];
}

public sealed class SincronizarRabbitHandler : IRequestHandler<SincronizarRabbitQuery, SincronizacionRabbitDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    public SincronizarRabbitHandler(IJuegoRepositorio juegos, IEstadoPartida estado)
    {
        _juegos = juegos;
        _estado = estado;
    }

    public async Task<SincronizacionRabbitDto> Handle(SincronizarRabbitQuery request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("rabbit", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado == "terminada")
        {
            return new SincronizacionRabbitDto { Terminada = true };
        }

        if (sala.Estado != "en_juego" || !sala.EstoyDentro)
        {
            return new SincronizacionRabbitDto();
        }

        var crudo = await _estado.LeerAsync("rabbit", request.SalaId, cancellationToken);
        return new SincronizacionRabbitDto
        {
            EnJuego = true,
            Estado = string.IsNullOrWhiteSpace(crudo) ? null : JsonNode.Parse(crudo),
            Data = await AccionesRabbit.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken)
        };
    }
}

public sealed record PublicarEstadoRabbitCommand(long UsuarioId, long SalaId, long DespuesId, string Json) : IRequest<EstadoRabbitDto>;
public sealed class EstadoRabbitDto
{
    public JsonNode[] Data { get; set; } = [];
}

public sealed class PublicarEstadoRabbitHandler : IRequestHandler<PublicarEstadoRabbitCommand, EstadoRabbitDto>
{
    private readonly IJuegoRepositorio _juegos;
    private readonly IEstadoPartida _estado;
    public PublicarEstadoRabbitHandler(IJuegoRepositorio juegos, IEstadoPartida estado)
    {
        _juegos = juegos;
        _estado = estado;
    }

    public async Task<EstadoRabbitDto> Handle(PublicarEstadoRabbitCommand request, CancellationToken cancellationToken)
    {
        var sala = await _juegos.ObtenerAsync("rabbit", request.UsuarioId, request.SalaId, cancellationToken);
        if (sala.Estado != "en_juego") throw new ValidationException("sala", "La partida no está en juego.");
        if (!sala.SoyAnfitrion) throw new ValidationException("sala", "Solo el anfitrión publica el estado.");
        var raiz = JsonNode.Parse(string.IsNullOrWhiteSpace(request.Json) ? "{}" : request.Json) as JsonObject;
        var estadoNodo = raiz?["estado"] as JsonObject ?? raiz;
        if (estadoNodo is null || estadoNodo["mascara"] is null)
        {
            throw new ValidationException("estado", "El anfitrión tiene que enviar el tablero.");
        }

        if (estadoNodo["semilla"] is JsonValue semillaValor
            && semillaValor.TryGetValue<int>(out var semillaPublicada)
            && sala.Semilla is int semillaSala
            && semillaPublicada != semillaSala)
        {
            return new EstadoRabbitDto
            {
                Data = await AccionesRabbit.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken)
            };
        }

        await _estado.GuardarAsync("rabbit", request.SalaId, estadoNodo.ToJsonString(), true, cancellationToken);
        return new EstadoRabbitDto
        {
            Data = await AccionesRabbit.PlanasAsync(_estado, request.SalaId, request.DespuesId, cancellationToken)
        };
    }
}

internal static class AccionesRabbit
{
    public static async Task<JsonNode[]> PlanasAsync(IEstadoPartida estado, long salaId, long despuesId, CancellationToken cancellationToken)
    {
        var filas = await estado.AccionesDesdeAsync("rabbit", salaId, despuesId, cancellationToken);
        return filas.Select(Aplanar).ToArray();
    }

    private static JsonObject Aplanar(string crudo)
    {
        var nodo = JsonNode.Parse(crudo) as JsonObject ?? new JsonObject();
        var cuerpo = nodo["cuerpo"] as JsonObject ?? nodo;
        var plano = cuerpo.DeepClone() as JsonObject ?? new JsonObject();
        if (nodo["id"] is not null)
        {
            plano["id"] = nodo["id"]!.DeepClone();
        }

        return plano;
    }
}
