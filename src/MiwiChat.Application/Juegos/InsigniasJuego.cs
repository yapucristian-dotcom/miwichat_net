namespace MiwiChat.Application.Juegos;

/// <summary>
/// Nivel de un juego según las partidas terminadas en ese juego, no en el total.
/// </summary>
public static class InsigniasJuego
{
    public static string De(int partidas) => partidas switch
    {
        < 5 => "novato",
        < 15 => "aprendiz",
        < 40 => "competente",
        < 80 => "avanzado",
        _ => "experto"
    };
}
