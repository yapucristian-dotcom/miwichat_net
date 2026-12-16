using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using MiwiChat.API.Extensions;
using MiwiChat.API.Hosted;
using MiwiChat.API.Hubs;
using MiwiChat.API.Middleware;
using MiwiChat.Application;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Responses;
using MiwiChat.Infrastructure;
using MiwiChat.Infrastructure.Postgres;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration.AddJsonFile(
        $"appsettings.{builder.Environment.EnvironmentName}.local.json",
        optional: true,
        reloadOnChange: true);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "MiwiChat.API"));

    builder.WebHost.ConfigureKestrel(opciones => opciones.Limits.MaxRequestBodySize = 60 * 1024 * 1024);
    builder.Services.Configure<FormOptions>(opciones => opciones.MultipartBodyLengthLimit = 60 * 1024 * 1024);
    builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
    {
        opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        opciones.KnownIPNetworks.Clear();
        opciones.KnownProxies.Clear();
        opciones.KnownProxies.Add(IPAddress.Loopback);
        opciones.KnownProxies.Add(IPAddress.IPv6Loopback);
    });
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddSingleton<IEmisorTiempoReal, EmisorSignalR>();
    builder.Services.AddApiAuthentication(builder.Configuration, builder.Environment);
    builder.Services.AddApiCors(builder.Configuration);
    builder.Services.AddApiSwagger();
    builder.Services.AddApiRateLimiting();
    builder.Services.AddSignalR().AddJsonProtocol(opciones =>
    {
        opciones.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        opciones.PayloadSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    });

    if (!builder.Environment.IsEnvironment("Testing"))
    {
        builder.Services.AddHostedService<RelojJuegos>();
        builder.Services.AddHostedService<BackupPostgres>();
    }

    builder.Services.AddControllers()
        .AddJsonOptions(opciones =>
        {
            opciones.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            opciones.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
        })
        .ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value is { Errors.Count: > 0 })
                    .SelectMany(entry => entry.Value!.Errors.Select(error => new ApiError
                    {
                        Field = ToCamelCase(entry.Key),
                        Message = string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? "El valor no es válido."
                            : error.ErrorMessage
                    }))
                    .ToArray();

                var correlationId = context.HttpContext.GetCorrelationId();
                return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(
                    ApiResponse.Fail("Se encontraron errores de validación", ErrorCodes.ValidationError, errors, correlationId));
            };
        });

    var app = builder.Build();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        using var alcance = app.Services.CreateScope();
        await alcance.ServiceProvider.GetRequiredService<EsquemaInicial>().AplicarAsync(CancellationToken.None);
    }

    var medios = Path.Combine(app.Environment.ContentRootPath, app.Configuration["Medios:Directorio"] ?? "medios");
    Directory.CreateDirectory(medios);

    app.UseForwardedHeaders();
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("CorrelationId", httpContext.GetCorrelationId());
            diagnosticContext.Set("UserId", httpContext.GetUserId());
            diagnosticContext.Set("RequestPath", httpContext.Request.Path.Value);
            diagnosticContext.Set("StatusCode", httpContext.Response.StatusCode);
        };

        options.GetLevel = (httpContext, _, exception) =>
        {
            if (exception is not null || httpContext.Response.StatusCode >= 500)
            {
                return LogEventLevel.Error;
            }

            if (httpContext.Response.StatusCode >= 400 || !app.Environment.IsDevelopment())
            {
                return LogEventLevel.Warning;
            }

            return LogEventLevel.Information;
        };
    });
    app.UseMiddleware<ExceptionHandlingMiddleware>();

    app.UseApiSwagger();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        app.UseHttpsRedirection();
    }
    app.UseCors(CorsExtensions.PolicyName);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(medios),
        RequestPath = app.Configuration["Medios:UrlBase"] ?? "/medios",
        OnPrepareResponse = contexto => contexto.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
    });
    var legadoConfig = app.Configuration["Medios:LegadoDirectorio"];
    if (!string.IsNullOrWhiteSpace(legadoConfig))
    {
        var legado = Path.IsPathRooted(legadoConfig)
            ? legadoConfig
            : Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, legadoConfig));
        if (Directory.Exists(legado))
        {
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(legado),
                RequestPath = app.Configuration["Medios:LegadoRuta"] ?? "/storage/medios",
                OnPrepareResponse = contexto => contexto.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
            });
        }
    }
    app.UseAuthentication();
    app.UseRateLimiter();
    app.UseMiddleware<CuentaActivaMiddleware>();
    app.UseAuthorization();
    app.MapControllers();
    app.MapHub<ChatHub>("/hubs/chat");
    app.MapHub<JuegosHub>("/hubs/juegos");

    app.Run();
}
catch (Exception exception)
{
    Log.Fatal(exception, "La API no pudo iniciar.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static string ToCamelCase(string value)
{
    if (string.IsNullOrEmpty(value) || char.IsLower(value[0]))
    {
        return value;
    }

    return char.ToLowerInvariant(value[0]) + value[1..];
}

public partial class Program;
