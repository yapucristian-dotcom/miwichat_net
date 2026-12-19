using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MiwiChat.API.Authentication;
using MiwiChat.API.Extensions;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Common.Responses;
using MiwiChat.Application.Features.Admin;
using MiwiChat.Application.Features.Juegos;
using MiwiChat.Application.Features.Mapa;
using MiwiChat.Application.Features.Notificaciones;
using MiwiChat.Application.Features.Salas;
using MiwiChat.Application.Features.Social;

namespace MiwiChat.API.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.Usuario)]
[Route("api")]
public sealed class SocialApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public SocialApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("descubrir")]
    [EnableRateLimiting("descubrir")]
    public async Task<IActionResult> Descubrir([FromQuery] DescubrirFiltro filtro, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new DescubrirQuery(UsuarioHttp.Id(HttpContext), filtro), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("usuarios/{id:long}")]
    [EnableRateLimiting("descubrir")]
    public async Task<IActionResult> Publico(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new PerfilPublicoQuery(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("presencia/heartbeat")]
    [EnableRateLimiting("presencia")]
    public async Task<IActionResult> Heartbeat(CancellationToken cancellationToken)
    {
        await _mediator.Send(new HeartbeatCommand(UsuarioHttp.Id(HttpContext)), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("matching")]
    [EnableRateLimiting("matching")]
    public async Task<IActionResult> Matching(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new MatchingQuery(UsuarioHttp.Id(HttpContext)), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("chat-aleatorio")]
    [EnableRateLimiting("matching")]
    public async Task<IActionResult> Aleatorio(CancellationToken cancellationToken)
    {
        var resultado = await _mediator.Send(new ChatAleatorioCommand(UsuarioHttp.Id(HttpContext)), cancellationToken);
        return Ok(ApiResponse.Ok(resultado, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("amistades")]
    [EnableRateLimiting("amistad")]
    public Task<IActionResult> Amistades(CancellationToken cancellationToken) => AmistadesDe("aceptadas", cancellationToken);

    [HttpGet("amistades/solicitudes")]
    [EnableRateLimiting("amistad")]
    public Task<IActionResult> Recibidas(CancellationToken cancellationToken) => AmistadesDe("recibidas", cancellationToken);

    [HttpGet("amistades/enviadas")]
    [EnableRateLimiting("amistad")]
    public Task<IActionResult> Enviadas(CancellationToken cancellationToken) => AmistadesDe("enviadas", cancellationToken);

    [HttpPost("usuarios/{id:long}/amistad")]
    [EnableRateLimiting("amistad")]
    public async Task<IActionResult> Solicitar(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { amistad = await _mediator.Send(new SolicitarAmistadCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("amistades/{id:long}/aceptar")]
    [EnableRateLimiting("amistad")]
    public async Task<IActionResult> Aceptar(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { amistad = await _mediator.Send(new ResponderAmistadCommand(UsuarioHttp.Id(HttpContext), id, true), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("amistades/{id:long}/rechazar")]
    [EnableRateLimiting("amistad")]
    public async Task<IActionResult> Rechazar(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { amistad = await _mediator.Send(new ResponderAmistadCommand(UsuarioHttp.Id(HttpContext), id, false), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpDelete("usuarios/{id:long}/amistad")]
    [EnableRateLimiting("amistad")]
    public async Task<IActionResult> Cancelar(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new CancelarAmistadCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("bloqueos")]
    [EnableRateLimiting("bloquear")]
    public async Task<IActionResult> Bloqueos(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarBloqueosQuery(UsuarioHttp.Id(HttpContext)), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("usuarios/{id:long}/bloquear")]
    [EnableRateLimiting("bloquear")]
    public async Task<IActionResult> Bloquear(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { bloqueo = await _mediator.Send(new BloquearCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpDelete("usuarios/{id:long}/bloquear")]
    [EnableRateLimiting("bloquear")]
    public async Task<IActionResult> Desbloquear(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DesbloquearCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("usuarios/{id:long}/reportar")]
    [EnableRateLimiting("reportar")]
    public async Task<IActionResult> Reportar(long id, [FromBody] ReporteBody body, CancellationToken cancellationToken) =>
        StatusCode(201, ApiResponse.Ok(new { reporte = await _mediator.Send(new ReportarCommand(UsuarioHttp.Id(HttpContext), id, body.Tipo, body.Descripcion, body.MensajeId, body.SalaId), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("notificaciones")]
    [EnableRateLimiting("notificaciones")]
    public async Task<IActionResult> Notificaciones([FromQuery(Name = "antes_id")] long? antesId, [FromQuery] int? limite, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarNotificacionesQuery(UsuarioHttp.Id(HttpContext), antesId, limite is int pedido ? Math.Clamp(pedido, 1, 20) : 50), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("notificaciones/{id:long}/leida")]
    [EnableRateLimiting("notificaciones")]
    public async Task<IActionResult> Leida(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new LeerNotificacionCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("notificaciones/leer-todas")]
    [EnableRateLimiting("notificaciones")]
    public async Task<IActionResult> LeerTodas(CancellationToken cancellationToken)
    {
        await _mediator.Send(new LeerNotificacionesCommand(UsuarioHttp.Id(HttpContext)), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("dispositivos")]
    [EnableRateLimiting("notificaciones")]
    public async Task<IActionResult> Dispositivo([FromBody] DispositivoBody body, CancellationToken cancellationToken)
    {
        await _mediator.Send(new RegistrarDispositivoCommand(UsuarioHttp.Id(HttpContext), body.TokenNotificacion, body.Plataforma, body.Modelo, body.VersionApp), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpDelete("dispositivos")]
    [EnableRateLimiting("notificaciones")]
    public async Task<IActionResult> QuitarDispositivo([FromBody] DispositivoBajaBody? body, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DesactivarDispositivoCommand(UsuarioHttp.Id(HttpContext), body?.TokenNotificacion), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPut("ubicacion")]
    [EnableRateLimiting("mapa")]
    public async Task<IActionResult> Ubicacion([FromBody] UbicacionBody body, CancellationToken cancellationToken)
    {
        await _mediator.Send(new ActualizarUbicacionCommand(UsuarioHttp.Id(HttpContext), body.Latitud, body.Longitud, body.PrecisionMetros), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("mapa/paises")]
    [EnableRateLimiting("mapa")]
    public async Task<IActionResult> MapaPaises(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new MapaPaisesQuery(), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("mapa/paises/{id:long}")]
    [EnableRateLimiting("mapa")]
    public async Task<IActionResult> MapaPais(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new MapaPaisQuery(id), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("mapa/cerca")]
    [EnableRateLimiting("mapa")]
    public async Task<IActionResult> Cerca([FromQuery] double? latitud, [FromQuery] double? longitud, [FromQuery(Name = "radio_km")] double radioKm = 50, [FromQuery] int pagina = 1, CancellationToken cancellationToken = default) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new CercaQuery(UsuarioHttp.Id(HttpContext), latitud, longitud, radioKm, pagina), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("salas")]
    [EnableRateLimiting("salas")]
    public async Task<IActionResult> Salas(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarSalasQuery(UsuarioHttp.Id(HttpContext)), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("salas")]
    [EnableRateLimiting("salas")]
    public async Task<IActionResult> CrearSala([FromBody] SalaBody body, CancellationToken cancellationToken) =>
        StatusCode(201, ApiResponse.Ok(new { sala = await _mediator.Send(new CrearSalaCommand(UsuarioHttp.Id(HttpContext), body.Nombre, body.Descripcion, body.LimiteUsuarios), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("salas/{id:long}")]
    [EnableRateLimiting("salas")]
    public async Task<IActionResult> Sala(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new VerSalaQuery(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("salas/{id:long}/unirse")]
    [EnableRateLimiting("salas")]
    public async Task<IActionResult> Unirse(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new UnirseSalaCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpDelete("salas/{id:long}/salir")]
    [EnableRateLimiting("salas")]
    public async Task<IActionResult> Salir(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new SalirSalaCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    private async Task<IActionResult> AmistadesDe(string vista, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarAmistadesQuery(UsuarioHttp.Id(HttpContext), vista), cancellationToken), correlationId: HttpContext.GetCorrelationId()));
}

public sealed record ReporteBody(string Tipo, string? Descripcion, long? MensajeId, long? SalaId);
public sealed record DispositivoBody(string TokenNotificacion, string Plataforma, string? Modelo, string? VersionApp);
public sealed record DispositivoBajaBody(string? TokenNotificacion);
public sealed record UbicacionBody(double Latitud, double Longitud, int? PrecisionMetros);
public sealed record SalaBody(string Nombre, string? Descripcion, int? LimiteUsuarios);

[ApiController]
[Authorize(Policy = AuthorizationPolicies.Usuario)]
[Route("api/juegos")]
public sealed class JuegosApiController : ControllerBase
{
    private static readonly JsonSerializerOptions TextoJson = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly IMediator _mediator;
    public JuegosApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("{juego}/salas")]
    public async Task<IActionResult> Listar(string juego, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarSalasJuegoQuery(Normalizar(juego), UsuarioHttp.Id(HttpContext)), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas")]
    public async Task<IActionResult> Crear(string juego, [FromBody] SalaJuegoBody body, CancellationToken cancellationToken) =>
        StatusCode(201, ApiResponse.Ok(new { sala = await _mediator.Send(new CrearSalaJuegoCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), body.Nombre, body.Modo, body.IdiomaId, body.PaisId, body.Rondas), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("{juego}/salas/{id:long}")]
    public async Task<IActionResult> Ver(string juego, long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new VerSalaJuegoQuery(Normalizar(juego), UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/invitar")]
    public async Task<IActionResult> Invitar(string juego, long id, [FromBody] InvitarSalaBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { notificacion = await _mediator.Send(new InvitarSalaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id, body.UsuarioId), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/unirse")]
    public async Task<IActionResult> Unirse(string juego, long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new UnirseSalaJuegoCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpDelete("{juego}/salas/{id:long}/salir")]
    public async Task<IActionResult> Salir(string juego, long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new SalirSalaJuegoCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/configurar")]
    public async Task<IActionResult> Configurar(string juego, long id, [FromBody] SalaConfigBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new ConfigurarSalaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id, body.Modo, body.IdiomaId, body.PaisId, body.Rondas), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("crazycat/salas/{id:long}/mobile")]
    public async Task<IActionResult> Mobile(long id, [FromBody] MobileBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new ElegirMobileCrazycatCommand(UsuarioHttp.Id(HttpContext), id, body.Mobile, body.Coraza), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("crazycat/salas/{id:long}/escenario")]
    public async Task<IActionResult> Escenario(long id, [FromBody] EscenarioBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new ConfigurarEscenarioCrazycatCommand(UsuarioHttp.Id(HttpContext), id, body.Mapa, body.SegundosTurno, body.SsSiempre, body.Modo), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("crazycat/salas/{id:long}/listo")]
    public async Task<IActionResult> Listo(long id, [FromBody] ListoBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new ListoCrazycatCommand(UsuarioHttp.Id(HttpContext), id, body.Listo), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("crazycat/salas/{id:long}/equipo")]
    public async Task<IActionResult> Equipo(long id, [FromBody] EquipoBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new EquipoCrazycatCommand(UsuarioHttp.Id(HttpContext), id, body.Equipo), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/iniciar")]
    public async Task<IActionResult> Iniciar(string juego, long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new IniciarPartidaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/lobby")]
    public async Task<IActionResult> Lobby(string juego, long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { sala = await _mediator.Send(new TerminarPartidaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("{juego}/salas/{id:long}/estado")]
    public async Task<IActionResult> Estado(string juego, long id, [FromQuery(Name = "despues_trazo_id")] long despuesTrazoId, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new EstadoPartidaQuery(Normalizar(juego), UsuarioHttp.Id(HttpContext), id, despuesTrazoId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("relampago/salas/{id:long}/responder")]
    public async Task<IActionResult> Responder(long id, [FromBody] RespuestaBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ResponderRelampagoCommand(UsuarioHttp.Id(HttpContext), id, body.Ronda, body.Opcion), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("dibujo/salas/{id:long}/adivinar")]
    public async Task<IActionResult> Adivinar(long id, [FromBody] AdivinarBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new AdivinarDibujoCommand(UsuarioHttp.Id(HttpContext), id, body.Ronda, body.Texto), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("dibujo/salas/{id:long}/trazo")]
    [EnableRateLimiting("dibujo-trazo")]
    public async Task<IActionResult> Trazo(long id, [FromBody] JsonElement cuerpo, CancellationToken cancellationToken)
    {
        var borrar = cuerpo.TryGetProperty("borrar", out var flag) && flag.ValueKind == JsonValueKind.True;
        var trazo = await _mediator.Send(new TrazoDibujoCommand(UsuarioHttp.Id(HttpContext), id, new JsonElementCompat(cuerpo.GetRawText()), borrar), cancellationToken);
        return trazo is null
            ? Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()))
            : Ok(ApiResponse.Ok(new { trazo }, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("dibujo/salas/{id:long}/borrar")]
    public async Task<IActionResult> Borrar(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new TrazoDibujoCommand(UsuarioHttp.Id(HttpContext), id, new JsonElementCompat("{}"), true), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("{juego}/salas/{id:long}/chat")]
    public async Task<IActionResult> Chat(string juego, long id, [FromBody] ChatJuegoBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ChatPartidaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id, body.Texto, null, null), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("{juego}/salas/{id:long}/audio")]
    public async Task<IActionResult> Audio(string juego, long id, IFormFile archivo, CancellationToken cancellationToken)
    {
        var adjunto = await UsuarioHttp.LeerAsync(archivo, cancellationToken) ?? throw new ValidationException("archivo", "Debes adjuntar una nota de voz.");
        var cid = Request.HasFormContentType ? Request.Form["cid"].ToString() : null;
        return Ok(ApiResponse.Ok(await _mediator.Send(new ChatPartidaCommand(Normalizar(juego), UsuarioHttp.Id(HttpContext), id, null, adjunto, string.IsNullOrWhiteSpace(cid) ? null : cid), cancellationToken), correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("crazycat/salas/{id:long}/accion")]
    [EnableRateLimiting("crazycat-accion")]
    public async Task<IActionResult> Accion(long id, [FromBody] JsonElement cuerpo, CancellationToken cancellationToken)
    {
        var tipo = cuerpo.TryGetProperty("tipo", out var nodo) ? nodo.GetString() ?? "accion" : "accion";
        await _mediator.Send(new AccionCrazycatCommand(UsuarioHttp.Id(HttpContext), id, tipo, cuerpo.GetRawText()), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("crazycat/salas/{id:long}/acciones")]
    [EnableRateLimiting("crazycat-sync")]
    public async Task<IActionResult> Acciones(long id, [FromQuery(Name = "despues_id")] long despuesId, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new AccionesCrazycatQuery(UsuarioHttp.Id(HttpContext), id, despuesId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("crazycat/salas/{id:long}/sincronizar")]
    [EnableRateLimiting("crazycat-sync")]
    public async Task<IActionResult> Sincronizar(long id, [FromQuery(Name = "despues_id")] long despuesId, [FromQuery(Name = "sin_socket")] int? sinSocket, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new SincronizarCrazycatQuery(UsuarioHttp.Id(HttpContext), id, despuesId, sinSocket == 1), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("crazycat/salas/{id:long}/estado")]
    [EnableRateLimiting("crazycat-estado")]
    public async Task<IActionResult> PublicarEstado(long id, [FromQuery(Name = "despues_id")] long despuesId, [FromBody] JsonElement cuerpo, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new PublicarEstadoCrazycatCommand(UsuarioHttp.Id(HttpContext), id, despuesId, cuerpo.GetRawText()), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("rabbit/salas/{id:long}/accion")]
    [EnableRateLimiting("rabbit-accion")]
    public async Task<IActionResult> AccionRabbit(long id, [FromBody] JsonElement cuerpo, CancellationToken cancellationToken)
    {
        await _mediator.Send(new AccionRabbitCommand(UsuarioHttp.Id(HttpContext), id, cuerpo.GetRawText()), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpGet("rabbit/salas/{id:long}/sincronizar")]
    [EnableRateLimiting("rabbit-sync")]
    public async Task<IActionResult> SincronizarRabbit(long id, [FromQuery(Name = "despues_id")] long despuesId, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new SincronizarRabbitQuery(UsuarioHttp.Id(HttpContext), id, despuesId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("rabbit/salas/{id:long}/estado")]
    [EnableRateLimiting("rabbit-estado")]
    public async Task<IActionResult> PublicarEstadoRabbit(long id, [FromQuery(Name = "despues_id")] long despuesId, [FromBody] JsonElement cuerpo, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new PublicarEstadoRabbitCommand(UsuarioHttp.Id(HttpContext), id, despuesId, cuerpo.GetRawText()), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("verdad/salas/{id:long}/categorias")]
    public async Task<IActionResult> CategoriasVerdad(long id, [FromBody] VerdadConfigBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ConfigurarVerdadCommand(UsuarioHttp.Id(HttpContext), id, body.Categorias ?? [], body.Rondas ?? 1), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("verdad/salas/{id:long}/consentimiento")]
    public async Task<IActionResult> ConsentimientoVerdad(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ConsentirVerdadCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("verdad/salas/{id:long}/partida")]
    public async Task<IActionResult> PartidaVerdad(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new EstadoVerdadQuery(UsuarioHttp.Id(HttpContext), id), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("verdad/salas/{id:long}/elegir")]
    public async Task<IActionResult> ElegirVerdad(long id, [FromBody] VerdadElegirBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ElegirVerdadCommand(UsuarioHttp.Id(HttpContext), id, body.Modalidad), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("verdad/salas/{id:long}/responder")]
    public async Task<IActionResult> ResponderVerdad(long id, CancellationToken cancellationToken)
    {
        string? texto = null;
        ArchivoEntrante? archivo = null;
        if (Request.HasFormContentType)
        {
            archivo = await UsuarioHttp.LeerAsync(Request.Form.Files.FirstOrDefault(), cancellationToken);
        }
        else
        {
            var cuerpo = await Request.ReadFromJsonAsync<VerdadTextoBody>(TextoJson, cancellationToken);
            texto = cuerpo?.Texto;
        }

        return Ok(ApiResponse.Ok(await _mediator.Send(new ResponderVerdadCommand(UsuarioHttp.Id(HttpContext), id, texto, archivo), cancellationToken), correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("verdad/salas/{id:long}/rechazar")]
    public async Task<IActionResult> RechazarVerdad(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new RechazarVerdadCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("verdad/salas/{id:long}/reportar")]
    public async Task<IActionResult> ReportarVerdad(long id, [FromBody] VerdadReporteBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ReportarVerdadCommand(UsuarioHttp.Id(HttpContext), id, body.TurnoId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    private static string Normalizar(string juego) => juego.ToLowerInvariant();
}

public sealed record SalaJuegoBody(string Nombre, string? Modo, long? IdiomaId, long? PaisId, int? Rondas);
public sealed record InvitarSalaBody(long UsuarioId);
public sealed record SalaConfigBody(string? Modo, long? IdiomaId, long? PaisId, int? Rondas);
public sealed record EquipoBody(int Equipo);
public sealed record MobileBody(string Mobile, bool? Coraza);
public sealed record ListoBody(bool Listo);
public sealed record EscenarioBody(string? Mapa, int? SegundosTurno, bool? SsSiempre, string? Modo);
public sealed record RespuestaBody(int Opcion, int Ronda);
public sealed record AdivinarBody(string Texto, int Ronda);
public sealed record ChatJuegoBody(string? Texto);
public sealed record VerdadConfigBody(string[]? Categorias, int? Rondas);
public sealed record VerdadElegirBody(string Modalidad);
public sealed record VerdadTextoBody(string? Texto);
public sealed record VerdadReporteBody(long? TurnoId);

[ApiController]
[Authorize(Policy = AuthorizationPolicies.Staff)]
[Route("api/admin")]
public sealed class AdminApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public AdminApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("salud")]
    [EnableRateLimiting("admin")]
    public async Task<IActionResult> Salud(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new SaludQuery(true), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("reportes")]
    [EnableRateLimiting("admin")]
    public async Task<IActionResult> Reportes([FromQuery] string? estado, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarReportesQuery(estado), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("reportes/{id:long}")]
    [EnableRateLimiting("admin")]
    public async Task<IActionResult> Reporte(long id, CancellationToken cancellationToken)
    {
        var lista = await _mediator.Send(new ListarReportesQuery(null), cancellationToken);
        var reporte = lista.Data.FirstOrDefault(r => r.Id == id);
        return Ok(ApiResponse.Ok(new { reporte }, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("reportes/{id:long}")]
    [EnableRateLimiting("admin")]
    public async Task<IActionResult> Resolver(long id, [FromBody] ResolverBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { reporte = await _mediator.Send(new ResolverReporteCommand(UsuarioHttp.Id(HttpContext), id, body.Estado, body.Notas), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("corte/sanctum")]
    [EnableRateLimiting("admin")]
    public async Task<IActionResult> Cortar(CancellationToken cancellationToken)
    {
        var filas = await _mediator.Send(new InvalidarSanctumCommand(), cancellationToken);
        return Ok(ApiResponse.Ok(new { tokens_eliminados = filas }, "Los tokens de Sanctum quedaron invalidados.", HttpContext.GetCorrelationId()));
    }
}

public sealed record ResolverBody(string Estado, string? Notas);
