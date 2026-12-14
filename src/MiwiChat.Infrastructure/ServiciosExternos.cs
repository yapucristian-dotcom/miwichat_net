using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Infrastructure.Correo {

public sealed class CorreoLog : IEmisorCorreo
{
    private readonly ILogger<CorreoLog> _logger;
    public CorreoLog(ILogger<CorreoLog> logger) => _logger = logger;

    public Task EnviarCodigoAsync(string correo, string proposito, string codigo, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Codigo {Proposito} para {Correo}: {Codigo}", proposito, correo, codigo);
        return Task.CompletedTask;
    }
}

}
namespace MiwiChat.Infrastructure.Push {

public sealed class FcmCliente : IEmisorPush
{
    private readonly HttpClient _http;
    private readonly Auth.AuthInfraOptions _opciones;
    private readonly INotificacionRepositorio _notificaciones;
    private readonly ILogger<FcmCliente> _logger;

    public FcmCliente(HttpClient http, Microsoft.Extensions.Options.IOptions<Auth.AuthInfraOptions> opciones, INotificacionRepositorio notificaciones, ILogger<FcmCliente> logger)
    {
        _http = http;
        _opciones = opciones.Value;
        _notificaciones = notificaciones;
        _logger = logger;
    }

    public async Task EnviarAsync(long usuarioId, string titulo, string cuerpo, IReadOnlyDictionary<string, string> datos, CancellationToken cancellationToken)
    {
        var tokens = await _notificaciones.TokensAsync(usuarioId, cancellationToken);
        if (string.IsNullOrWhiteSpace(_opciones.FcmServerKey) || tokens.Count == 0)
        {
            return;
        }

        foreach (var token in tokens)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://fcm.googleapis.com/fcm/send");
            request.Headers.TryAddWithoutValidation("Authorization", "key=" + _opciones.FcmServerKey.Trim());
            request.Content = new StringContent(JsonSerializer.Serialize(new
            {
                to = token,
                notification = new { title = titulo, body = cuerpo },
                data = datos
            }), System.Text.Encoding.UTF8, "application/json");
            try
            {
                await _http.SendAsync(request, cancellationToken);
            }
            catch (Exception excepcion)
            {
                _logger.LogWarning(excepcion, "Fallo al enviar push FCM.");
            }
        }
    }
}

}
namespace MiwiChat.Infrastructure.Social {

public sealed class VerificadorGoogleApple : IVerificadorIdentidad
{
    private readonly HttpClient _http;
    private readonly Auth.AuthInfraOptions _opciones;

    public VerificadorGoogleApple(HttpClient http, Microsoft.Extensions.Options.IOptions<Auth.AuthInfraOptions> opciones)
    {
        _http = http;
        _opciones = opciones.Value;
    }

    public async Task<PerfilIdentidad> GoogleAsync(string idToken, CancellationToken cancellationToken)
    {
        using var respuesta = await _http.GetAsync($"https://oauth2.googleapis.com/tokeninfo?id_token={Uri.EscapeDataString(idToken)}", cancellationToken);
        if (!respuesta.IsSuccessStatusCode) throw new AppException("El token de Google no es válido.", MiwiChat.Application.Common.Errors.ErrorCodes.Unauthorized);
        var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var aud = json.RootElement.GetProperty("aud").GetString() ?? "";
        var permitidos = new[] { _opciones.GoogleClientId, _opciones.GoogleClientIdAndroid, _opciones.GoogleClientIdIos }
            .Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
        if (permitidos.Length > 0 && !permitidos.Contains(aud))
        {
            throw new AppException("El token de Google no corresponde a esta app.", MiwiChat.Application.Common.Errors.ErrorCodes.Unauthorized);
        }

        return new PerfilIdentidad
        {
            Proveedor = "google",
            Identificador = json.RootElement.GetProperty("sub").GetString() ?? "",
            Correo = (json.RootElement.GetProperty("email").GetString() ?? "").ToLowerInvariant(),
            Nombre = json.RootElement.TryGetProperty("name", out var nombre) ? nombre.GetString() : null
        };
    }

    public async Task<PerfilIdentidad> AppleAsync(string idToken, CancellationToken cancellationToken)
    {
        var partes = idToken.Split('.');
        if (partes.Length < 2) throw new AppException("El token de Apple no es válido.", MiwiChat.Application.Common.Errors.ErrorCodes.Unauthorized);
        var cuerpo = partes[1].Replace('-', '+').Replace('_', '/');
        cuerpo = cuerpo.PadRight(cuerpo.Length + (4 - cuerpo.Length % 4) % 4, '=');
        var json = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cuerpo)));
        var iss = json.RootElement.GetProperty("iss").GetString();
        if (iss != "https://appleid.apple.com") throw new AppException("El token de Apple no es válido.", MiwiChat.Application.Common.Errors.ErrorCodes.Unauthorized);
        return new PerfilIdentidad
        {
            Proveedor = "apple",
            Identificador = json.RootElement.GetProperty("sub").GetString() ?? "",
            Correo = (json.RootElement.TryGetProperty("email", out var correo) ? correo.GetString() : null)?.ToLowerInvariant() ?? "",
            Nombre = null
        };
    }
}

}
namespace MiwiChat.Infrastructure.Postgres {

public sealed class TraductorCopia : ITraductor
{
    public Task<string> TraducirAsync(string texto, string idiomaCodigo, CancellationToken cancellationToken) =>
        Task.FromResult($"[{idiomaCodigo}] {texto}");
}

public sealed class EsquemaInicial
{
    private readonly IDbConnectionFactory _db;
    private readonly DatabaseOptions _opciones;
    private readonly Microsoft.Extensions.Hosting.IHostEnvironment _entorno;

    public EsquemaInicial(IDbConnectionFactory db, Microsoft.Extensions.Options.IOptions<DatabaseOptions> opciones, Microsoft.Extensions.Hosting.IHostEnvironment entorno)
    {
        _db = db;
        _opciones = opciones.Value;
        _entorno = entorno;
    }

    public async Task AplicarAsync(CancellationToken cancellationToken)
    {
        if (!_opciones.ApplySchema) return;
        var raiz = BuscarRaiz();
        await EjecutarAsync(Path.Combine(raiz, "schema.sql"), cancellationToken);
        var semilla = Path.Combine(raiz, "seed.sql");
        if (File.Exists(semilla)) await EjecutarAsync(semilla, cancellationToken);
    }

    private async Task EjecutarAsync(string ruta, CancellationToken cancellationToken)
    {
        var sql = await File.ReadAllTextAsync(ruta, cancellationToken);
        await using var cn = await _db.OpenAsync(cancellationToken);
        await using var comando = new Npgsql.NpgsqlCommand(sql, cn);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private string BuscarRaiz()
    {
        var candidatos = new[]
        {
            Path.Combine(_entorno.ContentRootPath, "database"),
            Path.GetFullPath(Path.Combine(_entorno.ContentRootPath, "..", "..", "database")),
            Path.Combine(AppContext.BaseDirectory, "database")
        };
        return candidatos.FirstOrDefault(Directory.Exists) ?? candidatos[0];
    }
}
}
