namespace BankRUs.WebApi.Middlewares;

public static class MiddlewareExtensions
{
    public static void UseRequestTimer(this IApplicationBuilder app)
        => app.UseMiddleware<RequestTimeMiddleware>();
}
