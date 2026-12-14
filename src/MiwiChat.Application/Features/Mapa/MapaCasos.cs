using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Mapa {

public sealed record ActualizarUbicacionCommand(long UsuarioId, double Latitud, double Longitud, int? Precision) : IRequest;
public sealed class ActualizarUbicacionHandler : IRequestHandler<ActualizarUbicacionCommand>
{
    private readonly IMapaRepositorio _mapa;
    public ActualizarUbicacionHandler(IMapaRepositorio mapa) => _mapa = mapa;
    public async Task Handle(ActualizarUbicacionCommand request, CancellationToken cancellationToken)
    {
        await _mapa.ActualizarUbicacionAsync(request.UsuarioId, request.Latitud, request.Longitud, request.Precision, cancellationToken);
    }
}

public sealed record MapaPaisesQuery : IRequest<ListaDto<object>>;
public sealed class MapaPaisesHandler : IRequestHandler<MapaPaisesQuery, ListaDto<object>>
{
    private readonly IMapaRepositorio _mapa;
    public MapaPaisesHandler(IMapaRepositorio mapa) => _mapa = mapa;
    public Task<ListaDto<object>> Handle(MapaPaisesQuery request, CancellationToken cancellationToken) => _mapa.PaisesAsync(cancellationToken);
}

public sealed record MapaPaisQuery(long PaisId) : IRequest<object>;
public sealed class MapaPaisHandler : IRequestHandler<MapaPaisQuery, object>
{
    private readonly IMapaRepositorio _mapa;
    public MapaPaisHandler(IMapaRepositorio mapa) => _mapa = mapa;
    public Task<object> Handle(MapaPaisQuery request, CancellationToken cancellationToken) => _mapa.PaisAsync(request.PaisId, cancellationToken);
}

public sealed record CercaQuery(long UsuarioId, double? Latitud, double? Longitud, double RadioKm, int Pagina) : IRequest<ListaDto<UsuarioDto>>;
public sealed class CercaHandler : IRequestHandler<CercaQuery, ListaDto<UsuarioDto>>
{
    private readonly IMapaRepositorio _mapa;
    public CercaHandler(IMapaRepositorio mapa) => _mapa = mapa;
    public Task<ListaDto<UsuarioDto>> Handle(CercaQuery request, CancellationToken cancellationToken) =>
        _mapa.CercaAsync(request.UsuarioId, request.Latitud, request.Longitud, request.RadioKm, request.Pagina, cancellationToken);
}

}
namespace MiwiChat.Application.Features.Notificaciones {

public sealed record ListarNotificacionesQuery(long UsuarioId, long? AntesId, int Limite) : IRequest<PaginaNotificacionesDto>;
public sealed class ListarNotificacionesHandler : IRequestHandler<ListarNotificacionesQuery, PaginaNotificacionesDto>
{
    private readonly INotificacionRepositorio _notificaciones;
    public ListarNotificacionesHandler(INotificacionRepositorio notificaciones) => _notificaciones = notificaciones;
    public Task<PaginaNotificacionesDto> Handle(ListarNotificacionesQuery request, CancellationToken cancellationToken) =>
        _notificaciones.ListarAsync(request.UsuarioId, request.AntesId, request.Limite, cancellationToken);
}

public sealed record LeerNotificacionCommand(long UsuarioId, long NotificacionId) : IRequest;
public sealed class LeerNotificacionHandler : IRequestHandler<LeerNotificacionCommand>
{
    private readonly INotificacionRepositorio _notificaciones;
    public LeerNotificacionHandler(INotificacionRepositorio notificaciones) => _notificaciones = notificaciones;
    public async Task Handle(LeerNotificacionCommand request, CancellationToken cancellationToken)
    {
        await _notificaciones.MarcarLeidaAsync(request.UsuarioId, request.NotificacionId, cancellationToken);
    }
}

public sealed record LeerNotificacionesCommand(long UsuarioId) : IRequest;
public sealed class LeerNotificacionesHandler : IRequestHandler<LeerNotificacionesCommand>
{
    private readonly INotificacionRepositorio _notificaciones;
    public LeerNotificacionesHandler(INotificacionRepositorio notificaciones) => _notificaciones = notificaciones;
    public async Task Handle(LeerNotificacionesCommand request, CancellationToken cancellationToken)
    {
        await _notificaciones.MarcarTodasAsync(request.UsuarioId, cancellationToken);
    }
}

public sealed record RegistrarDispositivoCommand(long UsuarioId, string Token, string Plataforma, string? Modelo, string? Version) : IRequest;
public sealed class RegistrarDispositivoHandler : IRequestHandler<RegistrarDispositivoCommand>
{
    private readonly INotificacionRepositorio _notificaciones;
    public RegistrarDispositivoHandler(INotificacionRepositorio notificaciones) => _notificaciones = notificaciones;
    public async Task Handle(RegistrarDispositivoCommand request, CancellationToken cancellationToken)
    {
        await _notificaciones.RegistrarDispositivoAsync(request.UsuarioId, request.Token, request.Plataforma, request.Modelo, request.Version, cancellationToken);
    }
}

public sealed record DesactivarDispositivoCommand(long UsuarioId, string? Token) : IRequest;
public sealed class DesactivarDispositivoHandler : IRequestHandler<DesactivarDispositivoCommand>
{
    private readonly INotificacionRepositorio _notificaciones;
    public DesactivarDispositivoHandler(INotificacionRepositorio notificaciones) => _notificaciones = notificaciones;
    public async Task Handle(DesactivarDispositivoCommand request, CancellationToken cancellationToken)
    {
        await _notificaciones.DesactivarDispositivoAsync(request.UsuarioId, request.Token, cancellationToken);
    }
}

}
namespace MiwiChat.Application.Features.Salas {

public sealed record ListarSalasQuery(long UsuarioId) : IRequest<ListaDto<SalaChatDto>>;
public sealed class ListarSalasHandler : IRequestHandler<ListarSalasQuery, ListaDto<SalaChatDto>>
{
    private readonly ISalaRepositorio _salas;
    public ListarSalasHandler(ISalaRepositorio salas) => _salas = salas;
    public Task<ListaDto<SalaChatDto>> Handle(ListarSalasQuery request, CancellationToken cancellationToken) =>
        _salas.ListarAsync(request.UsuarioId, cancellationToken);
}

public sealed record CrearSalaCommand(long UsuarioId, string Nombre, string? Descripcion, int? Limite) : IRequest<SalaChatDto>;
public sealed class CrearSalaHandler : IRequestHandler<CrearSalaCommand, SalaChatDto>
{
    private readonly ISalaRepositorio _salas;
    public CrearSalaHandler(ISalaRepositorio salas) => _salas = salas;
    public Task<SalaChatDto> Handle(CrearSalaCommand request, CancellationToken cancellationToken) =>
        _salas.CrearAsync(request.UsuarioId, request.Nombre, request.Descripcion, request.Limite, cancellationToken);
}

public sealed record VerSalaQuery(long UsuarioId, long SalaId) : IRequest<SalaChatDto>;
public sealed class VerSalaHandler : IRequestHandler<VerSalaQuery, SalaChatDto>
{
    private readonly ISalaRepositorio _salas;
    public VerSalaHandler(ISalaRepositorio salas) => _salas = salas;
    public Task<SalaChatDto> Handle(VerSalaQuery request, CancellationToken cancellationToken) =>
        _salas.ObtenerAsync(request.UsuarioId, request.SalaId, cancellationToken);
}

public sealed record UnirseSalaCommand(long UsuarioId, long SalaId) : IRequest<SalaChatDto>;
public sealed class UnirseSalaHandler : IRequestHandler<UnirseSalaCommand, SalaChatDto>
{
    private readonly ISalaRepositorio _salas;
    public UnirseSalaHandler(ISalaRepositorio salas) => _salas = salas;
    public Task<SalaChatDto> Handle(UnirseSalaCommand request, CancellationToken cancellationToken) =>
        _salas.UnirseAsync(request.UsuarioId, request.SalaId, cancellationToken);
}

public sealed record SalirSalaCommand(long UsuarioId, long SalaId) : IRequest;
public sealed class SalirSalaHandler : IRequestHandler<SalirSalaCommand>
{
    private readonly ISalaRepositorio _salas;
    public SalirSalaHandler(ISalaRepositorio salas) => _salas = salas;
    public async Task Handle(SalirSalaCommand request, CancellationToken cancellationToken)
    {
        await _salas.SalirAsync(request.UsuarioId, request.SalaId, cancellationToken);
    }
}

}
namespace MiwiChat.Application.Features.Admin {

public sealed record SaludQuery(bool Admin) : IRequest<SaludDto>;
public sealed record SaludDto(string Aplicacion, string Entorno, bool Postgres, bool Postgis, bool Redis, int Paises, int ReportesPendientes, string? Error);

public sealed class SaludHandler : IRequestHandler<SaludQuery, SaludDto>
{
    private readonly ICatalogoRepositorio _catalogo;
    private readonly ISocialRepositorio _social;
    private readonly IPresencia _presencia;
    public SaludHandler(ICatalogoRepositorio catalogo, ISocialRepositorio social, IPresencia presencia)
    {
        _catalogo = catalogo;
        _social = social;
        _presencia = presencia;
    }

