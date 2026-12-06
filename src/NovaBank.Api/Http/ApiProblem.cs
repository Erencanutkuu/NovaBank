using Microsoft.AspNetCore.Mvc;

namespace NovaBank.Api.Http;

// Controller'a ulaşmadan reddedilen isteklerin (oturum, yetki, CSRF, rate limit) hata gövdesi.
// GlobalExceptionHandler'ın ürettiği gövdeyle aynı biçimdedir.
public static class ApiProblem
{
    public static Task WriteAsync(HttpContext context, int status, string errorCode, string title)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Instance = context.Request.Path,
            Extensions =
            {
                ["errorCode"] = errorCode,
                ["traceId"] = context.TraceIdentifier
            }
        };

        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }
}
