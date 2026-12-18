namespace MiwiChat.Application.Contratos;

public sealed class PaisDto
{
    public long Id { get; set; }
    public string? CodigoIso { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? EmojiBandera { get; set; }
}

public sealed class CiudadDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
}

public sealed class CatalogoDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Codigo { get; set; }
    public string? CodigoIso { get; set; }
    public string? Emoji { get; set; }
    public string? EmojiBandera { get; set; }
    public string? NombreNativo { get; set; }
}

public sealed class PerfilDto
{
    public string? NombreMostrar { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public string? Genero { get; set; }
    public string? Biografia { get; set; }
    public string? FotoPerfilUrl { get; set; }
    public bool MostrarEdad { get; set; } = true;
    public bool MostrarCiudad { get; set; } = true;
    public bool OnboardingCompleto { get; set; }
    public PaisDto? Pais { get; set; }
    public CiudadDto? Ciudad { get; set; }
}

public sealed class PreferenciasDto
{
    public bool PermitirMensajesDesconocidos { get; set; } = true;
    public bool PermitirImagenes { get; set; } = true;
    public bool PermitirVideos { get; set; } = true;
    public bool PermitirAudios { get; set; } = true;
    public bool PermitirArchivos { get; set; } = true;
    public string QuienPuedeEnviarImagenes { get; set; } = "todos";
    public string QuienPuedeEnviarVideos { get; set; } = "todos";
    public string QuienPuedeEnviarAudios { get; set; } = "todos";
    public string QuienPuedeEnviarArchivos { get; set; } = "todos";
    public bool MostrarEstadoOnline { get; set; } = true;
    public bool MostrarUltimoVisto { get; set; } = true;
    public bool PermitirSolicitudesAmistad { get; set; } = true;
    public bool RecibirNotificaciones { get; set; } = true;
    public bool RecibirNotificacionesMensajes { get; set; } = true;
    public bool RecibirNotificacionesAmistades { get; set; } = true;
    public string ModoPrivacidad { get; set; } = "publico";
    public bool MostrarEnDescubrimiento { get; set; } = true;
    public bool MostrarEnMapa { get; set; } = true;
    public bool CompartirUbicacion { get; set; }
}

public sealed class IdiomaUsuarioDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Codigo { get; set; }
    public string? Nivel { get; set; }
    public bool EsPrincipal { get; set; }
}

public sealed class InteresDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Codigo { get; set; }
    public string? Emoji { get; set; }
}

public sealed class FotoDto
{
    public long Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? MiniaturaUrl { get; set; }
    public bool EsPrincipal { get; set; }
}

