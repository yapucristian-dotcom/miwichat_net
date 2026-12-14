using Npgsql;

namespace MiwiChat.Infrastructure.Postgres;

public interface IDbConnectionFactory
{
    Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken);
}

public sealed class NpgsqlConnectionFactory : IDbConnectionFactory
{
    private readonly NpgsqlDataSource _fuente;

    public NpgsqlConnectionFactory(Microsoft.Extensions.Options.IOptions<DatabaseOptions> options)
    {
        var builder = new NpgsqlDataSourceBuilder(options.Value.ConnectionString);
        builder.ConnectionStringBuilder.Timeout = options.Value.CommandTimeoutSeconds;
        _fuente = builder.Build();
    }

    public async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var conexion = await _fuente.OpenConnectionAsync(cancellationToken);
        return conexion;
    }
}
