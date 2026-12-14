using System.Security.Claims;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using MiwiChat.API.Authentication;
using MiwiChat.API.Extensions;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Common.Responses;
using MiwiChat.Application.Contratos;
using MiwiChat.Application.Features.Admin;
using MiwiChat.Application.Features.Auth;
using MiwiChat.Application.Features.Catalogo;
using MiwiChat.Application.Features.Chat;
using MiwiChat.Application.Features.Juegos;
using MiwiChat.Application.Features.Mapa;
using MiwiChat.Application.Features.Notificaciones;
using MiwiChat.Application.Features.Perfil;
using MiwiChat.Application.Features.Salas;
using MiwiChat.Application.Features.Social;

namespace MiwiChat.API.Controllers;

internal static class UsuarioHttp
{
    public static long Id(HttpContext http)
    {
        var raw = http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.User.FindFirstValue("sub");
        if (!long.TryParse(raw, out var id))
        {
            throw new AppException("Sesión inválida.", Application.Common.Errors.ErrorCodes.Unauthorized);
        }

        return id;
    }

    public static async Task<ArchivoEntrante?> LeerAsync(IFormFile? archivo, CancellationToken cancellationToken)
    {
        if (archivo is null || archivo.Length == 0) return null;
        await using var stream = archivo.OpenReadStream();
        using var memoria = new MemoryStream();
        await stream.CopyToAsync(memoria, cancellationToken);
        return new ArchivoEntrante { Contenido = memoria.ToArray(), Nombre = archivo.FileName, ContentType = archivo.ContentType };
    }
}

