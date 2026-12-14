using System.Text.Json.Nodes;

namespace MiwiChat.Application.Juegos;

public static class RelampagoMotor
{
    public const int SegundosPregunta = 12;
    public const int SegundosResultado = 3;

    public static bool Vencida(JsonObject estado, DateTimeOffset ahora)
    {
        var fase = estado["fase"]?.GetValue<string>();
        if (fase == "pregunta" && Hasta(estado, "cierra_at") is { } cierra)
        {
            return ahora >= cierra;
        }

        if (fase == "resultado" && Hasta(estado, "revela_hasta") is { } revela)
        {
            return ahora >= revela;
        }

        return false;
    }

    public static JsonObject Avanzar(JsonObject estado, DateTimeOffset ahora)
    {
        var fase = estado["fase"]?.GetValue<string>() ?? "pregunta";
        if (fase == "pregunta")
        {
            estado["fase"] = "resultado";
            estado["revela_hasta"] = ahora.AddSeconds(SegundosResultado).ToString("O");
            estado["cierra_at"] = null;
            return estado;
        }

        if (fase != "resultado")
        {
            return estado;
        }

        var ids = estado["pregunta_ids"] as JsonArray ?? [];
        var indice = estado["indice"]?.GetValue<int>() ?? 0;
        var siguiente = indice + 1;
        if (siguiente >= ids.Count)
        {
            estado["fase"] = "fin";
            estado["revela_hasta"] = null;
            return estado;
        }

        AbrirPregunta(estado, siguiente, ahora);
        return estado;
    }

    public static void AbrirPregunta(JsonObject estado, int indice, DateTimeOffset ahora)
    {
        var banco = estado["banco"] as JsonArray ?? [];
        var pregunta = banco.Count == 0 ? new JsonObject() : banco[indice] as JsonObject ?? new JsonObject();
        var opciones = new List<string>();
        if (pregunta["opciones"] is JsonArray arreglo)
        {
            foreach (var item in arreglo)
            {
                if (item is JsonValue valor && valor.TryGetValue<string>(out var texto))
                {
                    opciones.Add(texto);
                }
            }
        }

        var correcta = pregunta["correcta"]?.GetValue<int>() ?? 0;
        if (opciones.Count > 0)
        {
            correcta = Math.Clamp(correcta, 0, opciones.Count - 1);
            var textoCorrecto = opciones[correcta];
            for (var i = opciones.Count - 1; i > 0; i--)
            {
                var j = Random.Shared.Next(i + 1);
                (opciones[i], opciones[j]) = (opciones[j], opciones[i]);
            }

            correcta = opciones.IndexOf(textoCorrecto);
        }

        estado["indice"] = indice;
        estado["ronda"] = indice + 1;
        estado["fase"] = "pregunta";
        estado["enunciado"] = pregunta["enunciado"]?.GetValue<string>() ?? "";
        estado["opciones"] = new JsonArray(opciones.Select(opcion => (JsonNode)opcion).ToArray());
        estado["correcta"] = correcta;
        estado["cierra_at"] = ahora.AddSeconds(SegundosPregunta).ToString("O");
        estado["revela_hasta"] = null;
        estado["ganador_ronda_id"] = null;
        estado["respuestas"] = new JsonObject();
    }

    private static DateTimeOffset? Hasta(JsonObject estado, string campo)
    {
        var texto = estado[campo]?.GetValue<string>();
        return DateTimeOffset.TryParse(texto, out var momento) ? momento : null;
    }
}

public static class DibujoMotor
{
    public const int SegundosDibujo = 60;
    public const int SegundosResultado = 4;

    public static bool Vencida(JsonObject estado, DateTimeOffset ahora)
    {
        var fase = estado["fase"]?.GetValue<string>();
        if (fase == "dibujo" && Hasta(estado, "cierra_at") is { } cierra)
        {
            return ahora >= cierra;
        }

        if (fase == "resultado" && Hasta(estado, "revela_hasta") is { } revela)
        {
            return ahora >= revela;
        }

        return false;
    }

    public static JsonObject Avanzar(JsonObject estado, DateTimeOffset ahora)
    {
        var fase = estado["fase"]?.GetValue<string>();
        if (fase == "dibujo")
        {
            estado["fase"] = "resultado";
            estado["revela_hasta"] = ahora.AddSeconds(SegundosResultado).ToString("O");
            estado["cierra_at"] = null;
            return estado;
        }

        if (fase == "fin")
        {
            return estado;
        }

        var total = estado["total"]?.GetValue<int>() ?? 1;
        var ronda = estado["ronda"]?.GetValue<int>() ?? 0;
        if (ronda >= total)
        {
            estado["fase"] = "fin";
            return estado;
        }

        var jugadores = estado["jugadores"] as JsonArray ?? [];
        var palabras = estado["palabras"] as JsonArray ?? [];
        var palabra = palabras.Count == 0 ? "gato" : palabras[ronda % palabras.Count]?.GetValue<string>() ?? "gato";
        var dibujante = jugadores.Count == 0 ? 0 : jugadores[ronda % jugadores.Count]?.GetValue<long>() ?? 0;
        estado["ronda"] = ronda + 1;
        estado["fase"] = "dibujo";
        estado["dibujante_id"] = dibujante;
        estado["palabra"] = palabra;
        estado["pista"] = Pista(palabra);
        estado["acertador_id"] = null;
        estado["cierra_at"] = ahora.AddSeconds(SegundosDibujo).ToString("O");
        estado["revela_hasta"] = null;
        estado["trazos"] = new JsonArray();
        return estado;
    }

    public static string Pista(string palabra) =>
        palabra.Length == 0 ? "" : string.Join(' ', palabra.Select(_ => "_"));

    public static string Normalizar(string texto)
    {
        var limpio = texto.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var salida = new System.Text.StringBuilder(limpio.Length);
        foreach (var caracter in limpio)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(caracter) == System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (!char.IsWhiteSpace(caracter))
            {
                salida.Append(caracter);
            }
        }

        return salida.ToString();
    }

    private static DateTimeOffset? Hasta(JsonObject estado, string campo)
    {
        var texto = estado[campo]?.GetValue<string>();
        return DateTimeOffset.TryParse(texto, out var momento) ? momento : null;
    }
}