    public async Task<SaludDto> Handle(SaludQuery request, CancellationToken cancellationToken)
    {
        var postgres = false;
        var postgis = false;
        var paises = 0;
        string? error = null;
        try
        {
            var lista = await _catalogo.PaisesAsync(cancellationToken);
            postgres = true;
            postgis = true;
            paises = lista.Count;
        }
        catch (Exception excepcion)
        {
            error = excepcion.Message;
        }

        var redis = true;
        try
        {
            await _presencia.EnLineaAsync(0, cancellationToken);
        }
        catch
        {
            redis = false;
        }

        var reportes = 0;
        if (request.Admin && postgres)
        {
            var pendientes = await _social.ReportesAsync("pendiente", cancellationToken);
            reportes = pendientes.Data.Count;
        }

        return new SaludDto("MiwiChat", Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production", postgres, postgis, redis, paises, reportes, error);
    }
}

public sealed record ListarReportesQuery(string? Estado) : IRequest<ListaDto<ReporteDto>>;
public sealed class ListarReportesHandler : IRequestHandler<ListarReportesQuery, ListaDto<ReporteDto>>
{
    private readonly ISocialRepositorio _social;
    public ListarReportesHandler(ISocialRepositorio social) => _social = social;
    public Task<ListaDto<ReporteDto>> Handle(ListarReportesQuery request, CancellationToken cancellationToken) =>
        _social.ReportesAsync(request.Estado, cancellationToken);
}

public sealed record ResolverReporteCommand(long RevisorId, long ReporteId, string Estado, string? Notas) : IRequest<ReporteDto>;
public sealed class ResolverReporteHandler : IRequestHandler<ResolverReporteCommand, ReporteDto>
{
    private readonly ISocialRepositorio _social;
    public ResolverReporteHandler(ISocialRepositorio social) => _social = social;
    public Task<ReporteDto> Handle(ResolverReporteCommand request, CancellationToken cancellationToken) =>
        _social.ResolverReporteAsync(request.RevisorId, request.ReporteId, request.Estado, request.Notas, cancellationToken);
}

public sealed record InvalidarSanctumCommand : IRequest<int>;
public sealed class InvalidarSanctumHandler : IRequestHandler<InvalidarSanctumCommand, int>
{
    private readonly ICuentaRepositorio _cuentas;
    public InvalidarSanctumHandler(ICuentaRepositorio cuentas) => _cuentas = cuentas;
    public Task<int> Handle(InvalidarSanctumCommand request, CancellationToken cancellationToken) =>
        _cuentas.InvalidarSanctumAsync(cancellationToken);
}
}
