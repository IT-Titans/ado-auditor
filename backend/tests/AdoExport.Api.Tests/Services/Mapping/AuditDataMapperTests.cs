using AdoExport.Api.Services.Mapping;
using AdoExport.Auditing.Model;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Errors;
using AdoExport.Client.AdoApi.Models;

namespace AdoExport.Api.Tests.Services.Mapping;

[TestFixture]
public class AuditDataMapperTests
{
    private const string SecretValue = "value-from-the-organization";

    private static UserDto CompleteUser(string descriptor = "aad.alice") => new()
    {
        Descriptor = descriptor,
        DisplayName = "Alice",
        MetaType = "member",
        Domain = "contoso",
        DirectoryAlias = "alice",
        MailAddress = "alice@contoso.example",
        OriginId = "alice-id",
    };

    private static SessionTokenDto CompleteToken(string authorizationId = "pat-1") => new()
    {
        AuthorizationId = authorizationId,
        UserId = "alice-id",
        DisplayName = "build token",
        ValidFrom = "2026-10-01T00:00:00Z",
        ValidTo = "2027-03-01T00:00:00Z",
        Scope = "vso.code vso.build",
        TargetAccounts = ["org-1"],
    };

    private static GetUserEntitlementsByUserEntitlementIdResponseDto CompleteEntitlement(UserDto user) => new()
    {
        User = user,
        Id = "entitlement-1",
        AccessLevel = new AccessLevelDto() { Status = "active" },
        ProjectEntitlements = [],
    };

    private static RawAuditData Raw(
        UserDto[]? users = null,
        SessionTokenWithUser[]? privateTokens = null,
        SessionTokenWithUser[]? publicTokens = null,
        GetUserEntitlementsByUserEntitlementIdResponseDto[]? entitlements = null,
        Dictionary<string, GroupDto[]>? memberships = null,
        HashSet<string>? administrators = null)
        => new()
        {
            AllUsers = users ?? [],
            PrivateSessionTokenDetailsWithUser = privateTokens ?? [],
            PublicSessionTokenDetailsWithUser = publicTokens ?? [],
            UsersWithProjectEntitlements = entitlements ?? [],
            UserGroupMemberships = memberships ?? [],
            OrganizationAdministratorDescriptors = administrators ?? [],
        };

    private static OrganizationSnapshot MapOk(RawAuditData raw)
    {
        var result = AuditDataMapper.Map(raw);

        result.IsSuccess.Should().BeTrue(result.ToString());

        return result.Value;
    }

    private static IncompleteAnswerError MapFailure(RawAuditData raw)
    {
        var result = AuditDataMapper.Map(raw);

        result.IsFailed.Should().BeTrue();
        result.Errors.Should().ContainSingle();

        return result.Errors[0].Should().BeOfType<IncompleteAnswerError>().Subject;
    }

