namespace MiwiChat.API.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string? Authority { get; set; }

    public string Issuer { get; set; } = "MiwiChat";

    public string Audience { get; set; } = "MiwiChat.API";

    public bool RequireHttpsMetadata { get; set; } = true;

    public string? SigningKey { get; set; }
}
