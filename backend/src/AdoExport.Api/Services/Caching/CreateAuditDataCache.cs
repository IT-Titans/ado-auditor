using AdoExport.Auditing;

namespace AdoExport.Api.Services.Caching;

public class CreateAuditDataCache : ICreateAuditDataCache
{
    private readonly ICachingService _cachingService;

    public CreateAuditDataCache(ICachingService cachingService)
    {
        Guard.IsNotNull(cachingService);

        _cachingService = cachingService;
    }

    /// <inheritdoc />
    public Task SetAsync(string key, CreateAuditData data)
    {
        Guard.IsNotNullOrWhiteSpace(key);
        Guard.IsNotNull(data);

        return _cachingService.SetAsync(FormatKey(key), data);
    }

    /// <inheritdoc />
    public Task<CreateAuditData?> GetAsync(string key)
    {
        Guard.IsNotNullOrWhiteSpace(key);

        return _cachingService.GetAsync<CreateAuditData>(FormatKey(key));
    }

    private static string FormatKey(string key) => $"create-audit-data-{key}";
}