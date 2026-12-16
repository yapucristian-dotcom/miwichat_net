using MiwiChat.Infrastructure.Postgres;

namespace MiwiChat.UnitTests.Postgres;

public sealed class CadenaPgDumpTests
{
    [Fact]
    public void ConvierteLaCadenaDeNpgsqlEnArgumentosSeparados()
    {
        var destino = CadenaPgDump.Leer("Host=127.0.0.1;Port=5432;Database=miwichat;Username=miwi;Password=secreta");

        Assert.Equal("127.0.0.1", destino.Host);
        Assert.Equal(5432, destino.Puerto);
        Assert.Equal("miwichat", destino.BaseDatos);
        Assert.Equal("miwi", destino.Usuario);
        Assert.Equal("secreta", destino.Contrasena);
    }
}
