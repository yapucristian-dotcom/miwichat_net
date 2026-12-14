namespace MiwiChat.Infrastructure.Postgres {

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public string Provider { get; set; } = "Postgres";

    public string ConnectionString { get; set; } = string.Empty;

    public int CommandTimeoutSeconds { get; set; } = 30;

    public bool ApplySchema { get; set; }
}

}
namespace MiwiChat.Infrastructure.Redis {

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string ConnectionString { get; set; } = "127.0.0.1:6379,abortConnect=false";
}

}
namespace MiwiChat.Infrastructure.Archivos {

public sealed class MediosOptions
{
    public const string SectionName = "Medios";

    public string Directorio { get; set; } = "medios";

    public string UrlBase { get; set; } = "/medios";

    /// <summary>Origen público, sin barra final. Las notas de voz se guardan con URL absoluta para que el teléfono pueda reproducirlas.</summary>
    public string UrlPublica { get; set; } = "";
}

}
namespace MiwiChat.Infrastructure.Auth {

public sealed class AuthInfraOptions
{
    public const string SectionName = "Auth";

    public int AccessMinutos { get; set; } = 60;

    public int RefreshDias { get; set; } = 30;

    public string? GoogleClientId { get; set; }

    public string? GoogleClientIdAndroid { get; set; }

    public string? GoogleClientIdIos { get; set; }

    public string? AppleClientId { get; set; }

    public string? FcmServerKey { get; set; }

    public string? TraduccionUrl { get; set; }

    public string? TraduccionToken { get; set; }
}
}
