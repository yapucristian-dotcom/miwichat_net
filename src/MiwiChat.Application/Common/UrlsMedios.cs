namespace MiwiChat.Application.Common;

public static class UrlsMedios
{
    public static string? ReescribirLegado(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return url;
        }

        return url.Replace("/storage/medios/", "/medios/", StringComparison.OrdinalIgnoreCase);
    }
}
