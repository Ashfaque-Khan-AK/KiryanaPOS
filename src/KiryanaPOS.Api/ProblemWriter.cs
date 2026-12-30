using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace KiryanaPOS.Api;

internal static class ProblemWriter
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task WriteAsync(HttpContext context, int statusCode, string code, string detail)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = code,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, ProblemJsonOptions));
    }
}
