using System.Net;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json;

using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Models;
using AdoExport.Client.Tests.Support;

using Microsoft.Extensions.Logging.Abstractions;

using static AdoExport.Client.Tests.Support.AdoApiClientFactory;

namespace AdoExport.Client.Tests.AdoApi;

public class AdoApiClientTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly string[] TokenMaterialProperties = ["token", "alternateToken", "publicData", "claims"];

    [Test]
    public void Constructor_rejects_null_dependencies()
    {
        var factory = Mock.Of<IHttpClientFactory>();
        var config = Mock.Of<IClientConfigProvider>();

        var options = Microsoft.Extensions.Options.Options.Create(new AdoApiConfiguration());

        FluentActions.Invoking(() => new AdoApiClient(null!, factory, config, options)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new AdoApiClient(NullLogger<AdoApiClient>.Instance, null!, config, options)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new AdoApiClient(NullLogger<AdoApiClient>.Instance, factory, null!, options)).Should().Throw<ArgumentNullException>();
    }

    // ---- request construction -------------------------------------------------------------

    [Test]
    public async Task Requests_carry_basic_auth_built_from_the_configured_pat()
    {
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");
        var sut = Create(handler, pat: "abc123");

        await sut.GetAllUsersAsync(Ct);

        var request = handler.Requests.Single();
        request.AuthScheme.Should().Be("Basic");
        Encoding.ASCII.GetString(Convert.FromBase64String(request.AuthParameter!)).Should().Be("PAT:abc123");
    }

    [Test]
    public async Task Requests_send_json_accept_user_agent_and_suppress_the_login_redirect()
    {
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

        await Create(handler).GetAllUsersAsync(Ct);

        var request = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        request.Accept.Should().Equal("application/json");
        request.UserAgent.Should().Be("AdoAuditor.App");
        // Without this header Azure DevOps answers an invalid PAT with a 203 sign-in page instead of a 401.
        request.FedAuthRedirect.Should().Be("Suppress");
    }

    [Test]
    public async Task GetAllUsers_targets_the_graph_endpoint_of_the_organization()
    {
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

        await Create(handler, organization: "fabrikam").GetAllUsersAsync(Ct);

        handler.Requests.Single().Url.Should().StartWith("https://vssps.dev.azure.com/fabrikam/_apis/graph/users?")
            .And.Contain("api-version=7.1-preview.1");
    }

    [Test]
    public async Task GetUserEntitlementsByUserId_targets_the_vsaex_endpoint_with_the_id()
    {
        var handler = StubHttpMessageHandler.Json("""{"id":"e-1"}""");

        await Create(handler).GetUserEntitlementsByUserIdAsync("e-1", Ct);

        handler.Requests.Single().Url.Should()
            .Be("https://vsaex.dev.azure.com/contoso/_apis/userentitlements/e-1?api-version=7.1-preview.1");
    }

    [Test]
    public async Task SearchUserEntitlements_targets_the_vsaex_collection_endpoint()
    {
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

        await Create(handler).SearchUserEntitlementsAsync(Ct);

        handler.Requests.Single().Url.Should()
            .Be("https://vsaex.dev.azure.com/contoso/_apis/userentitlements?top=100&skip=0&api-version=7.1-preview.1");
    }

    [Test]
    public async Task GetMemberships_targets_the_membership_endpoint_of_the_descriptor()
    {
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

        await Create(handler).GetMembershipsAsync("aad.xyz", Ct);

        handler.Requests.Single().Url.Should()
            .Be("https://vssps.dev.azure.com/contoso/_apis/graph/memberships/aad.xyz?api-version=7.1-preview.1");
    }

    [TestCase(null, ExpectedResult = false)]
    [TestCase(true, ExpectedResult = true)]
    [TestCase(false, ExpectedResult = true)]
    public async Task<bool> GetSessionTokenDetails_sends_isPublic_only_when_given(bool? isPublic)
    {
        var handler = StubHttpMessageHandler.Json("""{"value":[]}""");

        await Create(handler).GetSessionTokenDetailsForPersonalAccessTokenAsync("aad.xyz", isPublic, Ct);

        var url = handler.Requests.Single().Url;
        url.Should().StartWith("https://vssps.dev.azure.com/contoso/_apis/tokenadmin/personalaccesstokens/aad.xyz?");
        if (isPublic.HasValue)
        {
            url.Should().Contain($"isPublic={isPublic.Value}");
        }

        return url.Contains("isPublic=");
    }

    // ---- deserialisation and paging -------------------------------------------------------

    [Test]
    public async Task GetUserEntitlementsByUserId_deserialises_the_full_entitlement()
    {
        const string json = """
            {
              "id": "e-1",
              "user": { "descriptor": "aad.AAAA", "displayName": "Ada", "metaType": "member" },
              "accessLevel": { "licenseDisplayName": "Basic", "status": "active" },
              "projectEntitlements": [
                { "projectRef": { "id": "p1", "name": "Alpha" }, "group": { "groupType": "projectContributor", "displayName": "Contributors" }, "assignmentSource": "unknown" }
              ]
            }
            """;

        var result = await Create(StubHttpMessageHandler.Json(json)).GetUserEntitlementsByUserIdAsync("e-1", Ct);

        result.Id.Should().Be("e-1");
        result.User!.DisplayName.Should().Be("Ada");
        result.AccessLevel!.Status.Should().Be("active");
        var project = result.ProjectEntitlements.Should().ContainSingle().Subject;
        project.ProjectReference!.Name.Should().Be("Alpha");
        project.Group!.GroupType.Should().Be("projectContributor");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task GetUserEntitlementsByUserId_rejects_blank_id_without_calling_the_api(string? id)
    {
        var handler = StubHttpMessageHandler.Json("{}");

        var act = () => Create(handler).GetUserEntitlementsByUserIdAsync(id!, Ct);

        await act.Should().ThrowAsync<ArgumentException>();
        handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task GetUserEntitlementsByUserIds_fetches_each_id()
    {
        var handler = new StubHttpMessageHandler(r =>
        {
            var id = r.Url[(r.Url.LastIndexOf('/') + 1)..r.Url.IndexOf('?')];
            return StubHttpMessageHandler.JsonResponse($$"""{"id":"{{id}}"}""");
        });

        var result = await Create(handler).GetUserEntitlementsByUserIdsAsync(["a", "b", "c"], Ct);

        result.Select(e => e.Id).Should().BeEquivalentTo(["a", "b", "c"]);
        handler.Requests.Should().HaveCount(3);
    }

    [Test]
    public async Task GetAllUsers_follows_the_continuation_token_until_it_is_exhausted()
    {
        var handler = new StubHttpMessageHandler(r => r.Url.Contains("continuationToken=page2")
            ? StubHttpMessageHandler.JsonResponse($$"""{"count":1,"value":[{{UserJson("aad.two")}}]}""")
            : StubHttpMessageHandler.JsonResponse($$"""{"count":1,"continuationToken":"page2","value":[{{UserJson("aad.one")}}]}"""));

        var users = await Create(handler).GetAllUsersAsync(Ct);

        users.Select(u => u.Descriptor).Should().Equal("aad.one", "aad.two");
        handler.Requests.Should().HaveCount(2);
        handler.Requests.First().Url.Should().NotContain("continuationToken=page");
        handler.Requests.Last().Url.Should().Contain("continuationToken=page2");
    }

    [Test]
    public async Task GetAllGroups_follows_the_continuation_token_until_it_is_exhausted()
    {
        var handler = new StubHttpMessageHandler(r => r.Url.Contains("continuationToken=g2")
            ? StubHttpMessageHandler.JsonResponse($$"""{"count":1,"value":[{{GroupJson("vssgp.two")}}]}""")
            : StubHttpMessageHandler.JsonResponse($$"""{"count":1,"continuationToken":"g2","value":[{{GroupJson("vssgp.one")}}]}"""));

        var groups = await Create(handler).GetAllGroupsAsync(Ct);

        groups.Select(g => g.Descriptor).Should().Equal("vssgp.one", "vssgp.two");
        handler.Requests.Should().HaveCount(2);
    }

    [Test]
    public async Task GetSessionTokenDetails_follows_the_continuation_token_and_maps_token_fields()
    {
        var handler = new StubHttpMessageHandler(r => r.Url.Contains("continuationToken=t2")
            ? StubHttpMessageHandler.JsonResponse("""{"value":[{"displayName":"second","isValid":false,"isPublic":true}]}""")
            : StubHttpMessageHandler.JsonResponse("""{"continuationToken":"t2","value":[{"displayName":"first","isValid":true,"isPublic":false,"validTo":"2027-01-01T00:00:00Z","scope":"app_token","targetAccounts":["acc-1"]}]}"""));

        var tokens = await Create(handler).GetSessionTokenDetailsForPersonalAccessTokenAsync("aad.x", null, Ct);

        tokens.Should().HaveCount(2);
        tokens[0].DisplayName.Should().Be("first");
        tokens[0].IsValid.Should().BeTrue();
        tokens[0].IsPublic.Should().BeFalse();
        tokens[0].Scope.Should().Be("app_token");
        tokens[0].ValidTo.Should().Be("2027-01-01T00:00:00Z");
        tokens[0].TargetAccounts.Should().Equal("acc-1");
        tokens[1].IsPublic.Should().BeTrue();
        tokens[1].IsValid.Should().BeFalse();
    }

    [Test]
    public async Task GetSessionTokenDetails_reads_a_response_with_token_material_but_does_not_keep_it()
    {
        const string json = """
            {"count":1,"value":[{
              "clientId":"client-1","accessId":"access-1","authorizationId":"auth-1","hostAuthorizationId":"host-1",
              "userId":"user-1","validFrom":"2026-01-01T00:00:00Z","validTo":"2027-01-01T00:00:00Z",
              "displayName":"ci-pipeline","scope":"vso.code","targetAccounts":["acc-1"],
              "token":"MARKER-TOKEN-7f3a","alternateToken":{"value":"MARKER-ALTERNATE-9c1d"},
              "isValid":true,"isPublic":false,
              "publicData":{"k":"MARKER-PUBLICDATA-2b8e"},"source":null,
              "claims":["MARKER-CLAIMS-4d6f"]}]}
            """;
        var ada = new UserDto { Descriptor = "aad.ada" };

        var result = await Create(StubHttpMessageHandler.Json(json)).GetSessionTokenDetailsForPersonalAccessTokenAsync([ada], null, Ct);

        result.Should().ContainSingle();
        var token = result[0].SessionToken;
        token.ClientId.Should().Be("client-1");
        token.DisplayName.Should().Be("ci-pipeline");
        token.Scope.Should().Be("vso.code");
        token.ValidTo.Should().Be("2027-01-01T00:00:00Z");
        token.TargetAccounts.Should().Equal("acc-1");
        token.IsValid.Should().BeTrue();

        // The audit data stays in the memory of the process as this object graph, so it is also written out
        // the way a serialiser would see it and searched for the markers and the property names.
        var auditData = new RawAuditData
        {
            UserGroupMemberships = new Dictionary<string, GroupDto[]>(),
            AllUsers = [ada],
            UsersWithProjectEntitlements = [],
            PrivateSessionTokenDetailsWithUser = result,
            PublicSessionTokenDetailsWithUser = [],
        };
        var serialised = JsonSerializer.Serialize(auditData);

        serialised.Should().Contain("ci-pipeline");
        serialised.Should().NotContain("MARKER-");
        foreach (var name in TokenMaterialProperties)
        {
            serialised.Should().NotContainEquivalentOf($"\"{name}\"");
        }
    }

    [Test]
    public void Session_token_types_have_no_member_that_could_hold_token_material()
    {
        Type[] types = [typeof(SessionTokenDto), typeof(SessionTokenWithUser), typeof(GetSessionTokenDetailsForPersonalAccessTokenResponseDto)];

        var properties = types.SelectMany(t => t.GetProperties()).ToArray();

        properties.Select(p => p.Name.ToLowerInvariant())
            .Should().NotContain(TokenMaterialProperties.Select(n => n.ToLowerInvariant()));
        properties.SelectMany(p => p.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), false))
            .Cast<System.Text.Json.Serialization.JsonPropertyNameAttribute>()
            .Select(a => a.Name)
            .Should().NotContain(TokenMaterialProperties);
        properties.Should().NotContain(p => p.IsDefined(typeof(System.Text.Json.Serialization.JsonExtensionDataAttribute), false));
    }

    [Test]
    public async Task GetSessionTokenDetails_for_users_attaches_the_owning_user_to_each_token()
    {
        var ada = new UserDto { Descriptor = "aad.ada" };
        var bob = new UserDto { Descriptor = "aad.bob" };
        var handler = new StubHttpMessageHandler(r => r.Url.Contains("/aad.ada?")
            ? StubHttpMessageHandler.JsonResponse("""{"value":[{"displayName":"ada-1"},{"displayName":"ada-2"}]}""")
            : StubHttpMessageHandler.JsonResponse("""{"value":[{"displayName":"bob-1"}]}"""));

        var result = await Create(handler).GetSessionTokenDetailsForPersonalAccessTokenAsync([ada, bob], null, Ct);

        result.Should().HaveCount(3);
        result.Where(t => t.User == ada).Select(t => t.SessionToken.DisplayName).Should().BeEquivalentTo(["ada-1", "ada-2"]);
        result.Where(t => t.User == bob).Select(t => t.SessionToken.DisplayName).Should().BeEquivalentTo(["bob-1"]);
    }

    [Test]
    public async Task SearchUserEntitlements_returns_the_value_array()
    {
        const string json = """{"count":1,"value":[{"id":"e-9","user":{"descriptor":"aad.nine"}}]}""";

        var result = await Create(StubHttpMessageHandler.Json(json)).SearchUserEntitlementsAsync(Ct);

        result.Should().ContainSingle().Which.Id.Should().Be("e-9");
        result[0].User!.Descriptor.Should().Be("aad.nine");
    }

    // Answers like the endpoint: `total` entries exist, and each answer is the slice that "top" and "skip" ask for.
    private static StubHttpMessageHandler EntitlementPages(int total, bool ignoreSkip = false)
        => new(r =>
        {
            var query = System.Web.HttpUtility.ParseQueryString(new Uri(r.Url).Query);
            var top = int.Parse(query["top"]!, System.Globalization.CultureInfo.InvariantCulture);
            var skip = ignoreSkip ? 0 : int.Parse(query["skip"]!, System.Globalization.CultureInfo.InvariantCulture);
            var entries = Enumerable.Range(skip, Math.Max(0, Math.Min(top, total - skip)))
                .Select(i => $$$"""{"id":"e-{{{i}}}","user":{"descriptor":"aad.{{{i}}}"}}""")
                .ToArray();
            return StubHttpMessageHandler.JsonResponse($$"""{"count":{{entries.Length}},"value":[{{string.Join(",", entries)}}]}""");
        });

    private static int[] SkipValues(StubHttpMessageHandler handler)
        => handler.Requests
            .Select(r => int.Parse(System.Web.HttpUtility.ParseQueryString(new Uri(r.Url).Query)["skip"]!, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();

    [Test]
    public async Task SearchUserEntitlements_reads_page_after_page_until_one_comes_back_short()
    {
        var handler = EntitlementPages(total: 203);

        var result = await Create(handler).SearchUserEntitlementsAsync(Ct);

        result.Select(e => e.Id).Should().Equal(Enumerable.Range(0, 203).Select(i => $"e-{i}"));
        SkipValues(handler).Should().Equal(0, 100, 200);
    }

    [Test]
    public async Task SearchUserEntitlements_asks_once_more_when_the_last_page_is_exactly_full()
    {
        var handler = EntitlementPages(total: 200);

        var result = await Create(handler).SearchUserEntitlementsAsync(Ct);

        result.Should().HaveCount(200);
        SkipValues(handler).Should().Equal(0, 100, 200);
    }

    [Test]
    public async Task SearchUserEntitlements_stops_when_the_endpoint_returns_the_same_page_again()
    {
        var handler = EntitlementPages(total: 500, ignoreSkip: true);

        var result = await Create(handler).SearchUserEntitlementsAsync(Ct);

        result.Select(e => e.Id).Should().Equal(Enumerable.Range(0, 100).Select(i => $"e-{i}"));
        handler.Requests.Should().HaveCount(2);
    }

    [Test]
    public async Task SearchUserEntitlements_stops_after_the_bound_and_keeps_what_it_found()
    {
        var pages = AdoApiClient.MaxUserEntitlementPages;
        var handler = EntitlementPages(total: (pages + 5) * AdoApiClient.UserEntitlementsPageSize);

        var result = await Create(handler).SearchUserEntitlementsAsync(Ct);

        result.Should().HaveCount(pages * AdoApiClient.UserEntitlementsPageSize);
        handler.Requests.Should().HaveCount(pages);
    }

    [Test]
    public async Task SearchUserEntitlements_treats_a_missing_value_array_as_an_empty_page()
    {
        var result = await Create(StubHttpMessageHandler.Json("""{"count":0}""")).SearchUserEntitlementsAsync(Ct);

        result.Should().BeEmpty();
    }

    [Test]
    public async Task SearchUserEntitlements_keeps_entries_without_an_id()
    {
        const string json = """{"count":2,"value":[{"user":{"descriptor":"aad.one"}},{"user":{"descriptor":"aad.two"}}]}""";

        var result = await Create(StubHttpMessageHandler.Json(json)).SearchUserEntitlementsAsync(Ct);

        result.Select(e => e.User!.Descriptor).Should().Equal("aad.one", "aad.two");
    }

    [Test]
    public async Task GetMemberships_returns_container_and_member_descriptors()
    {
        const string json = """{"count":1,"value":[{"containerDescriptor":"vssgp.c","memberDescriptor":"aad.m"}]}""";

        var result = await Create(StubHttpMessageHandler.Json(json)).GetMembershipsAsync("aad.m", Ct);

        var membership = result.Should().ContainSingle().Subject;
        membership.ContainerDescriptor.Should().Be("vssgp.c");
        membership.MemberDescriptor.Should().Be("aad.m");
    }

    [Test]
    public async Task MatchUsersWithGroupMemberships_maps_each_user_to_the_groups_it_belongs_to()
    {
        var ada = new UserDto { Descriptor = "aad.ada" };
        var bob = new UserDto { Descriptor = "aad.bob" };
        var admins = new GroupDto { Descriptor = "vssgp.admins" };
        var readers = new GroupDto { Descriptor = "vssgp.readers" };
        var handler = new StubHttpMessageHandler(r => r.Url.Contains("/aad.ada?")
            ? StubHttpMessageHandler.JsonResponse("""{"value":[{"containerDescriptor":"vssgp.admins"},{"containerDescriptor":"vssgp.unknown"}]}""")
            : StubHttpMessageHandler.JsonResponse("""{"value":[]}"""));

        var result = await Create(handler).MatchUsersWithGroupMembershipsAsync([ada, bob], [admins, readers], Ct);

        result.Keys.Should().BeEquivalentTo(["aad.ada", "aad.bob"]);
        result["aad.ada"].Should().Equal(admins);
        result["aad.bob"].Should().BeEmpty();
    }

    // ---- organization administrators ------------------------------------------------------

    private const string AdminsPrincipalName = "[contoso]\\Project Collection Administrators";

    private static GroupDto Group(string descriptor, string? principalName = null)
        => new() { Descriptor = descriptor, PrincipalName = principalName! };

    private static GroupDto AdminsGroup(string descriptor = "vssgp.admins") => Group(descriptor, AdminsPrincipalName);

    // Answers each group request with the members it is given; a group without an entry has no members.
    private static StubHttpMessageHandler MembersOf(Dictionary<string, string[]> membersByGroup)
        => new(r =>
        {
            var descriptor = new Uri(r.Url).Segments.Last();
            var members = membersByGroup.GetValueOrDefault(descriptor, []);
            var json = string.Join(",", members.Select(m => $$"""{"containerDescriptor":"{{descriptor}}","memberDescriptor":"{{m}}"}"""));
            return StubHttpMessageHandler.JsonResponse($$"""{"count":{{members.Length}},"value":[{{json}}]}""");
        });

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_asks_for_the_direct_members_of_the_group()
    {
        var handler = MembersOf(new() { ["vssgp.admins"] = ["aad.ada"] });

        await Create(handler).GetOrganizationAdministratorDescriptorsAsync([AdminsGroup()], Ct);

        handler.Requests.Single().Url.Should()
            .Be("https://vssps.dev.azure.com/contoso/_apis/graph/memberships/vssgp.admins?direction=down&depth=1&api-version=7.1-preview.1");
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_returns_direct_members()
    {
        var handler = MembersOf(new() { ["vssgp.admins"] = ["aad.ada", "aad.bob"] });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync([AdminsGroup(), Group("vssgp.readers")], Ct);

        result.Should().BeEquivalentTo(["aad.ada", "aad.bob"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_returns_a_user_reached_through_one_nested_group()
    {
        var handler = MembersOf(new()
        {
            ["vssgp.admins"] = ["aad.ada", "vssgp.ops"],
            ["vssgp.ops"] = ["aad.bob"],
        });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [AdminsGroup(), Group("vssgp.ops")], Ct);

        result.Should().BeEquivalentTo(["aad.ada", "aad.bob"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_returns_a_user_reached_through_two_nested_groups()
    {
        var handler = MembersOf(new()
        {
            ["vssgp.admins"] = ["vssgp.ops"],
            ["vssgp.ops"] = ["vssgp.oncall"],
            ["vssgp.oncall"] = ["aad.cleo"],
        });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [AdminsGroup(), Group("vssgp.ops"), Group("vssgp.oncall"), Group("vssgp.unrelated")], Ct);

        result.Should().BeEquivalentTo(["aad.cleo"]);
        // Walking down touches only the groups below the administrators group, not every group of the organization.
        handler.Requests.Select(r => new Uri(r.Url).Segments.Last()).Should()
            .BeEquivalentTo(["vssgp.admins", "vssgp.ops", "vssgp.oncall"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_terminates_on_a_cycle_of_groups_and_requests_each_group_once()
    {
        var handler = MembersOf(new()
        {
            ["vssgp.admins"] = ["vssgp.ops", "aad.ada"],
            ["vssgp.ops"] = ["vssgp.admins", "aad.bob"],
        });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [AdminsGroup(), Group("vssgp.ops")], Ct);

        result.Should().BeEquivalentTo(["aad.ada", "aad.bob"]);
        handler.Requests.Select(r => new Uri(r.Url).Segments.Last()).Should()
            .BeEquivalentTo(["vssgp.admins", "vssgp.ops"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_requests_a_group_once_when_it_is_reached_twice()
    {
        var handler = MembersOf(new()
        {
            ["vssgp.admins"] = ["vssgp.a", "vssgp.b"],
            ["vssgp.a"] = ["vssgp.shared"],
            ["vssgp.b"] = ["vssgp.shared"],
            ["vssgp.shared"] = ["aad.ada"],
        });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [AdminsGroup(), Group("vssgp.a"), Group("vssgp.b"), Group("vssgp.shared")], Ct);

        result.Should().BeEquivalentTo(["aad.ada"]);
        handler.Requests.Count(r => r.Url.Contains("/vssgp.shared?")).Should().Be(1);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_returns_members_that_are_neither_user_nor_group()
    {
        // A descriptor that is in neither /graph/users nor /graph/groups (seen for a service principal) still holds the rights.
        var handler = MembersOf(new() { ["vssgp.admins"] = ["svc.principal", "aad.ada"] });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync([AdminsGroup()], Ct);

        result.Should().BeEquivalentTo(["svc.principal", "aad.ada"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_walks_every_group_with_the_administrators_name()
    {
        var handler = MembersOf(new()
        {
            ["vssgp.admins1"] = ["aad.ada"],
            ["vssgp.admins2"] = ["aad.bob"],
        });

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [AdminsGroup("vssgp.admins1"), AdminsGroup("vssgp.admins2")], Ct);

        result.Should().BeEquivalentTo(["aad.ada", "aad.bob"]);
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_without_an_administrators_group_returns_nothing_and_sends_no_request()
    {
        var handler = MembersOf([]);

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(
            [Group("vssgp.readers", "[contoso]\\Readers"), Group("vssgp.noname"), Group("vssgp.lookalike", "[contoso]\\Project Collection Administrators 2")], Ct);

        result.Should().BeEmpty();
        handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_stops_after_the_bound_and_keeps_what_it_found()
    {
        // A chain deeper than the bound allows; every group also has one direct user.
        var limit = AdoApiClient.MaxGroupsVisitedForOrganizationAdministrators;
        var groups = Enumerable.Range(0, limit + 50)
            .Select(i => i == 0 ? AdminsGroup("vssgp.g0") : Group($"vssgp.g{i}"))
            .ToArray();
        var members = Enumerable.Range(0, limit + 50)
            .ToDictionary(i => $"vssgp.g{i}", i => new[] { $"aad.u{i}", $"vssgp.g{i + 1}" });
        var handler = MembersOf(members);

        var result = await Create(handler).GetOrganizationAdministratorDescriptorsAsync(groups, Ct);

        handler.Requests.Should().HaveCount(limit);
        result.Should().Contain($"aad.u{limit - 1}").And.NotContain($"aad.u{limit}");
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_with_a_json_null_body_is_reported_as_SerializationException()
    {
        var sut = Create(StubHttpMessageHandler.Json("null"));

        await FluentActions.Awaiting(() => sut.GetOrganizationAdministratorDescriptorsAsync([AdminsGroup()], Ct))
            .Should().ThrowAsync<SerializationException>();
    }

    [Test]
    public async Task GetOrganizationAdministratorDescriptors_rejects_null_groups()
    {
        var sut = Create(StubHttpMessageHandler.Json("{}"));

        await FluentActions.Awaiting(() => sut.GetOrganizationAdministratorDescriptorsAsync(null!, Ct))
            .Should().ThrowAsync<ArgumentNullException>();
    }

    // ---- failure modes --------------------------------------------------------------------

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    public async Task Failing_status_code_surfaces_as_HttpRequestException_carrying_that_status(HttpStatusCode status)
    {
        var sut = Create(StubHttpMessageHandler.Status(status));

        var act = () => sut.GetAllUsersAsync(Ct);

        (await act.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(status);
    }

    [Test]
    public async Task Unauthorized_inside_a_parallel_fan_out_keeps_its_status_code()
    {
        var sut = Create(StubHttpMessageHandler.Status(HttpStatusCode.Unauthorized));

        var act = () => sut.GetUserEntitlementsByUserIdsAsync(["a", "b", "c"], Ct);

        (await act.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- members the audit cannot go on without -----------------------------------------------

    [Test]
    public async Task An_envelope_without_a_value_array_is_reported_as_SerializationException()
    {
        var sut = Create(StubHttpMessageHandler.Json("""{"count":0}"""));

        await FluentActions.Awaiting(() => sut.GetAllUsersAsync(Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetAllGroupsAsync(Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetMembershipsAsync("aad.x", Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync("aad.x", null, Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetOrganizationAdministratorDescriptorsAsync([AdminsGroup()], Ct)).Should().ThrowAsync<SerializationException>();
    }

    [Test]
    public async Task A_user_without_a_descriptor_is_reported_as_an_incomplete_answer_when_its_tokens_are_requested()
    {
        var sut = Create(StubHttpMessageHandler.Json("""{"value":[]}"""));

        var thrown = (await FluentActions.Awaiting(() => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync([new UserDto()], null, Ct))
            .Should().ThrowAsync<IncompleteAnswerException>()).Which;

        thrown.Entry.Should().Be("user");
        thrown.Member.Should().Be("descriptor");
    }

    [Test]
    public async Task A_user_without_a_descriptor_is_reported_as_an_incomplete_answer_when_its_memberships_are_requested()
    {
        var sut = Create(StubHttpMessageHandler.Json("""{"value":[]}"""));

        var thrown = (await FluentActions.Awaiting(() => sut.MatchUsersWithGroupMembershipsAsync([new UserDto()], [], Ct))
            .Should().ThrowAsync<IncompleteAnswerException>()).Which;

        thrown.Entry.Should().Be("user");
        thrown.Member.Should().Be("descriptor");
    }

    [Test]
    public async Task A_group_without_a_descriptor_is_reported_as_an_incomplete_answer_when_the_administrators_are_collected()
    {
        var sut = Create(StubHttpMessageHandler.Json("""{"value":[]}"""));

        var thrown = (await FluentActions.Awaiting(() => sut.GetOrganizationAdministratorDescriptorsAsync([new GroupDto()], Ct))
            .Should().ThrowAsync<IncompleteAnswerException>()).Which;

        thrown.Entry.Should().Be("group");
        thrown.Member.Should().Be("descriptor");
    }

    [Test]
    public async Task A_membership_without_a_member_descriptor_is_reported_as_an_incomplete_answer()
    {
        var sut = Create(StubHttpMessageHandler.Json("""{"count":1,"value":[{"containerDescriptor":"vssgp.admins"}]}"""));

        var thrown = (await FluentActions.Awaiting(() => sut.GetOrganizationAdministratorDescriptorsAsync([AdminsGroup()], Ct))
            .Should().ThrowAsync<IncompleteAnswerException>()).Which;

        thrown.Entry.Should().Be("membership");
        thrown.Member.Should().Be("memberDescriptor");
    }

    [Test]
    public async Task Json_null_body_is_reported_as_SerializationException()
    {
        var sut = Create(StubHttpMessageHandler.Json("null"));

        await FluentActions.Awaiting(() => sut.GetAllUsersAsync(Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetAllGroupsAsync(Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.SearchUserEntitlementsAsync(Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetMembershipsAsync("d", Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetUserEntitlementsByUserIdAsync("d", Ct)).Should().ThrowAsync<SerializationException>();
        await FluentActions.Awaiting(() => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync("d", null, Ct)).Should().ThrowAsync<SerializationException>();
    }

    [Test]
    public async Task Non_json_body_with_success_status_throws_NonJsonResponseException()
    {
        // What Azure DevOps sends for an unauthenticated call when the sign-in redirect is not suppressed.
        var sut = Create(StubHttpMessageHandler.Json("<html>Sign in</html>", HttpStatusCode.NonAuthoritativeInformation));

        var exception = (await FluentActions.Awaiting(() => sut.GetAllUsersAsync(Ct)).Should().ThrowAsync<NonJsonResponseException>()).Which;

        exception.StatusCode.Should().Be(HttpStatusCode.NonAuthoritativeInformation);
        exception.Message.Should().NotContain("Sign in", "the body must not reach a log");
    }

    [TestCase("text/html", "<html>Sign in</html>")]
    [TestCase("text/plain", "{\"value\":[]}")]
    [TestCase("application/xml", "<a/>")]
    [TestCase("application/json", "  \r\n<!DOCTYPE html><html></html>")]
    public async Task Answers_that_are_not_json_are_told_apart_by_content_type_and_by_markup(string mediaType, string body)
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, mediaType),
        });
        var sut = Create(handler);

        var exception = (await FluentActions.Awaiting(() => sut.GetAllGroupsAsync(Ct)).Should().ThrowAsync<NonJsonResponseException>()).Which;

        exception.MediaType.Should().Be(mediaType);
    }

    [TestCase("application/json")]
    [TestCase("APPLICATION/JSON")]
    [TestCase("application/vnd.example+json")]
    [TestCase(null)]
    public async Task Json_answers_pass_whatever_the_casing_or_the_suffix_of_the_content_type(string? mediaType)
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = mediaType is null
                ? new ByteArrayContent(Encoding.UTF8.GetBytes("""{"count":0,"value":[]}"""))
                : new StringContent("""{"count":0,"value":[]}""", Encoding.UTF8, mediaType),
        });
        var sut = Create(handler);

        var groups = await sut.GetAllGroupsAsync(Ct);

        groups.Should().BeEmpty();
    }

    // ---- throttling -------------------------------------------------------------------------------

    private static HttpResponseMessage Throttled(int? retryAfterSeconds = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (retryAfterSeconds is not null)
        {
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(retryAfterSeconds.Value));
        }

        return response;
    }

    [Test]
    public async Task A_429_followed_by_a_200_succeeds_through_the_retry_handler()
    {
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ => Interlocked.Increment(ref calls) == 1
            ? Throttled(retryAfterSeconds: 2)
            : StubHttpMessageHandler.JsonResponse($$"""{"count":1,"value":[{{UserJson("aad.one")}}]}"""));
        var waits = new List<TimeSpan>();
        var sut = CreateWithRetries(handler, delay: (wait, _) =>
        {
            waits.Add(wait);
            return Task.CompletedTask;
        });

        var users = await sut.GetAllUsersAsync(Ct);

        users.Select(u => u.Descriptor).Should().Equal("aad.one");
        handler.Requests.Should().HaveCount(2);
        waits.Should().Equal(TimeSpan.FromSeconds(2));
        handler.Requests.Select(r => r.AuthParameter).Distinct().Should().ContainSingle("the retry carries the credentials again");
    }

    [Test]
    public async Task A_lasting_429_is_thrown_with_the_wait_Azure_DevOps_named()
    {
        var handler = new StubHttpMessageHandler(_ => Throttled(retryAfterSeconds: 7));
        var sut = CreateWithRetries(handler, new AdoApiConfiguration { MaxRetries = 2 });

        var exception = (await FluentActions.Awaiting(() => sut.GetAllUsersAsync(Ct)).Should().ThrowAsync<AdoThrottledException>()).Which;

        exception.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        exception.RetryAfter.Should().Be(TimeSpan.FromSeconds(7));
        handler.Requests.Should().HaveCount(3);
    }

    [Test]
    public async Task A_429_without_Retry_After_is_thrown_without_a_wait()
    {
        var sut = Create(StubHttpMessageHandler.Status(HttpStatusCode.TooManyRequests));

        var exception = (await FluentActions.Awaiting(() => sut.GetAllUsersAsync(Ct)).Should().ThrowAsync<AdoThrottledException>()).Which;

        exception.RetryAfter.Should().BeNull();
    }

    [Test]
    public async Task A_429_does_not_end_a_parallel_fan_out_when_the_retry_succeeds()
    {
        var throttledOnce = new HashSet<string>();
        var handler = new StubHttpMessageHandler(r =>
        {
            var id = r.Url[(r.Url.LastIndexOf('/') + 1)..r.Url.IndexOf('?')];
            lock (throttledOnce)
            {
                if (throttledOnce.Add(id))
                {
                    return Throttled(retryAfterSeconds: 1);
                }
            }

            return StubHttpMessageHandler.JsonResponse($$"""{"id":"{{id}}"}""");
        });
        var sut = CreateWithRetries(handler);

        var result = await sut.GetUserEntitlementsByUserIdsAsync(["a", "b", "c", "d"], Ct);

        result.Select(e => e.Id).Should().BeEquivalentTo(["a", "b", "c", "d"]);
    }

    // ---- cancellation -----------------------------------------------------------------------------

    private static readonly UserDto[] SomeUsers = [new() { Descriptor = "aad.ada" }, new() { Descriptor = "aad.bob" }];

    private static readonly GroupDto[] SomeGroups = [new() { Descriptor = "vssgp.admins", PrincipalName = AdminsPrincipalName }];

    private static IEnumerable<TestCaseData> CancellableCalls()
    {
        yield return Call("GetUserEntitlementsByUserId", (sut, ct) => sut.GetUserEntitlementsByUserIdAsync("a", ct));
        yield return Call("GetUserEntitlementsByUserIds", (sut, ct) => sut.GetUserEntitlementsByUserIdsAsync(["a", "b"], ct));
        yield return Call("GetAllUsers", (sut, ct) => sut.GetAllUsersAsync(ct));
        yield return Call("GetAllGroups", (sut, ct) => sut.GetAllGroupsAsync(ct));
        yield return Call("GetSessionTokenDetails", (sut, ct) => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync("aad.x", null, ct));
        yield return Call("GetSessionTokenDetailsForUsers", (sut, ct) => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync(SomeUsers, null, ct));
        yield return Call("SearchUserEntitlements", (sut, ct) => sut.SearchUserEntitlementsAsync(ct));
        yield return Call("GetMemberships", (sut, ct) => sut.GetMembershipsAsync("aad.x", ct));
        yield return Call("MatchUsersWithGroupMemberships", (sut, ct) => sut.MatchUsersWithGroupMembershipsAsync(SomeUsers, SomeGroups, ct));
        yield return Call("GetOrganizationAdministratorDescriptors", (sut, ct) => sut.GetOrganizationAdministratorDescriptorsAsync(SomeGroups, ct));

        static TestCaseData Call(string name, Func<AdoApiClient, CancellationToken, Task> call)
            => new TestCaseData(call).SetName($"A_cancelled_token_ends_the_running_request({name})");
    }


    // Only the loops check the token themselves. A single request leaves that to the HTTP handler, which a stub does not do.
    private static IEnumerable<TestCaseData> FanOutCancellableCalls()
    {
        yield return Call("GetUserEntitlementsByUserIds", (sut, ct) => sut.GetUserEntitlementsByUserIdsAsync(["a", "b"], ct));
        yield return Call("GetSessionTokenDetailsForUsers", (sut, ct) => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync(SomeUsers, null, ct));
        yield return Call("MatchUsersWithGroupMemberships", (sut, ct) => sut.MatchUsersWithGroupMembershipsAsync(SomeUsers, SomeGroups, ct));

        static TestCaseData Call(string name, Func<AdoApiClient, CancellationToken, Task> call)
            => new TestCaseData(call).SetName($"A_token_that_is_cancelled_beforehand_sends_nothing({name})");
    }
    [TestCaseSource(nameof(CancellableCalls))]
    public async Task A_cancelled_token_ends_the_running_request(Func<AdoApiClient, CancellationToken, Task> call)
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new DelegateHandler(async (_, token) =>
        {
            started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                observed.TrySetResult(true);
                throw;
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = Create(handler);

        var running = call(sut, cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await cts.CancelAsync();

        await FluentActions.Awaiting(() => running).Should().ThrowAsync<OperationCanceledException>();
        (await observed.Task.WaitAsync(TimeSpan.FromSeconds(10))).Should().BeTrue("the token has to reach HttpClient.GetAsync");
    }

    [TestCaseSource(nameof(FanOutCancellableCalls))]
    public async Task A_token_that_is_cancelled_beforehand_sends_nothing(Func<AdoApiClient, CancellationToken, Task> call)
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var handler = StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

        await FluentActions.Awaiting(() => call(Create(handler), cts.Token)).Should().ThrowAsync<OperationCanceledException>();

        handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task Cancelling_in_the_middle_of_a_fan_out_stops_sending_requests()
    {
        using var cts = new CancellationTokenSource();
        var users = Enumerable.Range(0, 50).Select(i => new UserDto { Descriptor = $"aad.u{i}" }).ToArray();
        var handler = new StubHttpMessageHandler(_ =>
        {
            cts.Cancel();
            return StubHttpMessageHandler.JsonResponse("""{"value":[]}""");
        });
        var sut = Create(handler, configuration: new AdoApiConfiguration { MaxDegreeOfParallelism = 2 });

        await FluentActions.Awaiting(() => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync(users, null, cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();

        handler.Requests.Count.Should().BeLessThan(users.Length, "the audited organization must not keep receiving requests");
    }

    [Test]
    public async Task Cancelling_while_the_retry_handler_waits_ends_the_call_without_another_request()
    {
        using var cts = new CancellationTokenSource();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new StubHttpMessageHandler(_ => Throttled(retryAfterSeconds: 1));
        var sut = CreateWithRetries(handler, delay: (_, token) =>
        {
            waiting.SetResult();
            return Task.Delay(Timeout.Infinite, token);
        });

        var running = sut.GetAllUsersAsync(cts.Token);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await cts.CancelAsync();

        await FluentActions.Awaiting(() => running).Should().ThrowAsync<OperationCanceledException>();
        handler.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task A_timeout_of_the_http_client_stays_distinguishable_from_a_cancellation_by_the_caller()
    {
        using var handler = new DelegateHandler((_, _) => throw new TaskCanceledException("timeout", new TimeoutException()));
        var sut = Create(handler);
        using var cts = new CancellationTokenSource();

        var exception = (await FluentActions.Awaiting(() => sut.GetAllUsersAsync(cts.Token)).Should().ThrowAsync<OperationCanceledException>()).Which;

        cts.IsCancellationRequested.Should().BeFalse();
        exception.InnerException.Should().BeOfType<TimeoutException>();
    }

    // ---- concurrency ------------------------------------------------------------------------------

    private static IEnumerable<TestCaseData> FanOuts()
    {
        yield return FanOut("GetUserEntitlementsByUserIds", (sut, ids, ct) => sut.GetUserEntitlementsByUserIdsAsync(ids, ct), url => url.Contains("/userentitlements/", StringComparison.Ordinal)
            ? """{"id":"x"}"""
            : "{}");
        yield return FanOut("GetSessionTokenDetailsForUsers", (sut, ids, ct) => sut.GetSessionTokenDetailsForPersonalAccessTokenAsync(ids.Select(id => new UserDto { Descriptor = id }).ToArray(), null, ct), _ => """{"value":[]}""");
        yield return FanOut("MatchUsersWithGroupMemberships", (sut, ids, ct) => sut.MatchUsersWithGroupMembershipsAsync(ids.Select(id => new UserDto { Descriptor = id }).ToArray(), [], ct), _ => """{"value":[]}""");

        static TestCaseData FanOut(string name, Func<AdoApiClient, string[], CancellationToken, Task> call, Func<string, string> body)
            => new TestCaseData(call, body).SetName($"No_more_requests_are_in_flight_than_configured({name})");
    }

    [TestCaseSource(nameof(FanOuts))]
    public async Task No_more_requests_are_in_flight_than_configured(Func<AdoApiClient, string[], CancellationToken, Task> call, Func<string, string> body)
    {
        const int limit = 3;
        var probe = new ConcurrencyProbe(saturation: limit);
        var handler = new DelegateHandler(async (request, _) =>
        {
            await probe.EnterAsync();
            return StubHttpMessageHandler.JsonResponse(body(request.RequestUri!.ToString()));
        });
        var sut = Create(handler, configuration: new AdoApiConfiguration { MaxDegreeOfParallelism = limit });
        var ids = Enumerable.Range(0, 24).Select(i => $"aad.u{i}").ToArray();

        await call(sut, ids, Ct);

        probe.Saturated.Should().BeTrue("the configured number of requests should really run side by side");
        probe.Peak.Should().Be(limit);
    }

    [Test]
    public async Task The_degree_of_parallelism_follows_the_configuration()
    {
        var probe = new ConcurrencyProbe(saturation: 1);
        var handler = new DelegateHandler(async (_, _) =>
        {
            await probe.EnterAsync();
            return StubHttpMessageHandler.JsonResponse("""{"value":[]}""");
        });
        var sut = Create(handler, configuration: new AdoApiConfiguration { MaxDegreeOfParallelism = 1 });
        var users = Enumerable.Range(0, 8).Select(i => new UserDto { Descriptor = $"aad.u{i}" }).ToArray();

        await sut.GetSessionTokenDetailsForPersonalAccessTokenAsync(users, null, Ct);

        probe.Peak.Should().Be(1);
    }

    [Test]
    public void The_default_degree_of_parallelism_is_small_but_not_one()
    {
        new AdoApiConfiguration().MaxDegreeOfParallelism.Should().BeInRange(2, 8);
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request, cancellationToken);
    }
}