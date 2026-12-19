namespace Hrms.Services.Implementation.Ems;

public sealed class EmsBridgeDisabledException : Exception
{
    public const string DefaultMessage = "EMS Master integration is disabled.";

    public EmsBridgeDisabledException()
        : base(DefaultMessage)
    {
    }
}

public sealed class EmsBridgeAccessException(string message) : Exception(message);

public sealed class EmsMasterHttpException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}