using System.Text.Json.Nodes;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;

namespace MiwiChat.Application.Features.Juegos;

/// Rechaza acciones de CRAZYCAT que el cliente no debería poder mandar.
public static class ValidadorAccionCrazycat
{
    private static readonly HashSet<string> Tipos = [
        "move", "aim", "fire", "power", "power_set", "say", "say_audio",
        "select_shot", "use_item", "move_to"
    ];

    public static void Revisar(string tipo, JsonNode? payload)
    {
        if (!Tipos.Contains(tipo))
        {
            throw new AppException("Esa acción no existe.", ErrorCodes.AccionInvalida);
        }

        if (payload is not JsonObject cuerpo)
        {
            return;
        }

        if (cuerpo["fraction"] is JsonValue fraccion && fraccion.TryGetValue<double>(out var valor) && (valor < 0 || valor > 1))
        {
            throw new AppException("La fuerza tiene que estar entre 0 y 1.", ErrorCodes.AccionInvalida);
        }

        if (cuerpo["shot"] is JsonValue tiro && tiro.TryGetValue<int>(out var shot) && shot is < 1 or > 3)
        {
            throw new AppException("El tiro tiene que ser 1, 2 o SS.", ErrorCodes.AccionInvalida);
        }

        if (cuerpo["item"] is JsonValue item && item.TryGetValue<int>(out var cual) && cual is < 0 or > 5)
        {
            throw new AppException("Ese ítem no existe.", ErrorCodes.AccionInvalida);
        }
    }
}
