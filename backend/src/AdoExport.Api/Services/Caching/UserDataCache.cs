namespace AdoExport.Api.Services.Caching;

public class UserDataCache : IUserDataCache
{
    private readonly ICachingService _cachingService;

    public UserDataCache(ICachingService cachingService)
    {
        Guard.IsNotNull(cachingService);

        _cachingService = cachingService;
    }

    /// <inheritdoc />
    public Task SetAsync(string key, UserCredentials data)
    {
        Guard.IsNotNullOrWhiteSpace(key);
        Guard.IsNotNull(data);

        return _cachingService.SetAsync(FormatKey(key), data);
    }

    /// <inheritdoc />
    public Task<UserCredentials?> GetAsync(string key)
    {
        Guard.IsNotNullOrWhiteSpace(key);

        return _cachingService.GetAsync<UserCredentials>(FormatKey(key));
    }

    /// <inheritdoc />
    public Task InvalidateAsync(string key)
    {
        Guard.IsNotNullOrWhiteSpace(key);

        return _cachingService.InvalidateAsync(FormatKey(key));
    }

    private static string FormatKey(string key) => $"userdata-{key}";
}