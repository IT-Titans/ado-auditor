using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Models;
using AdoExport.Client.Tests.Support;

using static AdoExport.Client.Tests.Support.AdoApiClientFactory;

namespace AdoExport.Client.Tests.AdoApi;

/// <summary>
/// Values that come from the user or from API answers are put into the path of a request. Whatever they
/// contain, they must stay one segment and must not change the host, the path or the query of the request.
/// </summary>
public class AdoApiClientRequestPathTests
{
    private const string ApiVersionQuery = "?api-version=7.1-preview.1";

    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly string[] HostileValues =
    [
        "a/b",
        "a\\b",
        "a?b=c",
        "a#b",
        "a b",
        "a%2Fb",
        "a%00b",
        "../x",
        "x/..",
        "x/../y",
        "..%2Fx",
        "a..b",
        "https://evil.example/x",
        "//evil.example/x",
        "a@evil.example",
        "a\nb",
        "ä",
    ];

    public static IEnumerable<string> HostileDescriptors() => HostileValues;

    private static StubHttpMessageHandler EmptyList() => StubHttpMessageHandler.Json("""{"count":0,"value":[]}""");

    // ---- descriptors and ids -------------------------------------------------------------

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task GetMemberships_keeps_the_descriptor_in_one_path_segment(string descriptor)
    {
        var handler = EmptyList();

        await Create(handler).GetMembershipsAsync(descriptor, Ct);

        AssertOnlyTheLastSegmentIsVariable(handler, "/contoso/_apis/graph/memberships/", descriptor, "vssps.dev.azure.com");
    }

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task GetSessionTokenDetails_keeps_the_descriptor_in_one_path_segment(string descriptor)
    {
        var handler = EmptyList();

        await Create(handler).GetSessionTokenDetailsForPersonalAccessTokenAsync(descriptor, null, Ct);

        AssertOnlyTheLastSegmentIsVariable(handler, "/contoso/_apis/tokenadmin/personalaccesstokens/", descriptor, "vssps.dev.azure.com");
    }

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task GetUserEntitlementsByUserId_keeps_the_id_in_one_path_segment(string id)
    {
        var handler = StubHttpMessageHandler.Json("""{"id":"e-1"}""");

        await Create(handler).GetUserEntitlementsByUserIdAsync(id, Ct);

        AssertOnlyTheLastSegmentIsVariable(handler, "/contoso/_apis/userentitlements/", id, "vsaex.dev.azure.com");
    }

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task GetOrganizationAdministratorDescriptors_keeps_the_group_descriptor_in_one_path_segment(string descriptor)
    {
        var handler = EmptyList();
        var group = new GroupDto { Descriptor = descriptor, PrincipalName = "[contoso]" + AdoApiClient.OrganizationAdministratorsGroupSuffix };

        await Create(handler).GetOrganizationAdministratorDescriptorsAsync([group], Ct);

        var request = handler.Requests.Single();
        var uri = new Uri(request.AbsoluteUri);
        uri.Host.Should().Be("vssps.dev.azure.com");
        uri.Segments.Should().HaveCount(6);
        uri.Segments[5].Should().Be(Uri.EscapeDataString(descriptor));
        uri.Query.Should().Be("?direction=down&depth=1&api-version=7.1-preview.1");
        uri.Fragment.Should().BeEmpty();
    }

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task MatchUsersWithGroupMemberships_keeps_the_user_descriptor_in_one_path_segment(string descriptor)
    {
        var handler = EmptyList();

        await Create(handler).MatchUsersWithGroupMembershipsAsync([new UserDto { Descriptor = descriptor }], [], Ct);

        AssertOnlyTheLastSegmentIsVariable(handler, "/contoso/_apis/graph/memberships/", descriptor, "vssps.dev.azure.com");
    }

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task GetSessionTokenDetails_for_users_keeps_the_user_descriptor_in_one_path_segment(string descriptor)
    {
        var handler = EmptyList();

        await Create(handler).GetSessionTokenDetailsForPersonalAccessTokenAsync([new UserDto { Descriptor = descriptor }], null, Ct);

        AssertOnlyTheLastSegmentIsVariable(handler, "/contoso/_apis/tokenadmin/personalaccesstokens/", descriptor, "vssps.dev.azure.com");
    }

    [Test]
    public async Task A_descriptor_with_a_slash_does_not_reach_the_next_segment_of_the_path()
    {
        var handler = EmptyList();

        await Create(handler).GetMembershipsAsync("a/b", Ct);

        handler.Requests.Single().AbsoluteUri.Should()
            .Be("https://vssps.dev.azure.com/contoso/_apis/graph/memberships/a%2Fb" + ApiVersionQuery);
    }

    [Test]
    public async Task A_descriptor_with_a_question_mark_and_a_hash_does_not_start_a_query_or_a_fragment()
    {
        var handler = EmptyList();

        await Create(handler).GetMembershipsAsync("a?x=1#y", Ct);

        var uri = new Uri(handler.Requests.Single().AbsoluteUri);
        uri.Query.Should().Be(ApiVersionQuery);
        uri.Fragment.Should().BeEmpty();
        uri.AbsolutePath.Should().Be("/contoso/_apis/graph/memberships/a%3Fx%3D1%23y");
    }

