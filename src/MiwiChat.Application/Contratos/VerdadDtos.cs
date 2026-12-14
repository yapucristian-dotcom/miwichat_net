namespace MiwiChat.Application.Contratos;

public sealed class EstadoVerdadDto
{
    public SalaJuegoDto Sala { get; set; } = new();
    public string? Fase { get; set; }
    public long? TurnoUsuarioId { get; set; }
    public string? TurnoNombre { get; set; }
    public DateTimeOffset? VenceAt { get; set; }
    public int Vuelta { get; set; }
    public int Rondas { get; set; }
    public string[] Categorias { get; set; } = [];
    public bool EroticaDisponible { get; set; }
    public long[] Consentidos { get; set; } = [];
    public int PasesUsados { get; set; }
    public int PasesMaximos { get; set; } = 2;
    public CartaVerdadDto? Carta { get; set; }
    public CartaVerdadDto[] Respuestas { get; set; } = [];
}

public sealed class CartaVerdadDto
{
    public long Id { get; set; }
    public long UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = "";
    public string Modalidad { get; set; } = "";
    public string Estado { get; set; } = "";
    public string? TextoCarta { get; set; }
    public string? TipoRespuesta { get; set; }
    public string? Respuesta { get; set; }
    public string? Url { get; set; }
    public string? Mime { get; set; }
}
