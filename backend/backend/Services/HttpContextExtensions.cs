namespace backend.Services;

public static class HttpContextExtensions
{
    public static string GetClientIp(this HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
