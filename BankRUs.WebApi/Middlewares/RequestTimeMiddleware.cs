using System.Diagnostics;

namespace BankRUs.WebApi.Middlewares;

public class RequestTimeMiddleware(RequestDelegate next, ILogger<RequestTimeMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<RequestTimeMiddleware> _logger = logger;

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();

        await _next(context);

        sw.Stop();
        var delta = sw.ElapsedMilliseconds;

        _logger.LogDebug("The request to {Route} took {DeltaTime} ms", context.Request.Path, delta);
    }
}
