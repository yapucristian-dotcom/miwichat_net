using MiwiChat.Application.Common.Errors;

namespace MiwiChat.Application.Common.Exceptions;

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string code = ErrorCodes.Conflict)
        : base(message, code)
    {
    }
}
