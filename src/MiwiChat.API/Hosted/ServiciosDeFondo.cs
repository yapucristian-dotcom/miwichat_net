using MediatR;
using MiwiChat.Application.Features.Juegos;

namespace MiwiChat.API.Hosted;

public sealed class RelojJuegos : BackgroundService
{
    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<RelojJuegos> _logger;

    public RelojJuegos(IServiceScopeFactory alcances, ILogger<RelojJuegos> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var reloj = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        while (await reloj.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var alcance = _alcances.CreateScope();
                await alcance.ServiceProvider.GetRequiredService<IMediator>().Send(new AvanzarJuegosCommand(), stoppingToken);
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                _logger.LogDebug(excepcion, "El reloj de juegos no pudo avanzar una sala.");
            }
        }
    }
}

public sealed class BackupPostgres : BackgroundService
{
    private readonly IConfiguration _configuracion;
    private readonly ILogger<BackupPostgres> _logger;

    public BackupPostgres(IConfiguration configuracion, ILogger<BackupPostgres> logger)
    {
        _configuracion = configuracion;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var directorio = _configuracion["Backup:Directorio"] ?? Path.Combine(AppContext.BaseDirectory, "backups");
        Directory.CreateDirectory(directorio);

        while (!stoppingToken.IsCancellationRequested)
        {
            var espera = HastaLas(3, 15);
            await Task.Delay(espera, stoppingToken);
            try
            {
                await DumpAsync(directorio, stoppingToken);
                Conservar(directorio, 7);
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                _logger.LogWarning(excepcion, "No se pudo crear el respaldo de Postgres.");
            }
        }
    }

    private async Task DumpAsync(string directorio, CancellationToken cancellationToken)
    {
        var cadena = _configuracion.GetConnectionString("Postgres")
            ?? _configuracion["Database:ConnectionString"]
            ?? string.Empty;
        var destino = Path.Combine(directorio, $"miwichat-{DateTime.UtcNow:yyyyMMdd-HHmmss}.sql");
        var proceso = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "pg_dump",
                Arguments = $"--dbname=\"{cadena}\" --file=\"{destino}\" --no-owner",
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        proceso.Start();
        var error = await proceso.StandardError.ReadToEndAsync(cancellationToken);
        await proceso.WaitForExitAsync(cancellationToken);
        if (proceso.ExitCode != 0)
        {
            _logger.LogWarning("pg_dump terminó con código {Codigo}: {Error}", proceso.ExitCode, error);
        }
    }

    private static void Conservar(string directorio, int cantidad)
    {
        foreach (var viejo in Directory.GetFiles(directorio, "miwichat-*.sql").OrderByDescending(File.GetCreationTimeUtc).Skip(cantidad))
        {
            File.Delete(viejo);
        }
    }

    private static TimeSpan HastaLas(int hora, int minuto)
    {
        var ahora = DateTime.Now;
        var proximo = new DateTime(ahora.Year, ahora.Month, ahora.Day, hora, minuto, 0);
        if (proximo <= ahora) proximo = proximo.AddDays(1);
        return proximo - ahora;
    }
}
