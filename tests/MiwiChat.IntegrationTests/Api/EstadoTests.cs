using System.Net.Http.Json;
using System.Text.Json;
using MiwiChat.IntegrationTests.Support;

namespace MiwiChat.IntegrationTests.Api;

public sealed class EstadoTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public EstadoTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Estado_DevuelveElSobreAunquePostgresNoResponda()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/estado");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("success", out var success));
        Assert.True(success.GetBoolean());
        Assert.True(json.TryGetProperty("correlationId", out _));
        Assert.True(json.GetProperty("data").TryGetProperty("postgres", out var postgres));
        if (!postgres.GetBoolean())
        {
            Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
    }

    [Fact]
    public async Task InvitarSinTokenResponde401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/juegos/crazycat/salas/1/invitar", new { usuario_id = 2 });

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
