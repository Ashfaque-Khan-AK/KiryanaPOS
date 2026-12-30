namespace KiryanaPOS.Desktop.Services;

public sealed class PosApiException : Exception
{
    public PosApiException(string code, int statusCode, string? detail, Exception? innerException = null)
        : base(detail ?? code, innerException)
    {
        Code = code;
        StatusCode = statusCode;
        Detail = detail;
    }

    public string Code { get; }

    public int StatusCode { get; }

    public string? Detail { get; }
}
