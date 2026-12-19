using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Juegos;

public sealed record InvitarSalaCommand(string Juego, long UsuarioId, long SalaId, long DestinoId) : IRequest<NotificacionDto>;

public sealed class InvitarSalaHandler : IRequestHandler<InvitarSalaCommand, NotificacionDto>
{
    private static readonly HashSet<string> Juegos = new(StringComparer.OrdinalIgnoreCase)
    {
        "crazycat", "relampago", "dibujo", "verdad", "rabbit"
    };

    private readonly IJuegoRepositorio _juegos;
    private readonly ISocialRepositorio _social;
    private readonly INotificacionRepositorio _notificaciones;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly ICuentaRepositorio _cuentas;

    public InvitarSalaHandler(
        IJuegoRepositorio juegos,
        ISocialRepositorio social,
        INotificacionRepositorio notificaciones,
        IEmisorTiempoReal tiempo,
        ICuentaRepositorio cuentas)
    {
        _juegos = juegos;
        _social = social;
        _notificaciones = notificaciones;
        _tiempo = tiempo;
        _cuentas = cuentas;
    }

    public async Task<NotificacionDto> Handle(InvitarSalaCommand request, CancellationToken cancellationToken)
    {
        var juego = request.Juego.Trim().ToLowerInvariant();
        if (!Juegos.Contains(juego))
        {
            throw new ValidationException("juego", "Juego desconocido.");
        }

        if (request.DestinoId == request.UsuarioId)
        {
            throw new ValidationException("usuario_id", "No puedes invitarte a ti mismo.");
        }

        var sala = await _juegos.ObtenerAsync(juego, request.UsuarioId, request.SalaId, cancellationToken);
        if (!sala.EstoyDentro)
        {
            throw new AppException("Tienes que estar en la sala para invitar.", ErrorCodes.Forbidden);
        }

        if (string.Equals(sala.Estado, "terminada", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException("La sala ya terminó.", ErrorCodes.Conflict);
        }

        if (await _social.HayBloqueoAsync(request.UsuarioId, request.DestinoId, cancellationToken))
        {
            throw new AppException("No puedes invitar a esta persona.", ErrorCodes.Forbidden);
        }

        if (!await _social.SonAmigosAsync(request.UsuarioId, request.DestinoId, cancellationToken))
        {
            throw new ValidationException("usuario_id", "Solo puedes invitar a un amigo.");
        }

        var yo = await _cuentas.CargarAsync(request.UsuarioId, null, cancellationToken);
        var aviso = await _notificaciones.CrearAsync(
            request.DestinoId,
            "invitacion_sala",
            "Invitación a una sala",
            $"{yo.NombreUsuario} te invitó a {sala.Nombre}",
            new { juego, sala_id = request.SalaId, usuario_id = request.UsuarioId },
            cancellationToken);
        await _tiempo.PublicarAsync($"usuario:{request.DestinoId}", "notificacion.creada", new { notificacion = aviso }, cancellationToken);
        return aviso;
    }
}
