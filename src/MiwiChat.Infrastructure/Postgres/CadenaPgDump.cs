using Npgsql;

namespace MiwiChat.Infrastructure.Postgres;

public sealed record DestinoPgDump(string Host, int Puerto, string BaseDatos, string Usuario, string Contrasena);

public static class CadenaPgDump
{
    public static DestinoPgDump Leer(string cadena)
    {
        var builder = new NpgsqlConnectionStringBuilder(cadena);
        return new DestinoPgDump(
            builder.Host ?? "localhost",
            builder.Port,
            builder.Database ?? "",
            builder.Username ?? "",
            builder.Password ?? "");
    }
}
