using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Features.Juegos;
using NSubstitute;

namespace MiwiChat.UnitTests.Juegos;

public sealed class RabbitSalaTests
{
    [Fact]
    public async Task InvitarARabbitLlegaALaSala()
    {
        var juegos = Substitute.For<IJuegoRepositorio>();
        juegos.ObtenerAsync("rabbit", 1, 8, Arg.Any<CancellationToken>())
            .Returns(new SalaJuegoDto { Id = 8, Nombre = "Picnic", Estado = "esperando", EstoyDentro = true });
        var social = Substitute.For<ISocialRepositorio>();
        social.SonAmigosAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
        social.HayBloqueoAsync(1, 2, Arg.Any<CancellationToken>()).Returns(false);
        var cuentas = Substitute.For<ICuentaRepositorio>();
        cuentas.CargarAsync(1, null, Arg.Any<CancellationToken>())
            .Returns(new UsuarioDto { Id = 1, NombreUsuario = "ana" });
        var avisos = Substitute.For<INotificacionRepositorio>();
        avisos.CrearAsync(2, "invitacion_sala", Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(new NotificacionDto { Id = 3, Tipo = "invitacion_sala" });
        var handler = new InvitarSalaHandler(juegos, social, avisos, Substitute.For<IEmisorTiempoReal>(), cuentas);

        var aviso = await handler.Handle(new InvitarSalaCommand("rabbit", 1, 8, 2), CancellationToken.None);

        Assert.Equal(3, aviso.Id);
        await juegos.Received(1).ObtenerAsync("rabbit", 1, 8, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LaAccionGuardaElAsientoDelJugador()
    {
        var juegos = Substitute.For<IJuegoRepositorio>();
        juegos.ObtenerAsync("rabbit", 2, 8, Arg.Any<CancellationToken>())
            .Returns(new SalaJuegoDto
            {
                Id = 8,
                Estado = "en_juego",
                EstoyDentro = true,
                Participantes =
                [
                    new ParticipanteJuegoDto { UsuarioId = 1, Slot = 0 },
                    new ParticipanteJuegoDto { UsuarioId = 2, Slot = 1 }
                ]
            });
        var estado = Substitute.For<IEstadoPartida>();
        estado.AgregarAccionAsync("rabbit", 8, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(4);
        var tiempo = Substitute.For<IEmisorTiempoReal>();
        var handler = new AccionRabbitHandler(juegos, estado, tiempo);

        await handler.Handle(new AccionRabbitCommand(2, 8, """{"tipo":"dir","direccion":"arriba","seq":3}"""), CancellationToken.None);

        await estado.Received(1).AgregarAccionAsync(
            "rabbit",
            8,
            Arg.Is<string>(json => json.Contains("\"slot\":1") && json.Contains("arriba")),
            Arg.Any<CancellationToken>());
        await tiempo.Received(1).PublicarAsync("rabbit:8", "rabbit.accion", Arg.Any<object>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RechazaUnaDireccionInventada()
    {
        var juegos = Substitute.For<IJuegoRepositorio>();
        juegos.ObtenerAsync("rabbit", 2, 8, Arg.Any<CancellationToken>())
            .Returns(new SalaJuegoDto
            {
                Id = 8,
                Estado = "en_juego",
                EstoyDentro = true,
                Participantes = [new ParticipanteJuegoDto { UsuarioId = 2, Slot = 1 }]
            });
        var handler = new AccionRabbitHandler(juegos, Substitute.For<IEstadoPartida>(), Substitute.For<IEmisorTiempoReal>());

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(new AccionRabbitCommand(2, 8, """{"direccion":"saltar"}"""), CancellationToken.None));
    }
}
