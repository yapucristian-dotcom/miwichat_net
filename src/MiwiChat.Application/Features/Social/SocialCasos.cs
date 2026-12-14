using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Features.Chat;

namespace MiwiChat.Application.Features.Social;

public sealed record DescubrirQuery(long UsuarioId, DescubrirFiltro Filtro) : IRequest<ListaDto<UsuarioDto>>;
public sealed class DescubrirHandler : IRequestHandler<DescubrirQuery, ListaDto<UsuarioDto>>
{
    private readonly ISocialRepositorio _social;
    private readonly IPresencia _presencia;
    public DescubrirHandler(ISocialRepositorio social, IPresencia presencia)
    {
        _social = social;
        _presencia = presencia;
    }

    public async Task<ListaDto<UsuarioDto>> Handle(DescubrirQuery request, CancellationToken cancellationToken)
    {
        if (request.Filtro.Online)
        {
            request.Filtro.IdsEnLinea = await _presencia.IdsEnLineaAsync(cancellationToken);
        }

        var lista = await _social.DescubrirAsync(request.UsuarioId, request.Filtro, cancellationToken);
        var online = await _presencia.EnLineaAsync(lista.Data.Select(u => u.Id), cancellationToken);
        foreach (var usuario in lista.Data) usuario.Online = online.Contains(usuario.Id);
        return lista;
    }
}

public sealed record PerfilPublicoQuery(long UsuarioId, long OtroId) : IRequest<UsuarioDto>;
public sealed class PerfilPublicoHandler : IRequestHandler<PerfilPublicoQuery, UsuarioDto>
{
    private readonly ISocialRepositorio _social;
    private readonly IPresencia _presencia;
    public PerfilPublicoHandler(ISocialRepositorio social, IPresencia presencia)
    {
        _social = social;
        _presencia = presencia;
    }

    public async Task<UsuarioDto> Handle(PerfilPublicoQuery request, CancellationToken cancellationToken)
    {
        var usuario = await _social.PerfilPublicoAsync(request.UsuarioId, request.OtroId, cancellationToken);
        usuario.Online = await _presencia.EnLineaAsync(usuario.Id, cancellationToken);
        return usuario;
    }
}

public sealed record HeartbeatCommand(long UsuarioId) : IRequest;
public sealed class HeartbeatHandler : IRequestHandler<HeartbeatCommand>
{
    private readonly IPresencia _presencia;
    public HeartbeatHandler(IPresencia presencia) => _presencia = presencia;
    public async Task Handle(HeartbeatCommand request, CancellationToken cancellationToken)
    {
        await _presencia.MarcarAsync(request.UsuarioId, cancellationToken);
    }
}

public sealed record MatchingQuery(long UsuarioId) : IRequest<ListaDto<UsuarioDto>>;
public sealed class MatchingHandler : IRequestHandler<MatchingQuery, ListaDto<UsuarioDto>>
{
    private readonly ISocialRepositorio _social;
    private readonly IPresencia _presencia;
    public MatchingHandler(ISocialRepositorio social, IPresencia presencia)
    {
        _social = social;
        _presencia = presencia;
    }

    public async Task<ListaDto<UsuarioDto>> Handle(MatchingQuery request, CancellationToken cancellationToken)
    {
        var lista = await _social.MatchingAsync(request.UsuarioId, cancellationToken);
        var online = await _presencia.EnLineaAsync(lista.Data.Select(u => u.Id), cancellationToken);
        foreach (var usuario in lista.Data) usuario.Online = online.Contains(usuario.Id);
        return lista;
    }
}

public sealed record ChatAleatorioCommand(long UsuarioId) : IRequest<ChatAleatorioDto>;
public sealed record ChatAleatorioDto(UsuarioDto Usuario, ConversacionDto Conversacion);
public sealed class ChatAleatorioHandler : IRequestHandler<ChatAleatorioCommand, ChatAleatorioDto>
{
    private readonly ISocialRepositorio _social;
    private readonly IChatRepositorio _chat;
    private readonly ICuentaRepositorio _cuentas;
    public ChatAleatorioHandler(ISocialRepositorio social, IChatRepositorio chat, ICuentaRepositorio cuentas)
    {
        _social = social;
        _chat = chat;
        _cuentas = cuentas;
    }

    public async Task<ChatAleatorioDto> Handle(ChatAleatorioCommand request, CancellationToken cancellationToken)
    {
        var otro = await _social.ElegirAleatorioAsync(request.UsuarioId, cancellationToken)
            ?? throw new NotFoundException("No hay nadie disponible ahora.");
        var conversacion = await _chat.AbrirPrivadaAsync(request.UsuarioId, otro, cancellationToken);
        var usuario = await _cuentas.CargarAsync(otro, request.UsuarioId, cancellationToken);
        return new ChatAleatorioDto(usuario, conversacion);
    }
}

public sealed record ListarAmistadesQuery(long UsuarioId, string Vista) : IRequest<ListaDto<AmistadDto>>;
public sealed class ListarAmistadesHandler : IRequestHandler<ListarAmistadesQuery, ListaDto<AmistadDto>>
{
    private readonly ISocialRepositorio _social;
    public ListarAmistadesHandler(ISocialRepositorio social) => _social = social;
    public Task<ListaDto<AmistadDto>> Handle(ListarAmistadesQuery request, CancellationToken cancellationToken) =>
        _social.AmistadesAsync(request.UsuarioId, request.Vista, cancellationToken);
}

