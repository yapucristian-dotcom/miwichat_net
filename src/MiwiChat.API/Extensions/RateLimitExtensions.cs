using System.Security.Claims;
using System.Threading.RateLimiting;

namespace MiwiChat.API.Extensions;

public static class RateLimitExtensions
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            void Fija(string nombre, int permitidos, int segundos)
            {
                options.AddPolicy(nombre, http => RateLimitPartition.GetFixedWindowLimiter(
                    Clave(http),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitidos,
                        Window = TimeSpan.FromSeconds(segundos),
                        QueueLimit = 0
                    }));
            }

            Fija("admin", 60, 60);
            Fija("auth-login", 5, 60);
            Fija("auth-registro", 5, 60);
            Fija("auth-recuperar", 3, 60);
            Fija("auth-otp", 10, 60);
            Fija("auth-google", 10, 60);
            Fija("descubrir", 60, 60);
            Fija("presencia", 60, 60);
            Fija("chat", 60, 60);
            Fija("mapa", 60, 60);
            Fija("notificaciones", 60, 60);
            Fija("chat-enviar", 30, 60);
            Fija("amistad", 30, 60);
            Fija("matching", 30, 60);
            Fija("bloquear", 20, 60);
            Fija("reportar", 5, 60);
            Fija("salas", 40, 60);
            Fija("crazycat", 40, 60);
            Fija("relampago", 40, 60);
            Fija("dibujo", 40, 60);
            Fija("crazycat-accion", 600, 60);
            Fija("crazycat-estado", 900, 60);
            Fija("crazycat-sync", 900, 60);
            Fija("rabbit-accion", 600, 60);
            Fija("rabbit-estado", 900, 60);
            Fija("rabbit-sync", 900, 60);
            Fija("crazycat-audio", 20, 60);
            Fija("relampago-audio", 20, 60);
            Fija("dibujo-audio", 20, 60);
            Fija("relampago-sync", 180, 60);
            Fija("dibujo-sync", 180, 60);
            Fija("dibujo-trazo", 600, 60);
            Fija("traduccion", 30, 60);

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                var ruta = http.Request.Path.Value ?? string.Empty;
                if (ruta.StartsWith("/api/juegos", StringComparison.OrdinalIgnoreCase)
                    || ruta.StartsWith("/hubs", StringComparison.OrdinalIgnoreCase))
                {
                    return RateLimitPartition.GetNoLimiter("juegos");
                }

                var autenticado = http.User.Identity?.IsAuthenticated == true;
                return RateLimitPartition.GetFixedWindowLimiter(
                    Clave(http),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = autenticado ? 120 : 60,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
            });
        });

        return services;
    }

    private static string Clave(HttpContext http)
    {
        var usuario = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(usuario))
        {
            return "usuario:" + usuario;
        }

        var cloudflare = http.Request.Headers["CF-Connecting-IP"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(cloudflare))
        {
            return "ip:" + cloudflare.Trim();
        }

        return "ip:" + (http.Connection.RemoteIpAddress?.ToString() ?? "anon");
    }
}