    [Test]
    public void Map_WhenRawDataIsNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => AuditDataMapper.Map(null!));
    }

    [Test]
    public void Map_CarriesACompleteAnswerOver()
    {
        var alice = CompleteUser();
        var raw = Raw(
            users: [alice],
            privateTokens: [new SessionTokenWithUser() { SessionToken = CompleteToken("pat-1"), User = alice }],
            publicTokens: [new SessionTokenWithUser() { SessionToken = CompleteToken("ssh-1"), User = alice }],
            entitlements: [CompleteEntitlement(alice)],
            memberships: new() { ["aad.alice"] = [new GroupDto() { PrincipalName = "[contoso]\\Project Collection Administrators" }] },
            administrators: ["aad.alice"]);

        var snapshot = MapOk(raw);

        var user = snapshot.Users.Should().ContainSingle().Subject;
        user.Descriptor.Should().Be("aad.alice");
        user.DisplayName.Should().Be("Alice");
        user.MetaType.Should().Be("member");
        user.Kind.Should().Be(UserKind.Member);

        snapshot.Tokens.Should().HaveCount(2);
        var pat = snapshot.Tokens[0];
        pat.Kind.Should().Be(AccessTokenKind.PersonalAccessToken);
        pat.AuthorizationId.Should().Be("pat-1");
        pat.UserId.Should().Be("alice-id");
        pat.DisplayName.Should().Be("build token");
        pat.ValidFrom.Should().Be(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero));
        pat.ValidTo.Should().Be(new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero));
        pat.Scope.Should().Be("vso.code vso.build");
        pat.TargetAccountCount.Should().Be(1);
        pat.Owner.Should().BeSameAs(user);
        snapshot.Tokens[1].Kind.Should().Be(AccessTokenKind.SshKey);
        snapshot.Tokens[1].AuthorizationId.Should().Be("ssh-1");

        var entitlement = snapshot.UserEntitlements.Should().ContainSingle().Subject;
        entitlement.UserDescriptor.Should().Be("aad.alice");
        entitlement.AccessLevel!.IsActive.Should().BeTrue();

        snapshot.GroupMemberships["aad.alice"].Should().ContainSingle().Which.IsOrganizationAdministratorsGroup.Should().BeTrue();
        snapshot.OrganizationAdministratorDescriptors.Should().BeEquivalentTo(["aad.alice"]);
    }

    [Test]
    public void Map_WhenTheOwnerOfATokenIsNotInTheUserList_StillGivesTheTokenAnOwner()
    {
        var stranger = CompleteUser("aad.stranger");
        var raw = Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = CompleteToken(), User = stranger }]);

        var snapshot = MapOk(raw);

        snapshot.Users.Should().BeEmpty();
        snapshot.Tokens.Single().Owner.Descriptor.Should().Be("aad.stranger");
    }

    [Test]
    public void Map_GivesTokensOfOneOwnerTheSameOwnerObject()
    {
        var alice = CompleteUser();
        var raw = Raw(privateTokens:
        [
            new SessionTokenWithUser() { SessionToken = CompleteToken("a"), User = alice },
            new SessionTokenWithUser() { SessionToken = CompleteToken("b"), User = alice },
        ]);

        var snapshot = MapOk(raw);

        snapshot.Tokens[0].Owner.Should().BeSameAs(snapshot.Tokens[1].Owner);
    }

    [Test]
    public void Map_WhenAServiceIdentityHasNoMetaTypeDirectoryAliasAndMailAddress_KeepsIt()
    {
        // The shape of the identities with the origin "vsts" in a real organization: no directoryAlias, no
        // metaType, an empty mailAddress.
        var service = new UserDto()
        {
            SubjectKind = "user",
            Descriptor = "svc.build",
            DisplayName = "Build Service (contoso)",
            Domain = "Build",
            Origin = "vsts",
            OriginId = "00000000-0000-0000-0000-000000000001",
            PrincipalName = "Build\\00000000-0000-0000-0000-000000000001",
            MailAddress = string.Empty,
            Url = "https://vssps.example/",
        };

        var snapshot = MapOk(Raw(users: [service]));

        var user = snapshot.Users.Should().ContainSingle().Subject;
        user.MetaType.Should().BeNull();
        user.Kind.Should().Be(UserKind.BuildIdentity);
        user.IsRealUser.Should().BeFalse();
    }

    [Test]
    public void Map_WhenOptionalMembersOfAUserAreMissing_KeepsTheUser()
    {
        var user = new UserDto() { Descriptor = "aad.minimal" };

        var snapshot = MapOk(Raw(users: [user]));

        var mapped = snapshot.Users.Should().ContainSingle().Subject;
        mapped.DisplayName.Should().BeNull();
        mapped.MetaType.Should().BeNull();
        mapped.Domain.Should().BeNull();
        mapped.Kind.Should().Be(UserKind.Unknown);
    }

    [Test]
    public void Map_WhenOptionalMembersOfATokenAreMissing_KeepsTheToken()
    {
        var alice = CompleteUser();
        var token = CompleteToken();
        token.UserId = null;
        token.DisplayName = null;
        token.TargetAccounts = null;

        var snapshot = MapOk(Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = token, User = alice }]));

        var mapped = snapshot.Tokens.Should().ContainSingle().Subject;
        mapped.UserId.Should().BeNull();
        mapped.DisplayName.Should().BeNull();
        mapped.TargetAccountCount.Should().Be(0);
    }

    [Test]
    public void Map_WhenTheAccessLevelOfAnEntitlementIsMissing_KeepsTheEntitlementWithoutAccessLevel()
    {
        var alice = CompleteUser();
        var entitlement = CompleteEntitlement(alice);
        entitlement.AccessLevel = null;

        var snapshot = MapOk(Raw(users: [alice], entitlements: [entitlement]));

        snapshot.UserEntitlements.Should().ContainSingle().Which.AccessLevel.Should().BeNull();
    }

    [TestCase("active", true)]
    [TestCase("ACTIVE", true)]
    [TestCase("disabled", false)]
    [TestCase(null, false)]
    public void Map_ReadsTheStatusOfTheAccessLevelIgnoringCase(string? status, bool expected)
    {
        var alice = CompleteUser();
        var entitlement = CompleteEntitlement(alice);
        entitlement.AccessLevel = new AccessLevelDto() { Status = status };

        var snapshot = MapOk(Raw(entitlements: [entitlement]));

        snapshot.UserEntitlements.Single().AccessLevel!.IsActive.Should().Be(expected);
    }

    [Test]
    public void Map_WhenAGroupHasNoPrincipalName_KeepsTheGroup()
    {
        var raw = Raw(memberships: new() { ["aad.alice"] = [new GroupDto() { Descriptor = "vssgp.x" }] });

        var snapshot = MapOk(raw);

        var group = snapshot.GroupMemberships["aad.alice"].Should().ContainSingle().Subject;
        group.PrincipalName.Should().BeNull();
        group.IsOrganizationAdministratorsGroup.Should().BeFalse();
    }

    [TestCase("2026-10-01T00:00:00Z", "2026-10-01T00:00:00+00:00")]
    [TestCase("2026-10-01T02:00:00+02:00", "2026-10-01T00:00:00+00:00")]
    [TestCase("2026-10-01T00:00:00", "2026-10-01T00:00:00+00:00")]
    [TestCase("2026-10-01T00:00:00.757Z", "2026-10-01T00:00:00.757+00:00")]
    public void Map_ReadsTheValidityAsAnInstantAndTakesAValueWithoutZoneAsUtc(string text, string expected)
    {
        var token = CompleteToken();
        token.ValidFrom = text;

        var snapshot = MapOk(Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = token, User = CompleteUser() }]));

        snapshot.Tokens.Single().ValidFrom.Should().Be(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public void Map_KeepsTheComparerOfTheAdministratorsAndTheMemberships()
    {
        var raw = Raw(
            memberships: new(StringComparer.OrdinalIgnoreCase) { ["AAD.alice"] = [] },
            administrators: new(StringComparer.OrdinalIgnoreCase) { "AAD.alice" });

        var snapshot = MapOk(raw);

        snapshot.GroupMemberships.ContainsKey("aad.ALICE").Should().BeTrue();
        snapshot.OrganizationAdministratorDescriptors.Contains("aad.ALICE").Should().BeTrue();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void Map_WhenAUserHasNoDescriptor_NamesUserDescriptor(string? descriptor)
    {
        var user = CompleteUser();
        user.Descriptor = descriptor!;

        var error = MapFailure(Raw(users: [user]));

        error.Entry.Should().Be("user");
        error.Member.Should().Be("descriptor");
        error.Message.Should().Contain("'user.descriptor'");
    }

    [Test]
    public void Map_WhenTheOwnerOfATokenHasNoDescriptor_NamesUserDescriptor()
    {
        var owner = CompleteUser();
        owner.Descriptor = null!;

        var error = MapFailure(Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = CompleteToken(), User = owner }]));

        error.Message.Should().Contain("'user.descriptor'");
    }

    private static IEnumerable<TestCaseData> RequiredTokenMembers()
    {
        yield return new TestCaseData("authorizationId", (Action<SessionTokenDto>)(token => token.AuthorizationId = null!));
        yield return new TestCaseData("authorizationId", (Action<SessionTokenDto>)(token => token.AuthorizationId = " "));
        yield return new TestCaseData("validFrom", (Action<SessionTokenDto>)(token => token.ValidFrom = null!));
        yield return new TestCaseData("validFrom", (Action<SessionTokenDto>)(token => token.ValidFrom = "never"));
        yield return new TestCaseData("validTo", (Action<SessionTokenDto>)(token => token.ValidTo = null!));
        yield return new TestCaseData("validTo", (Action<SessionTokenDto>)(token => token.ValidTo = string.Empty));
        yield return new TestCaseData("scope", (Action<SessionTokenDto>)(token => token.Scope = null!));
    }

    [TestCaseSource(nameof(RequiredTokenMembers))]
    public void Map_WhenAPersonalAccessTokenLacksARequiredMember_NamesTheMember(string member, Action<SessionTokenDto> damage)
    {
        var token = CompleteToken();
        damage(token);

        var error = MapFailure(Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = token, User = CompleteUser() }]));

        error.Entry.Should().Be("token");
        error.Member.Should().Be(member);
        error.Message.Should().Contain($"'token.{member}'");
    }

    [TestCaseSource(nameof(RequiredTokenMembers))]
    public void Map_WhenAnSshKeyLacksARequiredMember_NamesTheMember(string member, Action<SessionTokenDto> damage)
    {
        var token = CompleteToken();
        damage(token);

        var error = MapFailure(Raw(publicTokens: [new SessionTokenWithUser() { SessionToken = token, User = CompleteUser() }]));

        error.Message.Should().Contain($"'token.{member}'");
    }

    [Test]
    public void Map_WhenTheScopeIsEmpty_KeepsTheToken()
    {
        var token = CompleteToken();
        token.Scope = string.Empty;

        var snapshot = MapOk(Raw(privateTokens: [new SessionTokenWithUser() { SessionToken = token, User = CompleteUser() }]));

        snapshot.Tokens.Single().Scope.Should().BeEmpty();
    }

    [Test]
    public void Map_WhenAnEntitlementHasNoUser_NamesTheDescriptorOfItsUser()
    {
        var entitlement = CompleteEntitlement(CompleteUser());
        entitlement.User = null!;

        var error = MapFailure(Raw(entitlements: [entitlement]));

        error.Entry.Should().Be("userEntitlement");
        error.Member.Should().Be("user.descriptor");
    }

    [Test]
    public void Map_WhenTheUserOfAnEntitlementHasNoDescriptor_NamesTheDescriptorOfItsUser()
    {
        var user = CompleteUser();
        user.Descriptor = null!;

        var error = MapFailure(Raw(entitlements: [CompleteEntitlement(user)]));

        error.Message.Should().Contain("'userEntitlement.user.descriptor'");
    }

    [Test]
    public void Map_TheErrorHoldsNoValueFromTheOrganization()
    {
        var user = CompleteUser(SecretValue);
        var token = CompleteToken(SecretValue);
        token.DisplayName = SecretValue;
        token.Scope = null!;

        var error = MapFailure(Raw(
            users: [user],
            privateTokens: [new SessionTokenWithUser() { SessionToken = token, User = user }]));

        error.Message.Should().NotContain(SecretValue);
        error.Entry.Should().NotContain(SecretValue);
        error.Member.Should().NotContain(SecretValue);
    }
}