[ApiController]
[Route("api")]
public sealed class AuthApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public AuthApiController(IMediator mediator) => _mediator = mediator;

    [HttpPost("registro")]
    [EnableRateLimiting("auth-registro")]
    public async Task<IActionResult> Registro([FromBody] RegistroBody body, CancellationToken cancellationToken)
    {
        var sesion = await _mediator.Send(new RegistrarCommand(body.NombreUsuario, body.CorreoElectronico, body.Contrasena, body.NombreDispositivo ?? "flutter"), cancellationToken);
        return StatusCode(201, ApiResponse.Ok(sesion, "Cuenta creada correctamente. Revisa tu correo para verificarla.", HttpContext.GetCorrelationId()));
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Login([FromBody] LoginBody body, CancellationToken cancellationToken)
    {
        var sesion = await _mediator.Send(new LoginCommand(body.CorreoElectronico, body.Contrasena, body.NombreDispositivo ?? "flutter"), cancellationToken);
        return Ok(ApiResponse.Ok(sesion, "Sesion iniciada.", HttpContext.GetCorrelationId()));
    }

    [HttpPost("auth/refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new RefreshCommand(body.RefreshToken), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("auth/google")]
    [EnableRateLimiting("auth-google")]
    public Task<IActionResult> Google([FromBody] SocialBody body, CancellationToken cancellationToken) => Social("google", body, cancellationToken);

    [HttpPost("auth/apple")]
    [EnableRateLimiting("auth-google")]
    public Task<IActionResult> Apple([FromBody] SocialBody body, CancellationToken cancellationToken) => Social("apple", body, cancellationToken);

    [HttpPost("recuperar-contrasena")]
    [EnableRateLimiting("auth-recuperar")]
    public async Task<IActionResult> Recuperar([FromBody] CorreoBody body, CancellationToken cancellationToken)
    {
        await _mediator.Send(new RecuperarCommand(body.CorreoElectronico), cancellationToken);
        return Ok(ApiResponse.Ok("Si el correo existe, enviamos un código.", correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("restablecer-contrasena")]
    [EnableRateLimiting("auth-otp")]
    public async Task<IActionResult> Restablecer([FromBody] RestablecerBody body, CancellationToken cancellationToken)
    {
        await _mediator.Send(new RestablecerCommand(body.CorreoElectronico, body.Codigo, body.Contrasena), cancellationToken);
        return Ok(ApiResponse.Ok("Contraseña actualizada.", correlationId: HttpContext.GetCorrelationId()));
    }

    [Authorize(Policy = AuthorizationPolicies.Usuario)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _mediator.Send(new LogoutCommand(UsuarioHttp.Id(HttpContext)), cancellationToken);
        return Ok(ApiResponse.Ok("Sesión cerrada.", correlationId: HttpContext.GetCorrelationId()));
    }

    [Authorize(Policy = AuthorizationPolicies.Usuario)]
    [HttpGet("usuario")]
    public async Task<IActionResult> Usuario(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new UsuarioActualQuery(UsuarioHttp.Id(HttpContext)), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [Authorize(Policy = AuthorizationPolicies.Usuario)]
    [HttpPost("correo/reenviar")]
    [EnableRateLimiting("auth-recuperar")]
    public async Task<IActionResult> Reenviar(CancellationToken cancellationToken)
    {
        await _mediator.Send(new ReenviarCorreoCommand(UsuarioHttp.Id(HttpContext)), cancellationToken);
        return Ok(ApiResponse.Ok("Código reenviado.", correlationId: HttpContext.GetCorrelationId()));
    }

    [Authorize(Policy = AuthorizationPolicies.Usuario)]
    [HttpPost("correo/verificar")]
    [EnableRateLimiting("auth-otp")]
    public async Task<IActionResult> Verificar([FromBody] CodigoBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new VerificarCorreoCommand(UsuarioHttp.Id(HttpContext), body.Codigo), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    private async Task<IActionResult> Social(string proveedor, SocialBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new SocialCommand(proveedor, body.IdToken, body.NombreDispositivo ?? "flutter"), cancellationToken), "Sesion iniciada.", HttpContext.GetCorrelationId()));
}

public sealed record RegistroBody(string NombreUsuario, string CorreoElectronico, string Contrasena, string? NombreDispositivo);
public sealed record LoginBody(string CorreoElectronico, string Contrasena, string? NombreDispositivo);
public sealed record RefreshBody(string RefreshToken);
public sealed record SocialBody(string IdToken, string? NombreDispositivo);
public sealed record CorreoBody(string CorreoElectronico);
public sealed record RestablecerBody(string CorreoElectronico, string Codigo, string Contrasena);
public sealed record CodigoBody(string Codigo);

[ApiController]
[Route("api")]
public sealed class CatalogoApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public CatalogoApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("paises")]
    public async Task<IActionResult> Paises(CancellationToken cancellationToken) => Ok(ApiResponse.Ok(await _mediator.Send(new PaisesQuery(), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("ciudades")]
    public async Task<IActionResult> Ciudades([FromQuery(Name = "pais_id")] long? paisId, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new CiudadesQuery(paisId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("idiomas")]
    public async Task<IActionResult> Idiomas(CancellationToken cancellationToken) => Ok(ApiResponse.Ok(await _mediator.Send(new IdiomasQuery(), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("intereses")]
    public async Task<IActionResult> Intereses(CancellationToken cancellationToken) => Ok(ApiResponse.Ok(await _mediator.Send(new InteresesQuery(), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("estado")]
    public async Task<IActionResult> Estado(CancellationToken cancellationToken)
    {
        var salud = await _mediator.Send(new SaludQuery(false), cancellationToken);
        var codigo = salud.Postgres ? 200 : 503;
        return StatusCode(codigo, ApiResponse.Ok(salud, correlationId: HttpContext.GetCorrelationId()));
    }
}

[ApiController]
[Authorize(Policy = AuthorizationPolicies.Usuario)]
[Route("api")]
public sealed class PerfilApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public PerfilApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("perfil")]
    public async Task<IActionResult> Mostrar(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new UsuarioActualQuery(UsuarioHttp.Id(HttpContext)), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPut("perfil")]
    public async Task<IActionResult> Actualizar([FromBody] PerfilBody body, CancellationToken cancellationToken)
    {
        DateOnly? fecha = DateOnly.TryParse(body.FechaNacimiento, out var parseada) ? parseada : null;
        var usuario = await _mediator.Send(new ActualizarPerfilCommand(UsuarioHttp.Id(HttpContext), body.NombreMostrar, fecha, body.Genero, body.Biografia, body.PaisId, body.CiudadId, body.MostrarEdad, body.MostrarCiudad), cancellationToken);
        return Ok(ApiResponse.Ok(new { usuario }, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("perfil/foto")]
    public async Task<IActionResult> Foto(IFormFile foto, CancellationToken cancellationToken)
    {
        var archivo = await UsuarioHttp.LeerAsync(foto, cancellationToken) ?? throw new ValidationException("foto", "Adjunta una foto.");
        var usuario = await _mediator.Send(new SubirFotoCommand(UsuarioHttp.Id(HttpContext), archivo), cancellationToken);
        return Ok(ApiResponse.Ok(new { usuario }, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPut("perfil/fotos/{foto:long}/principal")]
    public async Task<IActionResult> Principal(long foto, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new FotoPrincipalCommand(UsuarioHttp.Id(HttpContext), foto), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpDelete("perfil/fotos/{foto:long}")]
    public async Task<IActionResult> EliminarFoto(long foto, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new EliminarFotoCommand(UsuarioHttp.Id(HttpContext), foto), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPut("perfil/idiomas")]
    public async Task<IActionResult> Idiomas([FromBody] IdiomasBody body, CancellationToken cancellationToken)
    {
        var idiomas = body.Idiomas.Select(i => new IdiomaEntrada(i.IdiomaId, i.Nivel ?? "intermedio", i.EsPrincipal)).ToArray();
        return Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new SincronizarIdiomasCommand(UsuarioHttp.Id(HttpContext), idiomas), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPut("perfil/intereses")]
    public async Task<IActionResult> Intereses([FromBody] InteresesBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { usuario = await _mediator.Send(new SincronizarInteresesCommand(UsuarioHttp.Id(HttpContext), body.InteresIds), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("preferencias")]
    public async Task<IActionResult> Preferencias(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { preferencias = await _mediator.Send(new VerPreferenciasQuery(UsuarioHttp.Id(HttpContext)), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpPut("preferencias")]
    public async Task<IActionResult> ActualizarPreferencias([FromBody] PreferenciasDto body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { preferencias = await _mediator.Send(new ActualizarPreferenciasCommand(UsuarioHttp.Id(HttpContext), body), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));
}

public sealed record PerfilBody(string? NombreMostrar, string? FechaNacimiento, string? Genero, string? Biografia, long? PaisId, long? CiudadId, bool? MostrarEdad, bool? MostrarCiudad);
public sealed record IdiomasBody(IReadOnlyList<IdiomaBody> Idiomas);
public sealed record IdiomaBody(long IdiomaId, string? Nivel, bool EsPrincipal);
public sealed record InteresesBody(IReadOnlyList<long> InteresIds);

[ApiController]
[Authorize(Policy = AuthorizationPolicies.Usuario)]
[Route("api")]
public sealed class ChatApiController : ControllerBase
{
    private readonly IMediator _mediator;
    public ChatApiController(IMediator mediator) => _mediator = mediator;

    [HttpGet("conversaciones")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new ListarConversacionesQuery(UsuarioHttp.Id(HttpContext)), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("conversaciones")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Abrir([FromBody] AbrirChatBody body, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { conversacion = await _mediator.Send(new AbrirConversacionCommand(UsuarioHttp.Id(HttpContext), body.UsuarioId), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("conversaciones/{id:long}")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Ver(long id, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(new { conversacion = await _mediator.Send(new VerConversacionQuery(UsuarioHttp.Id(HttpContext), id), cancellationToken) }, correlationId: HttpContext.GetCorrelationId()));

    [HttpGet("conversaciones/{id:long}/mensajes")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Mensajes(long id, [FromQuery(Name = "antes_id")] long? antesId, CancellationToken cancellationToken) =>
        Ok(ApiResponse.Ok(await _mediator.Send(new MensajesQuery(UsuarioHttp.Id(HttpContext), id, antesId), cancellationToken), correlationId: HttpContext.GetCorrelationId()));

    [HttpPost("conversaciones/{id:long}/mensajes")]
    [EnableRateLimiting("chat-enviar")]
    public async Task<IActionResult> Enviar(long id, CancellationToken cancellationToken)
    {
        string? contenido = Request.HasFormContentType ? Request.Form["contenido"].ToString() : null;
        long? responde = null;
        IFormFile? archivo = Request.HasFormContentType ? Request.Form.Files.GetFile("archivo") : null;
        if (!Request.HasFormContentType && Request.ContentLength > 0)
        {
            var json = await JsonSerializer.DeserializeAsync<EnviarJson>(Request.Body, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                PropertyNameCaseInsensitive = true
            }, cancellationToken);
            contenido = json?.Contenido;
            responde = json?.MensajeRespondeId;
        }

        var adjunto = await UsuarioHttp.LeerAsync(archivo, cancellationToken);
        var envio = await _mediator.Send(new EnviarMensajeCommand(UsuarioHttp.Id(HttpContext), id, contenido, adjunto, responde), cancellationToken);
        return StatusCode(201, ApiResponse.Ok(envio, "Mensaje enviado.", HttpContext.GetCorrelationId()));
    }

    [HttpPost("mensajes/{id:long}/leido")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Leido(long id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new MarcarLeidoCommand(UsuarioHttp.Id(HttpContext), id), cancellationToken);
        return Ok(ApiResponse.Ok(correlationId: HttpContext.GetCorrelationId()));
    }

    [HttpPost("mensajes/{id:long}/traducir")]
    [EnableRateLimiting("traduccion")]
    public async Task<IActionResult> Traducir(long id, [FromBody] TraducirBody body, CancellationToken cancellationToken)
    {
        var traduccion = await _mediator.Send(new TraducirMensajeCommand(UsuarioHttp.Id(HttpContext), id, body.IdiomaId), cancellationToken);
        return Ok(ApiResponse.Ok(new { traduccion }, correlationId: HttpContext.GetCorrelationId()));
    }
}

public sealed record AbrirChatBody(long UsuarioId);
public sealed record EnviarJson(string? Contenido, long? MensajeRespondeId);
public sealed record TraducirBody(long IdiomaId);
