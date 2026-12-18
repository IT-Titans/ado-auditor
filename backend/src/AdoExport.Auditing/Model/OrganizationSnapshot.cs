namespace AdoExport.Auditing.Model;

/// <summary>
/// Everything the audit knows about an organization at the time it was read. The rules audit this and nothing
/// else.
/// </summary>
public sealed class OrganizationSnapshot
{
    /// <summary>
    /// Gets all users of the organization, including the identities of services.
    /// </summary>
    public required IReadOnlyList<OrganizationUser> Users { get; init; }

    /// <summary>
    /// Gets the groups each user is a member of, by the descriptor of the user. A user without an entry has no
    /// groups.
    /// </summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<OrganizationGroup>> GroupMemberships { get; init; }

    /// <summary>
    /// Gets the descriptors of everyone in the administrators group of the organization, directly or through nested
    /// groups.
    /// </summary>
    public IReadOnlySet<string> OrganizationAdministratorDescriptors { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets the entitlements of the users that have one.
    /// </summary>
    public required IReadOnlyList<UserEntitlement> UserEntitlements { get; init; }

    /// <summary>
    /// Gets the personal access tokens and SSH keys of the real users, in the order Azure DevOps listed them for
    /// each kind.
    /// </summary>
    public required IReadOnlyList<AccessToken> Tokens { get; init; }
}