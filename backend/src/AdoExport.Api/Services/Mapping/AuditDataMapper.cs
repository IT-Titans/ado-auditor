using System.Globalization;

using AdoExport.Auditing.Model;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Errors;
using AdoExport.Client.AdoApi.Models;

using FluentResults;

namespace AdoExport.Api.Services.Mapping;

/// <summary>
/// Turns what the client read from Azure DevOps into the <see cref="OrganizationSnapshot" /> the rules audit, and
/// refuses data that lacks a member the audit cannot do without.
/// </summary>
/// <remarks>
/// This is the one place that knows both the answers of Azure DevOps and the domain model of the audit. A member is
/// required in the model when the code before the model existed already read or parsed it for every entry, so that
/// an answer without it ended the audit with an exception. Every other member is optional, and a missing value is
/// carried on as it is. The error that is returned names the kind of entry and the member and holds no value from
/// the organization.
/// </remarks>
public static class AuditDataMapper
{
    /// <summary>
    /// Maps the data the client read.
    /// </summary>
    /// <returns>The snapshot, or an <see cref="IncompleteAnswerError" /> for the first entry that lacks a required member.</returns>
    public static Result<OrganizationSnapshot> Map(RawAuditData rawData)
    {
        Guard.IsNotNull(rawData);

        try
        {
            return Result.Ok(MapSnapshot(rawData));
        }
        catch (IncompleteAnswerException e)
        {
            return Result.Fail(new IncompleteAnswerError(e.Entry, e.Member));
        }
    }

    private static OrganizationSnapshot MapSnapshot(RawAuditData rawData)
    {
        // The same user object is the owner of its tokens and an entry of the user list. Keeping it one object
        // keeps lookups by owner and by list consistent.
        var users = new Dictionary<UserDto, OrganizationUser>(ReferenceEqualityComparer.Instance);

        var allUsers = rawData.AllUsers.Select(user => MapUser(user, users)).ToArray();

        var tokens = rawData.PrivateSessionTokenDetailsWithUser
            .Select(token => MapToken(token, AccessTokenKind.PersonalAccessToken, users))
            .Concat(rawData.PublicSessionTokenDetailsWithUser
                .Select(token => MapToken(token, AccessTokenKind.SshKey, users)))
            .ToArray();

        var entitlements = rawData.UsersWithProjectEntitlements
            .Select(MapEntitlement)
            .ToArray();

        var groupMemberships = new Dictionary<string, IReadOnlyList<OrganizationGroup>>(rawData.UserGroupMemberships.Comparer);
        foreach (var (userDescriptor, groups) in rawData.UserGroupMemberships)
        {
            groupMemberships.Add(userDescriptor, groups.Select(MapGroup).ToArray());
        }

        return new OrganizationSnapshot()
        {
            Users = allUsers,
            GroupMemberships = groupMemberships,
            OrganizationAdministratorDescriptors = rawData.OrganizationAdministratorDescriptors
                .ToHashSet(rawData.OrganizationAdministratorDescriptors.Comparer),
            UserEntitlements = entitlements,
            Tokens = tokens,
        };
    }

    private static OrganizationUser MapUser(UserDto user, Dictionary<UserDto, OrganizationUser> mapped)
    {
        if (mapped.TryGetValue(user, out var existing))
        {
            return existing;
        }

        var mappedUser = new OrganizationUser()
        {
            Descriptor = RequireText(user.Descriptor, "user", "descriptor"),
            DisplayName = user.DisplayName,
            MetaType = user.MetaType,
            Domain = user.Domain,
        };

        mapped.Add(user, mappedUser);

        return mappedUser;
    }

    private static AccessToken MapToken(SessionTokenWithUser tokenWithUser, AccessTokenKind kind, Dictionary<UserDto, OrganizationUser> users)
    {
        var token = tokenWithUser.SessionToken;

        return new AccessToken()
        {
            Kind = kind,
            Owner = MapUser(tokenWithUser.User, users),
            AuthorizationId = RequireText(token.AuthorizationId, "token", "authorizationId"),
            UserId = token.UserId,
            DisplayName = token.DisplayName,
            ValidFrom = RequireInstant(token.ValidFrom, "token", "validFrom"),
            ValidTo = RequireInstant(token.ValidTo, "token", "validTo"),
            Scope = token.Scope ?? throw new IncompleteAnswerException("token", "scope"),
            TargetAccountCount = token.TargetAccounts?.Count ?? 0,
        };
    }

    private static UserEntitlement MapEntitlement(GetUserEntitlementsByUserEntitlementIdResponseDto entitlement)
    {
        return new UserEntitlement()
        {
            UserDescriptor = RequireText(entitlement.User?.Descriptor, "userEntitlement", "user.descriptor"),
            AccessLevel = entitlement.AccessLevel is null
                ? null
                : new AccessLevel() { IsActive = entitlement.AccessLevel.IsActive() },
        };
    }

    private static OrganizationGroup MapGroup(GroupDto group)
    {
        return new OrganizationGroup()
        {
            PrincipalName = group.PrincipalName,
        };
    }

    private static string RequireText(string? value, string entry, string member)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new IncompleteAnswerException(entry, member)
            : value;
    }

    /// <summary>
    /// Azure DevOps reports its times in UTC. A value without a zone is read as UTC as well, which is how the
    /// pages and the report have always shown it.
    /// </summary>
    private static DateTimeOffset RequireInstant(string? value, string entry, string member)
    {
        if (value is not null
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            return instant;
        }

        throw new IncompleteAnswerException(entry, member);
    }
}