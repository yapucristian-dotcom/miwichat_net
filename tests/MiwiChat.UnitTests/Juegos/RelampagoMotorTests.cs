using System.Text.Json.Nodes;
using MiwiChat.Application.Juegos;

namespace MiwiChat.UnitTests.Juegos;

public sealed class RelampagoMotorTests
{
    [Fact]
    public void Avanzar_CierraLaPreguntaYLuegoLaRonda()
    {
        var ahora = DateTimeOffset.Parse("2026-11-16T12:00:00Z");
        var estado = new JsonObject
        {
            ["fase"] = "pregunta",
            ["indice"] = 0,
            ["pregunta_ids"] = new JsonArray(1, 2),
            ["banco"] = new JsonArray(
                Pregunta("uno", 0),
                Pregunta("dos", 1)),
            ["cierra_at"] = ahora.AddSeconds(-1).ToString("O")
        };

        Assert.True(RelampagoMotor.Vencida(estado, ahora));
        RelampagoMotor.Avanzar(estado, ahora);
        Assert.Equal("resultado", estado["fase"]?.GetValue<string>());

        estado["revela_hasta"] = ahora.AddSeconds(-1).ToString("O");
        RelampagoMotor.Avanzar(estado, ahora);
        Assert.Equal("pregunta", estado["fase"]?.GetValue<string>());
        Assert.Equal(2, estado["ronda"]?.GetValue<int>());
        Assert.Equal("dos", estado["enunciado"]?.GetValue<string>());
    }

    private static JsonObject Pregunta(string enunciado, int correcta) => new()
    {
        ["enunciado"] = enunciado,
        ["opciones"] = new JsonArray("a", "b"),
        ["correcta"] = correcta
    };
}
