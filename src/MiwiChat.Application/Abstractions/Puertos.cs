using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Abstractions;

public interface ICuentaRepositorio
{
    Task<CuentaInterna?> BuscarPorCorreoAsync(string correo, CancellationToken cancellationToken);
    Task<CuentaInterna?> BuscarPorIdAsync(long id, CancellationToken cancellationToken);
    Task<CuentaInterna?> BuscarPorProveedorAsync(string proveedor, string identificador, CancellationToken cancellationToken);
    Task<bool> ExisteNombreAsync(string nombre, CancellationToken cancellationToken);
    Task<long> CrearAsync(string nombre, string correo, string? hash, string proveedor, string? identificador, CancellationToken cancellationToken);
    Task MarcarAccesoAsync(long id, CancellationToken cancellationToken);
    Task MarcarVerificadoAsync(long id, CancellationToken cancellationToken);
    Task ActualizarContrasenaAsync(long id, string hash, CancellationToken cancellationToken);
    Task<string?> EstadoAsync(long id, CancellationToken cancellationToken);
    Task GuardarRefreshAsync(long usuarioId, string tokenHash, string dispositivo, DateTimeOffset expira, CancellationToken cancellationToken);
    Task<long?> ConsumirRefreshAsync(string tokenHash, CancellationToken cancellationToken);
    Task RevocarRefreshAsync(long usuarioId, CancellationToken cancellationToken);
    Task<int> InvalidarSanctumAsync(CancellationToken cancellationToken);
    Task<UsuarioDto> CargarAsync(long id, long? espectadorId, CancellationToken cancellationToken);
    Task GuardarOtpAsync(string correo, string proposito, string hash, DateTimeOffset expira, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> OtpsVigentesAsync(string correo, string proposito, CancellationToken cancellationToken);
    Task MarcarOtpUsadoAsync(string correo, string proposito, string hash, CancellationToken cancellationToken);
}

public interface ICatalogoRepositorio
{
    Task<IReadOnlyList<CatalogoDto>> PaisesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogoDto>> CiudadesAsync(long? paisId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogoDto>> IdiomasAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogoDto>> InteresesAsync(CancellationToken cancellationToken);
}

public interface IPerfilRepositorio
{
    Task ActualizarAsync(long usuarioId, PerfilDto datos, CancellationToken cancellationToken);
    Task SincronizarIdiomasAsync(long usuarioId, IReadOnlyList<(long IdiomaId, string Nivel, bool Principal)> idiomas, CancellationToken cancellationToken);
    Task SincronizarInteresesAsync(long usuarioId, IReadOnlyList<long> ids, CancellationToken cancellationToken);
    Task<FotoDto> AgregarFotoAsync(long usuarioId, ArchivoGuardado archivo, CancellationToken cancellationToken);
    Task MarcarFotoPrincipalAsync(long usuarioId, long fotoId, CancellationToken cancellationToken);
    Task EliminarFotoAsync(long usuarioId, long fotoId, CancellationToken cancellationToken);
    Task RecalcularOnboardingAsync(long usuarioId, CancellationToken cancellationToken);
    Task<PreferenciasDto> ObtenerPreferenciasAsync(long usuarioId, CancellationToken cancellationToken);
    Task ActualizarPreferenciasAsync(long usuarioId, PreferenciasDto datos, CancellationToken cancellationToken);
}

public interface IChatRepositorio
{
    Task<IReadOnlyList<ConversacionDto>> ListarAsync(long usuarioId, CancellationToken cancellationToken);
    Task<ConversacionDto> AbrirPrivadaAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<ConversacionDto> ObtenerAsync(long usuarioId, long conversacionId, CancellationToken cancellationToken);
    Task<MensajesPaginaDto> MensajesAsync(long usuarioId, long conversacionId, long? antesId, CancellationToken cancellationToken);
    Task<MensajeDto> EnviarAsync(long usuarioId, long conversacionId, string? contenido, string tipo, ArchivoGuardado? archivo, long? respondeId, CancellationToken cancellationToken);
    Task<MensajeDto> MarcarLeidoAsync(long usuarioId, long mensajeId, CancellationToken cancellationToken);
    Task<string> TraducirAsync(long usuarioId, long mensajeId, long idiomaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<long>> DestinatariosAsync(long conversacionId, CancellationToken cancellationToken);
}

public interface ISocialRepositorio
{
    Task<ListaDto<UsuarioDto>> DescubrirAsync(long usuarioId, DescubrirFiltro filtro, CancellationToken cancellationToken);
    Task<UsuarioDto> PerfilPublicoAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<ListaDto<UsuarioDto>> MatchingAsync(long usuarioId, CancellationToken cancellationToken);
    Task<long?> ElegirAleatorioAsync(long usuarioId, CancellationToken cancellationToken);
    Task<ListaDto<AmistadDto>> AmistadesAsync(long usuarioId, string vista, CancellationToken cancellationToken);
    Task<AmistadDto> SolicitarAmistadAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<AmistadDto> ResponderAmistadAsync(long usuarioId, long amistadId, bool aceptar, CancellationToken cancellationToken);
    Task CancelarAmistadAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<ListaDto<BloqueoDto>> BloqueosAsync(long usuarioId, CancellationToken cancellationToken);
    Task<BloqueoDto> BloquearAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task DesbloquearAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<bool> SonAmigosAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<bool> HayBloqueoAsync(long usuarioId, long otroId, CancellationToken cancellationToken);
    Task<ReporteDto> ReportarAsync(long usuarioId, long otroId, string tipo, string? descripcion, long? mensajeId, long? salaId, CancellationToken cancellationToken);
    Task<ListaDto<ReporteDto>> ReportesAsync(string? estado, CancellationToken cancellationToken);
    Task<ReporteDto> ResolverReporteAsync(long revisorId, long reporteId, string estado, string? notas, CancellationToken cancellationToken);
}

public sealed class DescubrirFiltro
{
    public int Pagina { get; set; } = 1;
    public int PorPagina { get; set; } = 20;
    public long? PaisId { get; set; }
    public long? CiudadId { get; set; }
    public long? IdiomaId { get; set; }
    public string? Genero { get; set; }
    public int? EdadMin { get; set; }
    public int? EdadMax { get; set; }
    public bool Online { get; set; }
    public long[] IdsEnLinea { get; set; } = [];
}

public interface IMapaRepositorio
{
    Task ActualizarUbicacionAsync(long usuarioId, double latitud, double longitud, int? precision, CancellationToken cancellationToken);
    Task<ListaDto<object>> PaisesAsync(CancellationToken cancellationToken);
    Task<object> PaisAsync(long paisId, CancellationToken cancellationToken);
    Task<ListaDto<UsuarioDto>> CercaAsync(long usuarioId, double? latitud, double? longitud, double radioKm, int pagina, CancellationToken cancellationToken);
}

public interface INotificacionRepositorio
{
    Task<NotificacionDto> CrearAsync(long usuarioId, string tipo, string titulo, string? cuerpo, object? datos, CancellationToken cancellationToken);
    Task<PaginaNotificacionesDto> ListarAsync(long usuarioId, long? antesId, int limite, CancellationToken cancellationToken);
    Task MarcarLeidaAsync(long usuarioId, long notificacionId, CancellationToken cancellationToken);
    Task MarcarTodasAsync(long usuarioId, CancellationToken cancellationToken);
    Task RegistrarDispositivoAsync(long usuarioId, string token, string plataforma, string? modelo, string? version, CancellationToken cancellationToken);
    Task DesactivarDispositivoAsync(long usuarioId, string? token, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> TokensAsync(long usuarioId, CancellationToken cancellationToken);
}

public interface ISalaRepositorio
{
    Task<ListaDto<SalaChatDto>> ListarAsync(long usuarioId, CancellationToken cancellationToken);
    Task<SalaChatDto> CrearAsync(long usuarioId, string nombre, string? descripcion, int? limite, CancellationToken cancellationToken);
    Task<SalaChatDto> ObtenerAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaChatDto> UnirseAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task SalirAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
}

public interface IJuegoRepositorio
{
    Task<ListaDto<SalaJuegoDto>> ListarAsync(string juego, long usuarioId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> CrearAsync(string juego, long usuarioId, string nombre, string? modo, long? idiomaId, long? paisId, int? rondas, CancellationToken cancellationToken);
    Task<SalaJuegoDto> ObtenerAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> UnirseAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> SalirAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> ConfigurarAsync(string juego, long usuarioId, long salaId, string? modo, long? idiomaId, long? paisId, int? rondas, CancellationToken cancellationToken);
    Task<SalaJuegoDto> EquipoAsync(string juego, long usuarioId, long salaId, int equipo, CancellationToken cancellationToken);
    Task<SalaJuegoDto> ElegirMobileAsync(long usuarioId, long salaId, string mobile, bool? coraza, CancellationToken cancellationToken);
    Task<SalaJuegoDto> ListoAsync(long usuarioId, long salaId, bool listo, CancellationToken cancellationToken);
    Task<SalaJuegoDto> ConfigurarEscenarioAsync(long usuarioId, long salaId, string? mapa, int? segundos, bool? ssSiempre, string? modo, CancellationToken cancellationToken);
    Task GuardarResultadosCrazycatAsync(long salaId, IReadOnlyList<MarcaCrazycat> marcas, CancellationToken cancellationToken);
    Task<SalaJuegoDto> IniciarAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> TerminarAsync(string juego, long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<long>> IdsEnJuegoAsync(string juego, CancellationToken cancellationToken);
    Task<IReadOnlyList<(long UsuarioId, string Nombre)>> ParticipantesAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<(long Id, string Enunciado, string[] Opciones, int Correcta)>> PreguntasAsync(string? ambito, string? idioma, string? pais, int cantidad, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> PalabrasAsync(int cantidad, CancellationToken cancellationToken);
    Task CerrarAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task SumarPartidasTerminadasAsync(string juego, long salaId, CancellationToken cancellationToken);
}

public interface IVerdadRepositorio
{
    Task ConfigurarAsync(long usuarioId, long salaId, IReadOnlyList<string> categorias, int rondas, CancellationToken cancellationToken);
    Task ConsentirAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<SalaJuegoDto> IniciarAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<EstadoVerdadDto> EstadoAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task<EstadoVerdadDto> ElegirAsync(long usuarioId, long salaId, string modalidad, CancellationToken cancellationToken);
    Task<EstadoVerdadDto> ResponderAsync(long usuarioId, long salaId, string? texto, ArchivoEntrante? archivo, CancellationToken cancellationToken);
    Task<EstadoVerdadDto> RechazarAsync(long usuarioId, long salaId, CancellationToken cancellationToken);
    Task ReportarAsync(long usuarioId, long salaId, long? turnoId, CancellationToken cancellationToken);
    Task TrasSalidaAsync(long salaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<long>> VencerAsync(CancellationToken cancellationToken);
}

public interface IPresencia
{
    Task MarcarAsync(long usuarioId, CancellationToken cancellationToken);
    Task<bool> EnLineaAsync(long usuarioId, CancellationToken cancellationToken);
    Task<IReadOnlySet<long>> EnLineaAsync(IEnumerable<long> ids, CancellationToken cancellationToken);
    Task<long[]> IdsEnLineaAsync(CancellationToken cancellationToken);
}

public sealed record TrazosPartida(int Desde, int Ultimo, IReadOnlyList<string> Trazos);

public interface IEstadoPartida
{
    Task GuardarAsync(string juego, long salaId, string json, bool latido, CancellationToken cancellationToken);
    Task<string?> LeerAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task<bool> TieneLatidoAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task<long> AgregarAccionAsync(string juego, long salaId, string json, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> AccionesDesdeAsync(string juego, long salaId, long despuesId, CancellationToken cancellationToken);
    Task ReiniciarAccionesAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task<long> AgregarTrazoAsync(string juego, long salaId, string json, CancellationToken cancellationToken);
    Task<TrazosPartida> TrazosDesdeAsync(string juego, long salaId, long despuesId, CancellationToken cancellationToken);
    Task ReiniciarTrazosAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task MarcarSinSocketAsync(string juego, long salaId, CancellationToken cancellationToken);
    Task<bool> HaySinSocketAsync(string juego, long salaId, CancellationToken cancellationToken);
}

public interface IHashContrasena
{
    string Generar(string plana);
    bool Verificar(string plana, string hash);
}

public interface IEmisorTokens
{
    string Access(long usuarioId, string rol, string nombre);
    string Refresh();
    string HashRefresh(string token);
    DateTimeOffset ExpiraRefresh();
}

public interface IAlmacenArchivos
{
    Task<ArchivoGuardado> GuardarAsync(string carpeta, ArchivoEntrante archivo, CancellationToken cancellationToken);
}

public interface IEmisorCorreo
{
    Task EnviarCodigoAsync(string correo, string proposito, string codigo, CancellationToken cancellationToken);
}

public interface IEmisorPush
{
    Task EnviarAsync(long usuarioId, string titulo, string cuerpo, IReadOnlyDictionary<string, string> datos, CancellationToken cancellationToken);
}

public interface IVerificadorIdentidad
{
    Task<PerfilIdentidad> GoogleAsync(string idToken, CancellationToken cancellationToken);
    Task<PerfilIdentidad> AppleAsync(string idToken, CancellationToken cancellationToken);
}

public interface ITraductor
{
    Task<string> TraducirAsync(string texto, string idiomaCodigo, CancellationToken cancellationToken);
}

public interface IEmisorTiempoReal
{
    Task PublicarAsync(string grupo, string evento, object payload, CancellationToken cancellationToken);
}
