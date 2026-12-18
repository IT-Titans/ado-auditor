using AdoExport.Api.Auditing;
using AdoExport.Api.Controllers;
using AdoExport.Api.Services;
using AdoExport.Api.Services.Caching;
using AdoExport.Auditing;
using AdoExport.Auditing.Model;

namespace AdoExport.Api.Repositories;

public class UserRepository : IUserRepository
{
    private readonly ScopedAuditKeyBearer _auditKeyBearer;

    private readonly ICreateAuditDataCache _auditDataCache;

    private CreateAuditData? _auditData;

    public UserRepository(
        ScopedAuditKeyBearer auditKeyBearer,
        ICreateAuditDataCache auditDataCache)
    {
        _auditKeyBearer = auditKeyBearer;
        _auditDataCache = auditDataCache;
    }

    /// <inheritdoc />
    public async Task<OrganizationUser?> GetUserByDescriptorAsync(string userDescriptor)
    {
        var exportData = await GetExportDataAsync().ConfigureAwait(false);

        return exportData
            .Users
            .FirstOrDefault(user => string.Equals(user.Descriptor, userDescriptor, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async Task<OrganizationUser?> GetUserByUserIdAsync(string? userId)
    {
        var exportData = await GetExportDataAsync().ConfigureAwait(false);

        return exportData
            .Tokens
            .FirstOrDefault(token => token.UserId == userId)?
            .Owner;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganizationUser>> GetAllUsersAsync()
    {
        var exportData = await GetExportDataAsync().ConfigureAwait(false);

        return exportData.Users;
    }

    /// <inheritdoc />
    public async Task<AccessLevel?> GetAccessLevelByUserDescriptorAsync(string userDescriptor)
    {
        var exportData = await GetExportDataAsync().ConfigureAwait(false);

        return exportData
            .UserEntitlements
            .Where(entitlement => string.Equals(entitlement.UserDescriptor, userDescriptor, StringComparison.OrdinalIgnoreCase))
            .ToArray()
            .FirstOrDefault()?
            .AccessLevel;
    }

    private async Task<OrganizationSnapshot> GetExportDataAsync()
    {
        if (_auditData is null)
        {
            _auditData = (await _auditDataCache.GetAsync(_auditKeyBearer.AuditKey).ConfigureAwait(false))
                              ?? throw new InvalidOperationException("Audit data cannot be null.");
        }

        return _auditData.ExportedData ?? throw new InvalidOperationException("Raw audit data cannot be null.");
    }
}