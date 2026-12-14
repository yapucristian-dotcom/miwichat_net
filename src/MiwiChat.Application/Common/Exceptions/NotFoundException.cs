using MiwiChat.Application.Common.Errors;

namespace MiwiChat.Application.Common.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, string code = ErrorCodes.NotFound)
        : base(message, code)
    {
    }
}
