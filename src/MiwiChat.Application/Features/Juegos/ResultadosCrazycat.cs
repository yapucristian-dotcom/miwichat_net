using System.Text.Json.Nodes;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Juegos;

/// Lee del snapshot del anfitrión el daño, los disparos y los aciertos.
/// El oro es el daño entre 10 y la XP el daño entre 5, igual que en el cliente.
public static class ResultadosCrazycat
{
    public static IReadOnlyList<MarcaCrazycat> Leer(JsonNode? estado)
    {
        if (estado is not JsonObject raiz || raiz["players"] is not JsonArray jugadores)
        {
            return [];
        }

        var vistos = new HashSet<int>();
        var marcas = new List<MarcaCrazycat>();
        foreach (var nodo in jugadores)
        {
            if (nodo is not JsonObject jugador)
            {
                continue;
            }

            var slot = Entero(jugador["id"]);
            if (slot is null or < 0 or > 7 || !vistos.Add(slot.Value))
            {
                continue;
            }

            var dano = ParteEntera(jugador["dealt"]);
            marcas.Add(new MarcaCrazycat(
                slot.Value,
                dano,
                ParteEntera(jugador["fired"]),
                ParteEntera(jugador["hits"]),
                ParteEntera(jugador["dealt"], 10),
                ParteEntera(jugador["dealt"], 5)));
        }

        return marcas;
    }

    private static int? Entero(JsonNode? nodo)
    {
        if (!Numero(nodo, out var numero))
        {
            return null;
        }

        return (int)Math.Floor(numero);
    }

    /// Parte entera de [nodo], o de nodo/divisor si se pide la recompensa.
    private static int ParteEntera(JsonNode? nodo, int divisor = 1)
    {
        if (divisor < 1 || !Numero(nodo, out var numero) || numero <= 0)
        {
            return 0;
        }

        return (int)Math.Floor(numero / divisor);
    }

    private static bool Numero(JsonNode? nodo, out double numero)
    {
        numero = 0;
        if (nodo is not JsonValue valor)
        {
            return false;
        }

        if (valor.TryGetValue<double>(out numero) || valor.TryGetValue<int>(out var entero) && Asignar(entero, out numero) || valor.TryGetValue<long>(out var largo) && Asignar(largo, out numero))
        {
            return true;
        }

        return false;
    }

    private static bool Asignar(long valor, out double numero)
    {
        numero = valor;
        return true;
    }
}
