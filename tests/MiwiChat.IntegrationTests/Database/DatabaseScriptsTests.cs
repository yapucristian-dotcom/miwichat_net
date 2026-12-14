using Npgsql;

namespace MiwiChat.IntegrationTests.Database;

[Collection("postgres")]
public sealed class DatabaseScriptsTests
{
    private readonly PostgresFixture _fixture;

    public DatabaseScriptsTests(PostgresFixture fixture) => _fixture = fixture;

    [SkippableFact]
    public async Task Scripts_CreanPaisesYElDisparadorDePerfil()
    {
        Skip.IfNot(_fixture.IsAvailable, _fixture.SkipReason ?? "Docker no está disponible.");

        var connectionString = _fixture.Container!.GetConnectionString();
        await DatabaseScriptRunner.ApplyAsync(connectionString);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var paises = new NpgsqlCommand("SELECT COUNT(*) FROM paises;", connection);
        var cantidad = (long)(await paises.ExecuteScalarAsync())!;
        Assert.True(cantidad >= 1);

        await using var crear = new NpgsqlCommand(
            """
            INSERT INTO usuarios (nombre_usuario, correo_electronico, contrasena, proveedor_autenticacion, rol, estado)
            VALUES ('usuario_test', 'test@miwichat.local', 'hash', 'local', 'usuario', 'activo')
            RETURNING id;
            """,
            connection);
        var id = (long)(await crear.ExecuteScalarAsync())!;

        await using var perfil = new NpgsqlCommand("SELECT nombre_mostrar FROM perfiles_usuario WHERE usuario_id = @id;", connection);
        perfil.Parameters.AddWithValue("id", id);
        var nombre = (string?)await perfil.ExecuteScalarAsync();
        Assert.Equal("usuario_test", nombre);
    }
}
