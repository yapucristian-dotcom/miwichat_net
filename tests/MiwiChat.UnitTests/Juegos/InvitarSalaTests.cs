using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Features.Juegos;
using NSubstitute;

namespace MiwiChat.UnitTests.Juegos;

public sealed class InvitarSalaTests
{
    [Fact]
    public async Task RechazaUnJuegoDesconocidoSinTocarLaSala()
    {
        var juegos = Substitute.For<IJuegoRepositorio>();
        var handler = Handler(juegos, Substitute.For<ISocialRepositorio>(), Substitute.For<INotificacionRepositorio>(), Substitute.For<IEmisorTiempoReal>());

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(new InvitarSalaCommand("ajedrez", 1, 4, 2), CancellationToken.None));

        await juegos.DidNotReceiveWithAnyArgs().ObtenerAsync(default!, default, default, default);
    }

    [Fact]
    public async Task CreaLaNotificacionSiElAmigoPuedeEntrar()
    {
        var juegos = Substitute.For<IJuegoRepositorio>();
        juegos.ObtenerAsync("crazycat", 1, 44, Arg.Any<CancellationToken>())
            .Returns(new SalaJuegoDto { Id = 44, Nombre = "Gatos", Estado = "esperando", EstoyDentro = true });
        var social = Substitute.For<ISocialRepositorio>();
        social.SonAmigosAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
        social.HayBloqueoAsync(1, 2, Arg.Any<CancellationToken>()).Returns(false);
        var cuentas = Substitute.For<ICuentaRepositorio>();
        cuentas.CargarAsync(1, null, Arg.Any<CancellationToken>())
            .Returns(new UsuarioDto { Id = 1, NombreUsuario = "ana" });
        var avisos = Substitute.For<INotificacionRepositorio>();
        avisos.CrearAsync(2, "invitacion_sala", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(new NotificacionDto { Id = 9, Tipo = "invitacion_sala" });
        var tiempo = Substitute.For<IEmisorTiempoReal>();
        var handler = new InvitarSalaHandler(juegos, social, avisos, tiempo, cuentas);

        var aviso = await handler.Handle(new InvitarSalaCommand("crazycat", 1, 44, 2), CancellationToken.None);

        Assert.Equal(9, aviso.Id);
        await tiempo.Received(1).PublicarAsync("usuario:2", "notificacion.creada", Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    private static InvitarSalaHandler Handler(
        IJuegoRepositorio juegos,
        ISocialRepositorio social,
        INotificacionRepositorio avisos,
        IEmisorTiempoReal tiempo) =>
        new(juegos, social, avisos, tiempo, Substitute.For<ICuentaRepositorio>());
}
