using System.ComponentModel;
using MediatR;
using MiwiChat.Application.Features.Juegos;
using MiwiChat.Infrastructure.Postgres;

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
    private bool _sinPgDump;

    public BackupPostgres(IConfiguration configuracion, ILogger<BackupPostgres> logger)
    {
        _configuracion = configuracion;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.Equals(_configuracion["Backup:Habilitado"], "false", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Los respaldos automáticos están desactivados.");
            return;
        }

        var directorio = _configuracion["Backup:Directorio"] ?? Path.Combine(AppContext.BaseDirectory, "backups");
        Directory.CreateDirectory(directorio);

        while (!stoppingToken.IsCancellationRequested && !_sinPgDump)
        {
            var espera = HastaLas(3, 15);
            await Task.Delay(espera, stoppingToken);
            try
            {
                if (await DumpAsync(directorio, stoppingToken))
                {
                    Conservar(directorio, 7);
                }
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                _logger.LogWarning(excepcion, "No se pudo crear el respaldo de Postgres.");
            }
        }
    }

    private async Task<bool> DumpAsync(string directorio, CancellationToken cancellationToken)
    {
        var cadena = _configuracion.GetConnectionString("Postgres")
            ?? _configuracion["Database:ConnectionString"]
            ?? string.Empty;
        var datos = CadenaPgDump.Leer(cadena);
        var destino = Path.Combine(directorio, $"miwichat-{DateTime.UtcNow:yyyyMMdd-HHmmss}.sql");
        var proceso = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "pg_dump",
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        proceso.StartInfo.ArgumentList.Add("--host");
        proceso.StartInfo.ArgumentList.Add(datos.Host);
        proceso.StartInfo.ArgumentList.Add("--port");
        proceso.StartInfo.ArgumentList.Add(datos.Puerto.ToString());
        proceso.StartInfo.ArgumentList.Add("--dbname");
        proceso.StartInfo.ArgumentList.Add(datos.BaseDatos);
        proceso.StartInfo.ArgumentList.Add("--username");
        proceso.StartInfo.ArgumentList.Add(datos.Usuario);
        proceso.StartInfo.ArgumentList.Add("--file");
        proceso.StartInfo.ArgumentList.Add(destino);
        proceso.StartInfo.ArgumentList.Add("--no-owner");
        if (!string.IsNullOrEmpty(datos.Contrasena))
        {
            proceso.StartInfo.Environment["PGPASSWORD"] = datos.Contrasena;
        }

        try
        {
            proceso.Start();
        }
        catch (Win32Exception)
        {
            _sinPgDump = true;
            _logger.LogWarning("pg_dump no está instalado. Los respaldos automáticos quedan desactivados.");
            return false;
        }

        var error = await proceso.StandardError.ReadToEndAsync(cancellationToken);
        await proceso.WaitForExitAsync(cancellationToken);
        if (proceso.ExitCode != 0)
        {
            _logger.LogWarning("pg_dump terminó con código {Codigo}: {Error}", proceso.ExitCode, error);
            return false;
        }

        return true;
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
