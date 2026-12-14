using MiwiChat.Application.Features.Auth;

namespace MiwiChat.UnitTests.Auth;

public sealed class LoginValidatorTests
{
    [Fact]
    public void RechazaCorreoVacio()
    {
        var resultado = new LoginValidator().Validate(new LoginCommand("", "secreta", "flutter"));
        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, error => error.PropertyName == nameof(LoginCommand.CorreoElectronico));
    }

    [Fact]
    public void AceptaCredencialesMinimas()
    {
        var resultado = new LoginValidator().Validate(new LoginCommand("ana@miwichat.local", "secreta", "flutter"));
        Assert.True(resultado.IsValid);
    }
}