public sealed class UsuarioDto
{
    public long Id { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string? CorreoElectronico { get; set; }
    public string? Rol { get; set; }
    public string? Estado { get; set; }
    public bool CorreoVerificado { get; set; }
    public DateTimeOffset? UltimoVistoAt { get; set; }
    public bool? Online { get; set; }
    public int? Afinidad { get; set; }
    public int? DistanciaMetros { get; set; }
    public bool? EsAmigo { get; set; }
    public string? AmistadEstado { get; set; }
    public PerfilDto? Perfil { get; set; }
    public PreferenciasDto? Preferencias { get; set; }
    public IReadOnlyList<IdiomaUsuarioDto> Idiomas { get; set; } = [];
    public IReadOnlyList<InteresDto> Intereses { get; set; } = [];
    public IReadOnlyList<FotoDto> Fotos { get; set; } = [];
}

public sealed class SesionDto
{
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public UsuarioDto Usuario { get; set; } = new();
}

public sealed class CuentaInterna
{
    public long Id { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string CorreoElectronico { get; set; } = string.Empty;
    public string? Contrasena { get; set; }
    public string ProveedorAutenticacion { get; set; } = "local";
    public string? IdentificadorProveedor { get; set; }
    public string Rol { get; set; } = "usuario";
    public string Estado { get; set; } = "activo";
    public DateTimeOffset? EliminadoAt { get; set; }
}

public sealed class ListaDto<T>
{
    public IReadOnlyList<T> Data { get; set; } = [];
}

public sealed class MensajeDto
{
    public long Id { get; set; }
    public long ConversacionId { get; set; }
    public long? UsuarioId { get; set; }
    public string Tipo { get; set; } = "texto";
    public string? Contenido { get; set; }
    public string? ArchivoUrl { get; set; }
    public string? NombreArchivo { get; set; }
    public string? MimeType { get; set; }
    public int? TamanoBytes { get; set; }
    public int? DuracionSegundos { get; set; }
    public long? MensajeRespondeId { get; set; }
    public bool Editado { get; set; }
    public DateTimeOffset? CreadoAt { get; set; }
    public bool Leido { get; set; }
    public UsuarioDto? Autor { get; set; }
}

public sealed class ConversacionDto
{
    public long Id { get; set; }
    public string Tipo { get; set; } = "privada";
    public string? Titulo { get; set; }
    public int NoLeidos { get; set; }
    public DateTimeOffset? UltimoMensajeAt { get; set; }
    public UsuarioDto? Otro { get; set; }
    public MensajeDto? UltimoMensaje { get; set; }
    public SalaBreveDto? Sala { get; set; }
}

public sealed class SalaBreveDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
}

public sealed class MetaMensajesDto
{
    public bool TieneMas { get; set; }
    public long? SiguienteAntesId { get; set; }
}

public sealed class MensajesPaginaDto
{
    public ConversacionDto? Conversacion { get; set; }
    public IReadOnlyList<MensajeDto> Mensajes { get; set; } = [];
    public MetaMensajesDto Meta { get; set; } = new();
}

public sealed class EnvioMensajeDto
{
    public MensajeDto Data { get; set; } = new();
}

public sealed class AmistadDto
{
    public long Id { get; set; }
    public string Estado { get; set; } = string.Empty;
    public bool SoySolicitante { get; set; }
    public UsuarioDto? Usuario { get; set; }
}

public sealed class BloqueoDto
{
    public long Id { get; set; }
    public UsuarioDto Usuario { get; set; } = new();
}

public sealed class NotificacionDto
{
    public long Id { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Tipo { get; set; }
    public string? Cuerpo { get; set; }
    public DateTimeOffset? LeidaAt { get; set; }
    public DateTimeOffset? CreadoAt { get; set; }
    public object? Datos { get; set; }
    public string? FotoPerfilUrl { get; set; }
}

public sealed class PaginaNotificacionesDto
{
    public NotificacionDto[] Data { get; set; } = [];
    public bool HayMas { get; set; }
    public int NoLeidas { get; set; }
}

public sealed class ReporteDto
{
    public long Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string? NotasRevision { get; set; }
    public DateTimeOffset? CreadoAt { get; set; }
    public DateTimeOffset? ResueltoAt { get; set; }
    public UsuarioDto? Reportante { get; set; }
    public UsuarioDto? Reportado { get; set; }
}

public readonly record struct MarcaCrazycat(int Slot, int Dano, int Disparos, int Aciertos, int Oro, int Xp);

public sealed class ParticipanteJuegoDto
{
    public long UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string? FotoPerfilUrl { get; set; }
    public bool EsAnfitrion { get; set; }
    public int? Equipo { get; set; }
    public int? Slot { get; set; }
    public string? Mobile { get; set; }
    public bool Coraza { get; set; }
    public bool Listo { get; set; }
    public int Partidas { get; set; }
    public string Insignia { get; set; } = "novato";
    public int Dano { get; set; }
    public int Disparos { get; set; }
    public int Aciertos { get; set; }
    public int Oro { get; set; }
    public int Xp { get; set; }
}

public sealed class SalaJuegoDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Estado { get; set; } = "esperando";
    public string? Modo { get; set; }
    public int? Rondas { get; set; }
    public int? Semilla { get; set; }
    public string? Mapa { get; set; }
    public int? SegundosTurno { get; set; }
    public int VersionReglas { get; set; } = 1;
    public bool SsSiempre { get; set; }
    public long AnfitrionId { get; set; }
    public bool SoyAnfitrion { get; set; }
    public bool EstoyDentro { get; set; }
    public int Jugadores { get; set; }
    public int Cupos { get; set; } = 8;
    public CatalogoDto? Idioma { get; set; }
    public PaisDto? Pais { get; set; }
    public IReadOnlyList<ParticipanteJuegoDto> Participantes { get; set; } = [];
}

public sealed class SalaChatDto
{
    public long Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? Descripcion { get; set; }
    public bool EsPublica { get; set; } = true;
    public bool Activa { get; set; } = true;
    public int LimiteUsuarios { get; set; }
    public int Miembros { get; set; }
    public bool EstoyDentro { get; set; }
    public CatalogoDto? Idioma { get; set; }
    public PaisDto? Pais { get; set; }
    public long? ConversacionId { get; set; }
}

public sealed class ArchivoGuardado
{
    public string Url { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public string Disco { get; set; } = "medios";
    public string? MimeType { get; set; }
    public int TamanoBytes { get; set; }
    public string? NombreArchivo { get; set; }
    public int? DuracionSegundos { get; set; }
}

public sealed class PerfilIdentidad
{
    public string Proveedor { get; set; } = string.Empty;
    public string Identificador { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string? Nombre { get; set; }
}

public sealed class ArchivoEntrante
{
    public byte[] Contenido { get; set; } = [];
    public string Nombre { get; set; } = "archivo";
    public string ContentType { get; set; } = "application/octet-stream";
}
