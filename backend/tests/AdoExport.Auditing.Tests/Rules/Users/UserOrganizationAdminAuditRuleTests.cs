using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Models;

namespace AdoExport.Auditing.Tests.Rules.Users;

[TestFixture]
public class UserOrganizationAdminAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var fixture = CreateFixture();

        var sut = fixture.Create<UserOrganizationAdminAuditRule>();

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    [Test]
    public void Audit_WhenUserIsNotInAnyGroups_ReturnsUserIsNotOrganizationAdminReason()
    {
        var fixture = CreateFixture();

        var auditeeUserDescriptor = fixture.Create<string>();
        var auditee = fixture
            .Build<UserDto>()
            .OmitAutoProperties()
            .With(x => x.Descriptor, auditeeUserDescriptor)
            .Create();

        var rawAuditData = fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [
                fixture
                    .Build<GetUserEntitlementsByUserEntitlementIdResponseDto>()
                    .OmitAutoProperties()
                    .With(x => x.User, auditee)
                    .Create(),
            ])
            .With(
                x => x.UserGroupMemberships,
                new Dictionary<string, GroupDto[]>()
                {
                    {
                        auditeeUserDescriptor, []
                    }
                })
            .Create();
        fixture.Inject(rawAuditData);

        var sut = fixture.Create<UserOrganizationAdminAuditRule>();

        var ruleResult = sut.Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenUserIsNotInProjectCollectionAdminGroup_ReturnsUserIsNotOrganizationAdminReason()
    {
        var fixture = CreateFixture();

        var auditeeUserDescriptor = fixture.Create<string>();
        var auditee = fixture
            .Build<UserDto>()
            .OmitAutoProperties()
            .With(x => x.Descriptor, auditeeUserDescriptor)
            .Create();

        var rawAuditData = fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [
                fixture
                    .Build<GetUserEntitlementsByUserEntitlementIdResponseDto>()
                    .OmitAutoProperties()
                    .With(x => x.User, auditee)
                    .Create(),
            ])
            .With(
                x => x.UserGroupMemberships,
                new Dictionary<string, GroupDto[]>()
                {
                    {
                        auditeeUserDescriptor, [
                            fixture
                                .Build<GroupDto>()
                                .OmitAutoProperties()
                                .With(x => x.PrincipalName, fixture.Create<string>())
                                .Create()
                        ]
                    }
                })
            .Create();
        fixture.Inject(rawAuditData);

        var sut = fixture.Create<UserOrganizationAdminAuditRule>();

        var ruleResult = sut.Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenUserIsInProjectCollectionAdminGroup_ReturnsUserIsOrganizationAdminReason()
    {
        var fixture = CreateFixture();

        var auditeeUserDescriptor = fixture.Create<string>();
        var auditee = fixture
            .Build<UserDto>()
            .OmitAutoProperties()
            .With(x => x.Descriptor, auditeeUserDescriptor)
            .Create();

        var rawAuditData = fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [
                fixture
                    .Build<GetUserEntitlementsByUserEntitlementIdResponseDto>()
                    .OmitAutoProperties()
                    .With(x => x.User, auditee)
                    .Create(),
            ])
            .With(
                x => x.UserGroupMemberships,
                new Dictionary<string, GroupDto[]>()
                {
                    {
                        auditeeUserDescriptor, [
                            fixture
                                .Build<GroupDto>()
                                .OmitAutoProperties()
                                .With(x => x.PrincipalName, "collection-id\\Project Collection Administrators")
                                .Create()
                        ]
                    }
                })
            .Create();
        fixture.Inject(rawAuditData);

        var sut = fixture.Create<UserOrganizationAdminAuditRule>();

        var ruleResult = sut.Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_ReturnsExpectedReasonForGivenNumberOfPATs()
    {
        var fixture = CreateFixture();

        var auditeeUserDescriptor = fixture.Create<string>();
        var auditee = fixture
            .Build<UserDto>()
            .OmitAutoProperties()
            .With(x => x.Descriptor, auditeeUserDescriptor)
            .Create();

        var rawAuditData = fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [
                fixture
                    .Build<GetUserEntitlementsByUserEntitlementIdResponseDto>()
                    .OmitAutoProperties()
                    .With(x => x.User, auditee)
                    .Create(),
            ])
            .With(
                x => x.UserGroupMemberships,
                new Dictionary<string, GroupDto[]>()
                {
                    {
                        auditeeUserDescriptor, []
                    }
                })
            .Create();
        fixture.Inject(rawAuditData);

        var sut = fixture.Create<UserOrganizationAdminAuditRule>();

        var ruleResult = sut.Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenUserIsOnlyInTheAdministratorSet_ReturnsUserIsOrganizationAdminReason()
    {
        // Reached through a nested group: the direct memberships do not name the administrators group.
        var fixture = CreateFixture();
        var auditee = fixture.Build<UserDto>().OmitAutoProperties().With(x => x.Descriptor, "aad.nested").Create();
        fixture.Inject(fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.OrganizationAdministratorDescriptors, ["aad.nested"])
            .With(x => x.UserGroupMemberships, new Dictionary<string, GroupDto[]>
            {
                { "aad.nested", [fixture.Build<GroupDto>().OmitAutoProperties().With(x => x.PrincipalName, "[org]\\Ops").Create()] },
            })
            .Create());

        var ruleResult = fixture.Create<UserOrganizationAdminAuditRule>().Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenAdministratorHasNoEntitlementEntry_ReturnsUserIsOrganizationAdminReason()
    {
        var fixture = CreateFixture();
        var auditee = fixture.Build<UserDto>().OmitAutoProperties().With(x => x.Descriptor, "aad.noentitlement").Create();
        fixture.Inject(fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [])
            .With(x => x.UserGroupMemberships, new Dictionary<string, GroupDto[]>())
            .With(x => x.OrganizationAdministratorDescriptors, ["aad.noentitlement"])
            .Create());

        var ruleResult = fixture.Create<UserOrganizationAdminAuditRule>().Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenDirectMemberHasNoEntitlementEntry_ReturnsUserIsOrganizationAdminReason()
    {
        var fixture = CreateFixture();
        var auditee = fixture.Build<UserDto>().OmitAutoProperties().With(x => x.Descriptor, "aad.direct").Create();
        fixture.Inject(fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UsersWithProjectEntitlements, [])
            .With(x => x.UserGroupMemberships, new Dictionary<string, GroupDto[]>
            {
                { "aad.direct", [fixture.Build<GroupDto>().OmitAutoProperties().With(x => x.PrincipalName, "[org]\\Project Collection Administrators").Create()] },
            })
            .Create());

        var ruleResult = fixture.Create<UserOrganizationAdminAuditRule>().Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenAdministratorSetNamesOthersOnly_ReturnsUserIsNotOrganizationAdminReason()
    {
        var fixture = CreateFixture();
        var auditee = fixture.Build<UserDto>().OmitAutoProperties().With(x => x.Descriptor, "aad.plain").Create();
        fixture.Inject(fixture
            .Build<RawAuditData>()
            .OmitAutoProperties()
            .With(x => x.UserGroupMemberships, new Dictionary<string, GroupDto[]>())
            .With(x => x.OrganizationAdministratorDescriptors, ["aad.someone-else"])
            .Create());

        var ruleResult = fixture.Create<UserOrganizationAdminAuditRule>().Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    private static Fixture CreateFixture()
    {
        return new Fixture();
    }
}