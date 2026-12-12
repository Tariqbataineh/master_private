namespace Wusool.Web.Configuration;

internal static class ApiProblems
{
    public static string Code(int status) => status switch
    {
        400 or 422 => "VALIDATION_ERROR",
        401 => "UNAUTHENTICATED",
        403 => "FORBIDDEN",
        404 => "NOT_FOUND",
        409 => "CONFLICT",
        429 => "RATE_LIMITED",
        _ => "API_ERROR"
    };

    public static Task WriteAsync(HttpContext context, int status) =>
        Results.Problem(
            statusCode: status,
            title: status >= 500 ? "An unexpected error occurred." : "The request could not be completed.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = Code(status),
                ["traceId"] = context.TraceIdentifier
            }).ExecuteAsync(context);
}
