using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Tests;

/// <summary>
/// Builders for the domain model the rules audit. Every value a rule looks at can be passed in; the rest has a
/// neutral default.
/// </summary>
internal static class TestData
{
    public static readonly DateTimeOffset ValidFrom = new(2025, 8, 8, 10, 0, 0, TimeSpan.Zero);

    public static OrganizationUser User(
        string descriptor = "user-1",
        string? metaType = "member",
        string? domain = null,
        string? displayName = null)
    {
        return new OrganizationUser
        {
            Descriptor = descriptor,
            MetaType = metaType,
            Domain = domain,
            DisplayName = displayName,
        };
    }

    public static AccessToken Token(
        AccessTokenKind kind = AccessTokenKind.PersonalAccessToken,
        OrganizationUser? owner = null,
        string authorizationId = "token-1",
        DateTimeOffset? validFrom = null,
        TimeSpan? lifetime = null,
        string scope = "vso.code",
        int targetAccounts = 1)
    {
        var from = validFrom ?? ValidFrom;

        return new AccessToken
        {
            Kind = kind,
            Owner = owner ?? User(),
            AuthorizationId = authorizationId,
            ValidFrom = from,
            ValidTo = from + (lifetime ?? TimeSpan.FromDays(30)),
            Scope = scope,
            TargetAccountCount = targetAccounts,
        };
    }

    public static AccessToken Token(
        int daysValid,
        AccessTokenKind kind = AccessTokenKind.PersonalAccessToken,
        OrganizationUser? owner = null,
        string scope = "vso.code",
        int targetAccounts = 1)
    {
        return Token(kind, owner, scope: scope, lifetime: TimeSpan.FromDays(daysValid), targetAccounts: targetAccounts);
    }

    public static OrganizationGroup Group(string? principalName)
    {
        return new OrganizationGroup { PrincipalName = principalName };
    }

    public static OrganizationSnapshot Snapshot(
        OrganizationUser[]? users = null,
        AccessToken[]? tokens = null,
        UserEntitlement[]? entitlements = null,
        Dictionary<string, IReadOnlyList<OrganizationGroup>>? memberships = null,
        HashSet<string>? administrators = null)
    {
        return new OrganizationSnapshot
        {
            Users = users ?? [],
            Tokens = tokens ?? [],
            UserEntitlements = entitlements ?? [],
            GroupMemberships = memberships ?? [],
            OrganizationAdministratorDescriptors = administrators ?? [],
        };
    }
}