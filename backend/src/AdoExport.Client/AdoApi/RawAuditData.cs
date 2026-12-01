using AdoExport.Client.AdoApi.Models;

namespace AdoExport.Client.AdoApi;

public class RawAuditData
{
    public required Dictionary<string, GroupDto[]> UserGroupMemberships { get; init; }

    /// <summary>
    /// Descriptors of everyone in the administrators group, directly or through nested groups. Defaults to empty so
    /// that data built by hand does not have to name it; <see cref="RetrieveAuditDataService" /> always fills it.
    /// </summary>
    public HashSet<string> OrganizationAdministratorDescriptors { get; init; } = [];

    public required UserDto[] AllUsers { get; init; }

    public required GetUserEntitlementsByUserEntitlementIdResponseDto[] UsersWithProjectEntitlements { get; init; }

    public required SessionTokenWithUser[] PrivateSessionTokenDetailsWithUser { get; init; }

    public required SessionTokenWithUser[] PublicSessionTokenDetailsWithUser { get; init; }
}