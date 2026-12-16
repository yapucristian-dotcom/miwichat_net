namespace MiwiChat.Application.Common.Errors;

public static class ErrorCodes
{
    public const string Ok = "OK";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string Internal = "INTERNAL";
    public const string InfraUnavailable = "INFRA_UNAVAILABLE";
    public const string ArchivoInvalido = "ARCHIVO_INVALIDO";

    public static class Usuarios
    {
        public const string NotFound = "USR_NOT_FOUND";
    }
}
