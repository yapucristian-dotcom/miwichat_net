using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Juegos;

public sealed record ConfigurarVerdadCommand(long UsuarioId, long SalaId, string[] Categorias, int Rondas) : IRequest<EstadoVerdadDto>;
public sealed class ConfigurarVerdadHandler : IRequestHandler<ConfigurarVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public ConfigurarVerdadHandler(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<EstadoVerdadDto> Handle(ConfigurarVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.ConfigurarAsync(request.UsuarioId, request.SalaId, request.Categorias, request.Rondas, cancellationToken);
        return await PublicarAsync(_verdad, _tiempo, request.UsuarioId, request.SalaId, cancellationToken);
    }

    internal static async Task<EstadoVerdadDto> PublicarAsync(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo, long usuarioId, long salaId, CancellationToken cancellationToken)
    {
        var estado = await verdad.EstadoAsync(usuarioId, salaId, cancellationToken);
        await UnirseSalaJuegoHandler.PublicarSalaAsync(tiempo, "verdad", estado.Sala, cancellationToken);
        await tiempo.PublicarAsync($"verdad:{salaId}", "verdad.estado", estado, cancellationToken);
        return estado;
    }
}

public sealed record ConsentirVerdadCommand(long UsuarioId, long SalaId) : IRequest<EstadoVerdadDto>;
public sealed class ConsentirVerdadHandler : IRequestHandler<ConsentirVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public ConsentirVerdadHandler(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<EstadoVerdadDto> Handle(ConsentirVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.ConsentirAsync(request.UsuarioId, request.SalaId, cancellationToken);
        return await ConfigurarVerdadHandler.PublicarAsync(_verdad, _tiempo, request.UsuarioId, request.SalaId, cancellationToken);
    }
}

public sealed record EstadoVerdadQuery(long UsuarioId, long SalaId) : IRequest<EstadoVerdadDto>;
public sealed class EstadoVerdadHandler : IRequestHandler<EstadoVerdadQuery, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    public EstadoVerdadHandler(IVerdadRepositorio verdad) => _verdad = verdad;
    public Task<EstadoVerdadDto> Handle(EstadoVerdadQuery request, CancellationToken cancellationToken) =>
        _verdad.EstadoAsync(request.UsuarioId, request.SalaId, cancellationToken);
}

public sealed record ElegirVerdadCommand(long UsuarioId, long SalaId, string Modalidad) : IRequest<EstadoVerdadDto>;
public sealed class ElegirVerdadHandler : IRequestHandler<ElegirVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public ElegirVerdadHandler(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<EstadoVerdadDto> Handle(ElegirVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.ElegirAsync(request.UsuarioId, request.SalaId, request.Modalidad, cancellationToken);
        return await ConfigurarVerdadHandler.PublicarAsync(_verdad, _tiempo, request.UsuarioId, request.SalaId, cancellationToken);
    }
}

public sealed record ResponderVerdadCommand(long UsuarioId, long SalaId, string? Texto, ArchivoEntrante? Archivo) : IRequest<EstadoVerdadDto>;
public sealed class ResponderVerdadHandler : IRequestHandler<ResponderVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public ResponderVerdadHandler(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<EstadoVerdadDto> Handle(ResponderVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.ResponderAsync(request.UsuarioId, request.SalaId, request.Texto, request.Archivo, cancellationToken);
        return await ConfigurarVerdadHandler.PublicarAsync(_verdad, _tiempo, request.UsuarioId, request.SalaId, cancellationToken);
    }
}

public sealed record RechazarVerdadCommand(long UsuarioId, long SalaId) : IRequest<EstadoVerdadDto>;
public sealed class RechazarVerdadHandler : IRequestHandler<RechazarVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    private readonly IEmisorTiempoReal _tiempo;
    public RechazarVerdadHandler(IVerdadRepositorio verdad, IEmisorTiempoReal tiempo)
    {
        _verdad = verdad;
        _tiempo = tiempo;
    }

    public async Task<EstadoVerdadDto> Handle(RechazarVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.RechazarAsync(request.UsuarioId, request.SalaId, cancellationToken);
        return await ConfigurarVerdadHandler.PublicarAsync(_verdad, _tiempo, request.UsuarioId, request.SalaId, cancellationToken);
    }
}

public sealed record ReportarVerdadCommand(long UsuarioId, long SalaId, long? TurnoId) : IRequest<EstadoVerdadDto>;
public sealed class ReportarVerdadHandler : IRequestHandler<ReportarVerdadCommand, EstadoVerdadDto>
{
    private readonly IVerdadRepositorio _verdad;
    public ReportarVerdadHandler(IVerdadRepositorio verdad) => _verdad = verdad;

    public async Task<EstadoVerdadDto> Handle(ReportarVerdadCommand request, CancellationToken cancellationToken)
    {
        await _verdad.ReportarAsync(request.UsuarioId, request.SalaId, request.TurnoId, cancellationToken);
        return await _verdad.EstadoAsync(request.UsuarioId, request.SalaId, cancellationToken);
    }
}
