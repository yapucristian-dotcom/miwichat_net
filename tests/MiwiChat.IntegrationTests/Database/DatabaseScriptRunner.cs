using Npgsql;

namespace MiwiChat.IntegrationTests.Database;

internal static class DatabaseScriptRunner
{
    public static async Task ApplyAsync(string connectionString)
    {
        var databaseDirectory = Path.Combine(AppContext.BaseDirectory, "database");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        foreach (var archivo in new[] { "schema.sql", "seed.sql" })
        {
            var path = Path.Combine(databaseDirectory, archivo);
            var sql = await File.ReadAllTextAsync(path);
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
