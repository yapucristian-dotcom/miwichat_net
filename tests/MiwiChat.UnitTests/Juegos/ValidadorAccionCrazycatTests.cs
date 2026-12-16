using System.Text.Json.Nodes;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Features.Juegos;

namespace MiwiChat.UnitTests.Juegos;

public class ValidadorAccionCrazycatTests
{
    [Fact]
    public void Acepta_un_disparo_actual()
    {
        var payload = JsonNode.Parse("""{"fraction":0.5,"shot":1}""");
        ValidadorAccionCrazycat.Revisar("fire", payload);
    }

    [Fact]
    public void Rechaza_un_tipo_desconocido()
    {
        var error = Assert.Throws<AppException>(() => ValidadorAccionCrazycat.Revisar("teleport", null));
        Assert.Equal("ACCION_INVALIDA", error.Code);
    }

    [Fact]
    public void Rechaza_fuerza_y_item_fuera_de_rango()
    {
        Assert.Throws<AppException>(() => ValidadorAccionCrazycat.Revisar("fire", JsonNode.Parse("""{"fraction":2}""")));
        Assert.Throws<AppException>(() => ValidadorAccionCrazycat.Revisar("use_item", JsonNode.Parse("""{"item":9}""")));
        Assert.Throws<AppException>(() => ValidadorAccionCrazycat.Revisar("select_shot", JsonNode.Parse("""{"shot":4}""")));
    }
}

public class ResultadosCrazycatTests
{
    [Fact]
    public void Lee_dano_aciertos_oro_y_xp_del_snapshot()
    {
        var nodo = JsonNode.Parse(
            """
            {"phase":"gameOver","players":[
              {"id":0,"dealt":250.9,"fired":4,"hits":2},
              {"id":4,"dealt":0,"fired":1,"hits":0},
              {"id":0,"dealt":999,"fired":9,"hits":9}
            ]}
            """);

        var marcas = ResultadosCrazycat.Leer(nodo);

        Assert.Equal(2, marcas.Count);
        Assert.Equal(0, marcas[0].Slot);
        Assert.Equal(250, marcas[0].Dano);
        Assert.Equal(4, marcas[0].Disparos);
        Assert.Equal(2, marcas[0].Aciertos);
        Assert.Equal(25, marcas[0].Oro);
        Assert.Equal(50, marcas[0].Xp);
        Assert.Equal(0, marcas[1].Oro);
    }

    [Fact]
    public void Un_snapshot_viejo_sin_jugadores_no_rompe()
    {
        Assert.Empty(ResultadosCrazycat.Leer(JsonNode.Parse("""{"phase":"gameOver"}""")));
        Assert.Empty(ResultadosCrazycat.Leer(null));
    }
}
