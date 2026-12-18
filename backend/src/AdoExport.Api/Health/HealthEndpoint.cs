namespace AdoExport.Api.Health;

public static class HealthEndpoint
{
    public const string Path = "/healthz";

    /// <summary>
    /// Maps <see cref="Path" />, which answers 200 as long as the process serves requests.
    /// </summary>
    /// <remarks>
    /// It touches nothing else on purpose: not the caches, not mail, not Azure DevOps. A
    /// hosting platform asks it whether to restart the instance, and a failing dependency
    /// is no reason for that.
    /// <para>
    /// <c>ShortCircuit</c> runs the endpoint straight after routing and skips every
    /// middleware behind it. That is what keeps it out of the global rate limiter, which
    /// <c>DisableRateLimiting</c> would not do. It also keeps the probe clear of any middleware
    /// added later that turns away plain HTTP, which is how the platform calls the container.
    /// </para>
    /// </remarks>
    public static IEndpointConventionBuilder MapHealthEndpoint(this IEndpointRouteBuilder endpoints)
    {
        Guard.IsNotNull(endpoints);

        return endpoints
            .MapMethods(Path, [HttpMethods.Get, HttpMethods.Head], (HttpContext httpContext) =>
            {
                httpContext.Response.Headers.CacheControl = "no-store";

                return Results.Json(new { status = "healthy" });
            })
            .ShortCircuit();
    }
}