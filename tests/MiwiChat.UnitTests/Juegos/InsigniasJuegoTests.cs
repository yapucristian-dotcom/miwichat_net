using MiwiChat.Application.Juegos;

namespace MiwiChat.UnitTests.Juegos;

public sealed class InsigniasJuegoTests
{
    [Theory]
    [InlineData(0, "novato")]
    [InlineData(4, "novato")]
    [InlineData(5, "aprendiz")]
    [InlineData(14, "aprendiz")]
    [InlineData(15, "competente")]
    [InlineData(39, "competente")]
    [InlineData(40, "avanzado")]
    [InlineData(79, "avanzado")]
    [InlineData(80, "experto")]
    [InlineData(200, "experto")]
    public void De_UsaElTramoDeEseJuego(int partidas, string insignia)
    {
        Assert.Equal(insignia, InsigniasJuego.De(partidas));
    }
}
