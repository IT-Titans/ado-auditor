using AdoExport.Auditing;

namespace AdoExport.Api.Services.Caching;

public class AuditCache : IAuditCache
{
    private readonly ICachingService _cachingService;

    public AuditCache(ICachingService cachingService)
    {
        Guard.IsNotNull(cachingService);

        _cachingService = cachingService;
    }

    /// <inheritdoc />
    public Task SetAsync(string key, Audit data)
    {
        Guard.IsNotNullOrWhiteSpace(key);
        Guard.IsNotNull(data);

        return _cachingService.SetAsync(FormatKey(key), data);
    }

    /// <inheritdoc />
    public Task<Audit?> GetAsync(string key)
    {
        Guard.IsNotNullOrWhiteSpace(key);

        return _cachingService.GetAsync<Audit>(FormatKey(key));
    }

    private static string FormatKey(string key) => $"audit-{key}";
}