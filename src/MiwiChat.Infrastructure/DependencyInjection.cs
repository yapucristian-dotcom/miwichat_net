using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MiwiChat.Application.Abstractions;
using MiwiChat.Infrastructure.Archivos;
using MiwiChat.Infrastructure.Auth;
using MiwiChat.Infrastructure.Correo;
using MiwiChat.Infrastructure.Postgres;
using MiwiChat.Infrastructure.Push;
using MiwiChat.Infrastructure.Redis;
using MiwiChat.Infrastructure.Social;
using StackExchange.Redis;

namespace MiwiChat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

        services
            .AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString), "Database:ConnectionString es obligatorio.")
            .Validate(options => options.CommandTimeoutSeconds > 0, "Database:CommandTimeoutSeconds debe ser mayor que cero.")
            .ValidateOnStart();

        services
            .AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName));

        services
            .AddOptions<MediosOptions>()
            .Bind(configuration.GetSection(MediosOptions.SectionName));

        services
            .AddOptions<AuthInfraOptions>()
            .Bind(configuration.GetSection(AuthInfraOptions.SectionName));

        services.AddSingleton<IConnectionMultiplexer>(sp =>
            RedisRegistro.Conectar(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisOptions>>().Value.ConnectionString));
        services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
        services.AddSingleton<IPresencia, PresenciaRedis>();
        services.AddSingleton<IEstadoPartida, EstadoPartidaRedis>();
        services.AddSingleton<IHashContrasena, HashBcrypt>();
        services.AddSingleton<IEmisorTokens, EmisorJwt>();
        services.AddSingleton<IAlmacenArchivos, AlmacenLocal>();
        services.AddSingleton<IEmisorCorreo, CorreoLog>();
        services.AddHttpClient<IEmisorPush, FcmCliente>();
        services.AddHttpClient<IVerificadorIdentidad, VerificadorGoogleApple>();
        services.AddSingleton<ITraductor, TraductorCopia>();

        services.AddScoped<ICuentaRepositorio, CuentaRepositorio>();
        services.AddScoped<ICatalogoRepositorio, CatalogoRepositorio>();
        services.AddScoped<IPerfilRepositorio, PerfilRepositorio>();
        services.AddScoped<IChatRepositorio, ChatRepositorio>();
        services.AddScoped<ISocialRepositorio, SocialRepositorio>();
        services.AddScoped<IMapaRepositorio, MapaRepositorio>();
        services.AddScoped<INotificacionRepositorio, NotificacionRepositorio>();
        services.AddScoped<ISalaRepositorio, SalaRepositorio>();
        services.AddScoped<IJuegoRepositorio, JuegoRepositorio>();
        services.AddScoped<IVerdadRepositorio, VerdadRepositorio>();
        services.AddScoped<EsquemaInicial>();

        return services;
    }
}
