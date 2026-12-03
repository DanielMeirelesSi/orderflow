using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace OrderFlow.Api;

internal static class ApiErrors
{
    internal static async Task Handle(HttpContext context, RequestDelegate next)
    {
        try { await next(context); }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
        catch (Exception error) when (!context.Response.HasStarted)
        {
            var status = error switch
            {
                BadHttpRequestException badRequest => badRequest.StatusCode,
                NpgsqlException or DbUpdateException or TimeoutException => 503,
                InvalidOperationException { InnerException: NpgsqlException } => 503,
                _ => 500
            };
            if (status >= 500)
                context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("ApiErrors")
                    .LogWarning("Request failed ({ErrorType}); trace {TraceId}.", error.GetType().Name, context.TraceIdentifier);
            await Results.Problem(statusCode: status, title: status switch
            {
                400 => "Invalid request.",
                415 => "Unsupported media type.",
                503 => "Catalog is unavailable.",
                _ => "The request could not be completed."
            }).ExecuteAsync(context);
        }
    }
}
