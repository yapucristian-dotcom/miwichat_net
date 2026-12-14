using MiwiChat.Application.Common.Errors;

namespace MiwiChat.Application.Common.Exceptions;

public sealed class InfrastructureException : AppException
{
    public InfrastructureException(
        string message,
        string code = ErrorCodes.InfraUnavailable,
        Exception? innerException = null)
        : base(message, code, innerException: innerException)
    {
    }
}
