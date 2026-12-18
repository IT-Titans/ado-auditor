using System.Globalization;

using AdoExport.Api.Services;
using AdoExport.Auditing;
using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules;

namespace AdoExport.Api.Tests.Repositories;

/// <summary>
/// Small, explicit builders for the audit domain objects the repositories work on.
/// Every value that influences a grouping or a count is passed in, so a test reads as
/// "this input produces this number" without hidden defaults.
/// </summary>
internal static class RepositoryTestData
{
    public const string AuditKey = "audit-key";

    public static OrganizationUser User(string descriptor, string? displayName = "User", string? metaType = "member")
        => new()
        {
            Descriptor = descriptor,
            DisplayName = displayName,
            MetaType = metaType,
        };

    public static AccessToken Token(
        string authorizationId,
        string? userId,
        string? displayName = "token",
        string validFrom = "2026-01-02T03:04:05",
        string validTo = "2026-07-08T09:10:11",
        string scope = "vso.code vso.build",
        AccessTokenKind kind = AccessTokenKind.PersonalAccessToken,
        OrganizationUser? owner = null)
        => new()
        {
            Kind = kind,
            Owner = owner ?? User("owner-of-" + authorizationId),
            AuthorizationId = authorizationId,
            UserId = userId,
            DisplayName = displayName,
            ValidFrom = DateTimeOffset.Parse(validFrom, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            ValidTo = DateTimeOffset.Parse(validTo, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            Scope = scope,
        };

    public static AccessLevel AccessLevel(bool isActive) => new() { IsActive = isActive };

    public static AuditResult<T> ResultFor<T>(T auditee, params Severities[] severities)
        => new()
        {
            Auditee = auditee,
            RuleResults = severities.Select(severity => new RuleResult { Reason = new TestReason(Guid.NewGuid(), severity) }).ToArray(),
        };

    public static AuditResult<T> ResultFor<T>(T auditee, params RuleResult[] ruleResults)
        => new() { Auditee = auditee, RuleResults = ruleResults };

    public static RuleResult Rule(Guid reasonId, Severities severity, Categories category = Categories.Pats)
        => new() { Reason = new TestReason(reasonId, severity, category) };

    public static Audit Audit(
        AuditResult<AccessToken>[]? pats = null,
        AuditResult<AccessToken>[]? sshKeys = null,
        AuditResult<OrganizationUser>[]? users = null)
        => new(new AuditMetadata
        {
            AuditId = Guid.NewGuid(),
            OrganizationName = "org",
            ExpiresAfter = TimeSpan.FromMinutes(30),
        })
        {
            PatAuditResults = pats ?? [],
            SshKeysAuditResults = sshKeys ?? [],
            UserAuditResults = users ?? [],
        };

    public static AccessToken SshKey(string authorizationId, string? userId, OrganizationUser? owner = null)
        => Token(authorizationId, userId, kind: AccessTokenKind.SshKey, owner: owner);

    public static OrganizationSnapshot RawData(
        OrganizationUser[]? allUsers = null,
        AccessToken[]? tokens = null,
        UserEntitlement[]? entitlements = null)
        => new()
        {
            GroupMemberships = new Dictionary<string, IReadOnlyList<OrganizationGroup>>(),
            Users = allUsers ?? [],
            Tokens = tokens ?? [],
            UserEntitlements = entitlements ?? [],
        };

    public static UserEntitlement Entitlement(OrganizationUser user, AccessLevel? accessLevel)
        => new() { UserDescriptor = user.Descriptor, AccessLevel = accessLevel };

    public static CreateAuditData CreateAuditData(OrganizationSnapshot? raw)
        => new()
        {
            Metadata = new AuditMetadata
            {
                AuditId = Guid.NewGuid(),
                OrganizationName = "org",
                ExpiresAfter = TimeSpan.FromMinutes(30),
            },
            ExportedData = raw,
        };

    /// <summary>
    /// Runs <paramref name="action"/> inside a scope in which <see cref="AuditKey"/> is the audit key,
    /// the way the request pipeline does it.
    /// </summary>
    public static async Task<T> InScopeAsync<T>(ScopedAuditKeyBearer bearer, Func<Task<T>> action)
        => await bearer.ScopedAsync(AuditKey, action);

    private sealed class TestReason : AuditRuleReason
    {
        public TestReason(Guid id, Severities severity, Categories category = Categories.Pats)
            : base(category)
        {
            Id = id;
            Severity = severity;
        }

        public override Guid Id { get; }
    }
}