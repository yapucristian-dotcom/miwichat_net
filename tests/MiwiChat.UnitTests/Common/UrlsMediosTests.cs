using MiwiChat.Application.Common;

namespace MiwiChat.UnitTests.Common;

public sealed class UrlsMediosTests
{
    [Fact]
    public void ReescribeLaRutaHeredadaAunqueSeaAbsoluta()
    {
        var url = UrlsMedios.ReescribirLegado("https://miwi-api.yaps.uk/storage/medios/chat/1/nota.wav");

        Assert.Equal("https://miwi-api.yaps.uk/medios/chat/1/nota.wav", url);
    }
}