    [TestCase(".")]
    [TestCase("..")]
    public async Task A_descriptor_of_dots_is_refused_because_the_request_would_leave_its_path(string descriptor)
    {
        var handler = EmptyList();

        var act = () => Create(handler).GetMembershipsAsync(descriptor, Ct);

        await act.Should().ThrowAsync<ArgumentException>();
        handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task An_empty_descriptor_is_refused_without_a_request()
    {
        var handler = EmptyList();

        var act = () => Create(handler).GetMembershipsAsync(string.Empty, Ct);

        await act.Should().ThrowAsync<ArgumentException>();
        handler.Requests.Should().BeEmpty();
    }

    // ---- the organization ----------------------------------------------------------------

    [TestCaseSource(nameof(HostileDescriptors))]
    public async Task The_organization_stays_in_one_path_segment_and_the_host_stays_the_same(string organization)
    {
        var handler = EmptyList();

        await Create(handler, organization: organization).GetAllUsersAsync(Ct);

        var uri = new Uri(handler.Requests.Single().AbsoluteUri);
        uri.Host.Should().Be("vssps.dev.azure.com");
        uri.Scheme.Should().Be("https");
        uri.Segments.Should().HaveCount(5);
        uri.Segments[1].Should().Be(Uri.EscapeDataString(organization) + "/");
        uri.AbsolutePath.Should().EndWith("/_apis/graph/users");
        AssertQueryIsUntouched(uri);
        uri.Fragment.Should().BeEmpty();
    }

    [Test]
    public async Task Every_endpoint_escapes_the_organization()
    {
        const string organization = "a/b?c#d";
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse("""{"id":"e-1","count":0,"value":[]}"""));
        var sut = Create(handler, organization: organization);

        await sut.GetAllUsersAsync(Ct);
        await sut.GetAllGroupsAsync(Ct);
        await sut.SearchUserEntitlementsAsync(Ct);
        await sut.GetUserEntitlementsByUserIdAsync("e-1", Ct);
        await sut.GetMembershipsAsync("aad.x", Ct);
        await sut.GetSessionTokenDetailsForPersonalAccessTokenAsync("aad.x", null, Ct);

        handler.Requests.Should().HaveCount(6);
        handler.Requests.Select(r => new Uri(r.AbsoluteUri)).Should().OnlyContain(uri =>
            uri.AbsolutePath.StartsWith("/a%2Fb%3Fc%23d/_apis/", StringComparison.Ordinal)
            && uri.Fragment == string.Empty
            && uri.Host.EndsWith(".dev.azure.com", StringComparison.Ordinal));
    }

    [TestCase(".")]
    [TestCase("..")]
    [TestCase("")]
    [TestCase("  ")]
    public async Task An_organization_that_is_empty_or_made_of_dots_is_refused_without_a_request(string organization)
    {
        var handler = EmptyList();

        var act = () => Create(handler, organization: organization).GetAllUsersAsync(Ct);

        await act.Should().ThrowAsync<ArgumentException>();
        handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task A_plain_organization_and_descriptor_are_sent_unchanged()
    {
        var handler = EmptyList();

        await Create(handler, organization: "contoso-dev").GetMembershipsAsync("aad.AAAA-bbb_c", Ct);

        handler.Requests.Single().AbsoluteUri.Should()
            .Be("https://vssps.dev.azure.com/contoso-dev/_apis/graph/memberships/aad.AAAA-bbb_c" + ApiVersionQuery);
    }

    // ---- query values --------------------------------------------------------------------

    [Test]
    public async Task A_continuation_token_with_reserved_characters_stays_in_its_own_query_value()
    {
        const string token = "a&b=c#d/e?f+g";
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.JsonResponse(calls++ == 0
            ? $$"""{"count":0,"continuationToken":"{{token}}","value":[]}"""
            : """{"count":0,"value":[]}"""));

        await Create(handler).GetAllUsersAsync(Ct);

        var uri = new Uri(handler.Requests.Last().AbsoluteUri);
        uri.AbsolutePath.Should().Be("/contoso/_apis/graph/users");
        uri.Fragment.Should().BeEmpty();
        var query = uri.Query.TrimStart('?').Split('&');
        query.Should().HaveCount(2);
        Uri.UnescapeDataString(query[0]).Should().Be("continuationToken=" + token);
    }

    private static void AssertQueryIsUntouched(Uri uri)
    {
        // Only the parameters the client itself sends, so nothing from a path value has turned into one.
        string[] known = ["continuationToken", "isPublic", "direction", "depth", "api-version"];

        uri.Query.Should().StartWith("?").And.EndWith("api-version=7.1-preview.1");
        uri.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=')[0]).Should().OnlyContain(key => known.Contains(key));
    }

    private static void AssertOnlyTheLastSegmentIsVariable(StubHttpMessageHandler handler, string fixedPath, string value, string host)
    {
        var request = handler.Requests.Should().ContainSingle().Subject;
        var uri = new Uri(request.AbsoluteUri);

        uri.Scheme.Should().Be("https");
        uri.Host.Should().Be(host);
        uri.AbsolutePath.Should().Be(fixedPath + Uri.EscapeDataString(value));
        // The root, the fixed segments and exactly one for the value.
        uri.Segments.Should().HaveCount(fixedPath.Split('/', StringSplitOptions.RemoveEmptyEntries).Length + 2);
        AssertQueryIsUntouched(uri);
        uri.Fragment.Should().BeEmpty();
    }
}