public sealed record SolicitarAmistadCommand(long UsuarioId, long OtroId) : IRequest<AmistadDto>;
public sealed class SolicitarAmistadHandler : IRequestHandler<SolicitarAmistadCommand, AmistadDto>
{
    private readonly ISocialRepositorio _social;
    private readonly INotificacionRepositorio _notificaciones;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly ICuentaRepositorio _cuentas;
    public SolicitarAmistadHandler(ISocialRepositorio social, INotificacionRepositorio notificaciones, IEmisorTiempoReal tiempo, ICuentaRepositorio cuentas)
    {
        _social = social;
        _notificaciones = notificaciones;
        _tiempo = tiempo;
        _cuentas = cuentas;
    }

    public async Task<AmistadDto> Handle(SolicitarAmistadCommand request, CancellationToken cancellationToken)
    {
        var amistad = await _social.SolicitarAmistadAsync(request.UsuarioId, request.OtroId, cancellationToken);
        var yo = await _cuentas.CargarAsync(request.UsuarioId, null, cancellationToken);
        var aviso = await _notificaciones.CrearAsync(request.OtroId, "solicitud_amistad", "Nueva solicitud de amistad", yo.NombreUsuario, new { amistad_id = amistad.Id, usuario_id = request.UsuarioId }, cancellationToken);
        await _tiempo.PublicarAsync($"usuario:{request.OtroId}", "notificacion.creada", new { notificacion = aviso }, cancellationToken);
        return amistad;
    }
}

public sealed record ResponderAmistadCommand(long UsuarioId, long AmistadId, bool Aceptar) : IRequest<AmistadDto>;
public sealed class ResponderAmistadHandler : IRequestHandler<ResponderAmistadCommand, AmistadDto>
{
    private readonly ISocialRepositorio _social;
    public ResponderAmistadHandler(ISocialRepositorio social) => _social = social;
    public Task<AmistadDto> Handle(ResponderAmistadCommand request, CancellationToken cancellationToken) =>
        _social.ResponderAmistadAsync(request.UsuarioId, request.AmistadId, request.Aceptar, cancellationToken);
}

public sealed record CancelarAmistadCommand(long UsuarioId, long OtroId) : IRequest;
public sealed class CancelarAmistadHandler : IRequestHandler<CancelarAmistadCommand>
{
    private readonly ISocialRepositorio _social;
    public CancelarAmistadHandler(ISocialRepositorio social) => _social = social;
    public async Task Handle(CancelarAmistadCommand request, CancellationToken cancellationToken)
    {
        await _social.CancelarAmistadAsync(request.UsuarioId, request.OtroId, cancellationToken);
    }
}

public sealed record ListarBloqueosQuery(long UsuarioId) : IRequest<ListaDto<BloqueoDto>>;
public sealed class ListarBloqueosHandler : IRequestHandler<ListarBloqueosQuery, ListaDto<BloqueoDto>>
{
    private readonly ISocialRepositorio _social;
    public ListarBloqueosHandler(ISocialRepositorio social) => _social = social;
    public Task<ListaDto<BloqueoDto>> Handle(ListarBloqueosQuery request, CancellationToken cancellationToken) =>
        _social.BloqueosAsync(request.UsuarioId, cancellationToken);
}

public sealed record BloquearCommand(long UsuarioId, long OtroId) : IRequest<BloqueoDto>;
public sealed class BloquearHandler : IRequestHandler<BloquearCommand, BloqueoDto>
{
    private readonly ISocialRepositorio _social;
    public BloquearHandler(ISocialRepositorio social) => _social = social;
    public Task<BloqueoDto> Handle(BloquearCommand request, CancellationToken cancellationToken) =>
        _social.BloquearAsync(request.UsuarioId, request.OtroId, cancellationToken);
}

public sealed record DesbloquearCommand(long UsuarioId, long OtroId) : IRequest;
public sealed class DesbloquearHandler : IRequestHandler<DesbloquearCommand>
{
    private readonly ISocialRepositorio _social;
    public DesbloquearHandler(ISocialRepositorio social) => _social = social;
    public async Task Handle(DesbloquearCommand request, CancellationToken cancellationToken)
    {
        await _social.DesbloquearAsync(request.UsuarioId, request.OtroId, cancellationToken);
    }
}

public sealed record ReportarCommand(long UsuarioId, long OtroId, string Tipo, string? Descripcion, long? MensajeId, long? SalaId) : IRequest<ReporteDto>;
public sealed class ReportarHandler : IRequestHandler<ReportarCommand, ReporteDto>
{
    private readonly ISocialRepositorio _social;
    public ReportarHandler(ISocialRepositorio social) => _social = social;
    public Task<ReporteDto> Handle(ReportarCommand request, CancellationToken cancellationToken) =>
        _social.ReportarAsync(request.UsuarioId, request.OtroId, request.Tipo, request.Descripcion, request.MensajeId, request.SalaId, cancellationToken);
}
