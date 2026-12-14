using System.Security.Claims;
using System.Text.Json;
using MiwiChat.API.Extensions;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Responses;

namespace MiwiChat.API.Middleware;

public sealed class CuentaActivaMiddleware
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly RequestDelegate _next;

    public CuentaActivaMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, ICuentaRepositorio cuentas)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var raw = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
            if (!long.TryParse(raw, out var id))
            {
                await Rechazar(context);
                return;
            }

            var estado = await cuentas.EstadoAsync(id, context.RequestAborted);
            if (!string.Equals(estado, "activo", StringComparison.OrdinalIgnoreCase))
            {
                await Rechazar(context);
                return;
            }
        }

        await _next(context);
    }

    private static async Task Rechazar(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        var cuerpo = ApiResponse.Fail("La cuenta no está activa.", ErrorCodes.Forbidden, correlationId: context.GetCorrelationId());
        await context.Response.WriteAsync(JsonSerializer.Serialize(cuerpo, Json));
    }
}
