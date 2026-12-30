namespace KiryanaPOS.Application.Common;

/// <summary>
/// A controlled business-rule failure. The API maps <see cref="Code"/> to a stable machine
/// code so clients can localize the message, while <see cref="Exception.Message"/> remains
/// useful for logs and English diagnostics.
/// </summary>
public sealed class AppException : Exception
{
    public AppException(string code, string message, int statusCode = 400)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string Code { get; }

    public int StatusCode { get; }

    public static AppException Validation(string code, string message) => new(code, message, 400);

    public static AppException NotFound(string message) => new("not_found", message, 404);

    public static AppException Conflict(string code, string message) => new(code, message, 409);
}
