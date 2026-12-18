using System.Net;
using System.Text;

using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Errors;
using AdoExport.Client.AdoApi.Models;
using AdoExport.Client.Tests.Support;
using AdoExport.Common.Errors;

using FluentResults;

using Microsoft.Extensions.Logging.Abstractions;

using static AdoExport.Client.Tests.Support.AdoApiClientFactory;

namespace AdoExport.Client.Tests.AdoApi;

public class RetrieveAuditDataServiceTests
{
    private static RetrieveAuditDataService CreateService(IAdoApiClient client)
        => new(NullLogger<RetrieveAuditDataService>.Instance, client);

    private static HttpRequestException Http(HttpStatusCode? status) => new("boom", null, status);

    [Test]
    public void Constructor_rejects_null_dependencies()
    {
        FluentActions.Invoking(() => new RetrieveAuditDataService(null!, Mock.Of<IAdoApiClient>())).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new RetrieveAuditDataService(NullLogger<RetrieveAuditDataService>.Instance, null!)).Should().Throw<ArgumentNullException>();
    }

    // ---- error mapping: what the user ends up seeing ---------------------------------------

    [Test]
    public async Task Unauthorized_becomes_InvalidPatError()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(Http(HttpStatusCode.Unauthorized));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.IsFailed.Should().BeTrue();
        result.HasError<InvalidPatError>().Should().BeTrue();
        result.HasError<InsufficientRightsError>().Should().BeFalse();
        result.HasError<OrganizationNotFoundError>().Should().BeFalse();
    }

    [Test]
    public async Task Forbidden_becomes_InsufficientRightsError()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(Http(HttpStatusCode.Forbidden));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<InsufficientRightsError>().Should().BeTrue();
        result.HasError<InvalidPatError>().Should().BeFalse();
    }

    [Test]
    public async Task NotFound_becomes_OrganizationNotFoundError()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(Http(HttpStatusCode.NotFound));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<OrganizationNotFoundError>().Should().BeTrue();
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(null)]
    public async Task Other_http_failures_become_a_generic_failure_carrying_the_exception(HttpStatusCode? status)
    {
        var client = new Mock<IAdoApiClient>();
        var exception = Http(status);
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.IsFailed.Should().BeTrue();
        result.HasError<InvalidPatError>().Should().BeFalse();
        result.HasError<InsufficientRightsError>().Should().BeFalse();
        result.HasError<OrganizationNotFoundError>().Should().BeFalse();
        result.Errors.Single().Message.Should().Be("Failed gathering data for audit");
        result.Errors.Single().Should().BeOfType<ExceptionalError>().Which.Exception.Should().BeSameAs(exception);
    }

    [Test]
    public async Task An_incomplete_answer_becomes_IncompleteAnswerError_naming_the_member()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new IncompleteAnswerException("user", "descriptor"));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        var error = result.Errors.Should().ContainSingle().Which.Should().BeOfType<IncompleteAnswerError>().Which;
        error.Entry.Should().Be("user");
        error.Member.Should().Be("descriptor");
    }

    [TestCase(null, "aad.u", "userEntitlement", "id")]
    [TestCase("e-1", null, "userEntitlement", "user.descriptor")]
    public async Task An_entitlement_that_lacks_a_member_becomes_IncompleteAnswerError(string? id, string? userDescriptor, string entry, string member)
    {
        var user = new UserDto { Descriptor = "aad.u", MetaType = "member" };
        var entitlement = new UserEntitlementsDto
        {
            Id = id,
            User = userDescriptor is null ? null : new UserDto { Descriptor = userDescriptor },
        };
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ReturnsAsync([user]);
        client.Setup(c => c.GetAllGroupsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        client.Setup(c => c.GetOrganizationAdministratorDescriptorsAsync(It.IsAny<GroupDto[]>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        client.Setup(c => c.MatchUsersWithGroupMembershipsAsync(It.IsAny<UserDto[]>(), It.IsAny<GroupDto[]>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        client.Setup(c => c.SearchUserEntitlementsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([entitlement]);
        client.Setup(c => c.GetUserEntitlementsByUserIdsAsync(It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new GetUserEntitlementsByUserEntitlementIdResponseDto { Id = id, User = entitlement.User }]);
        client.Setup(c => c.GetSessionTokenDetailsForPersonalAccessTokenAsync(It.IsAny<UserDto[]>(), It.IsAny<bool?>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        var error = result.Errors.Should().ContainSingle().Which.Should().BeOfType<IncompleteAnswerError>().Which;
        error.Entry.Should().Be(entry);
        error.Member.Should().Be(member);
    }

    [Test]
    public async Task Cancellation_requested_by_the_caller_becomes_RequestWasCanceledError()
    {
        using var cts = new CancellationTokenSource();
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            });

        var result = await CreateService(client.Object).GetRawAuditDataAsync(cts.Token);

        result.RequestWasCanceled().Should().BeTrue();
    }

    [Test]
    public async Task A_timeout_becomes_AdoRequestTimedOutError_and_not_a_cancellation()
    {
        // HttpClient reports its own timeout as a TaskCanceledException while the caller's token is untouched.
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("http timeout", new TimeoutException()));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.IsFailed.Should().BeTrue();
        result.HasError<AdoRequestTimedOutError>().Should().BeTrue();
        result.RequestWasCanceled().Should().BeFalse();
    }

    [Test]
    public async Task A_timeout_from_the_real_client_reaches_the_user_as_AdoRequestTimedOutError()
    {
        var handler = new StubHttpMessageHandler(_ => throw new TaskCanceledException("timeout", new TimeoutException()));
        var client = Create(handler);

        var result = await CreateService(client).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<AdoRequestTimedOutError>().Should().BeTrue();
    }

    [Test]
    public async Task A_non_json_answer_becomes_InvalidPatError()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NonJsonResponseException(HttpStatusCode.OK, "text/html"));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<InvalidPatError>().Should().BeTrue();
        result.HasError<ExceptionalError>().Should().BeTrue("the cause stays attached for the log");
    }

    [Test]
    public async Task A_sign_in_page_from_the_real_client_reaches_the_user_as_InvalidPatError()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>Sign in</html>", Encoding.UTF8, "text/html"),
        });

        var result = await CreateService(Create(handler)).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<InvalidPatError>().Should().BeTrue();
    }

    [Test]
    public async Task A_lasting_429_becomes_AdoThrottledError_carrying_the_wait()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new AdoThrottledException(TimeSpan.FromSeconds(7)));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.IsFailed.Should().BeTrue();
        result.Errors.OfType<AdoThrottledError>().Should().ContainSingle().Which.RetryAfter.Should().Be(TimeSpan.FromSeconds(7));
        result.HasError<ExceptionalError>().Should().BeTrue("the cause stays attached for the log");
    }

    [Test]
    public async Task A_429_without_a_named_wait_becomes_AdoThrottledError_without_one()
    {
        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ThrowsAsync(Http(HttpStatusCode.TooManyRequests));

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.Errors.OfType<AdoThrottledError>().Should().ContainSingle().Which.RetryAfter.Should().BeNull();
    }

    [Test]
    public async Task A_lasting_429_from_the_real_client_reaches_the_user_as_AdoThrottledError()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(5));
            return response;
        });
        var client = CreateWithRetries(handler, new AdoApiConfiguration { MaxRetries = 1 });

        var result = await CreateService(client).GetRawAuditDataAsync(CancellationToken.None);

        result.Errors.OfType<AdoThrottledError>().Should().ContainSingle().Which.RetryAfter.Should().Be(TimeSpan.FromSeconds(5));
        handler.Requests.Should().HaveCount(2);
    }

    [Test]
    public async Task A_401_from_the_real_client_reaches_the_user_as_InvalidPatError()
    {
        // End to end through AdoApiClient: guards the link between EnsureSuccessStatusCode and the error mapping.
        var client = Create(StubHttpMessageHandler.Status(HttpStatusCode.Unauthorized));

        var result = await CreateService(client).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<InvalidPatError>().Should().BeTrue();
    }

    [Test]
    public async Task A_404_from_the_real_client_reaches_the_user_as_OrganizationNotFoundError()
    {
        var client = Create(StubHttpMessageHandler.Status(HttpStatusCode.NotFound));

        var result = await CreateService(client).GetRawAuditDataAsync(CancellationToken.None);

        result.HasError<OrganizationNotFoundError>().Should().BeTrue();
    }

    // ---- happy path ----------------------------------------------------------------------

    [Test]
    public async Task Gathers_and_partitions_the_audit_data()
    {
        var entitled = new UserDto { Descriptor = "aad.entitled", MetaType = "member" };
        var notEntitled = new UserDto { Descriptor = "aad.none", MetaType = "guest" };
        var agent = new UserDto { Descriptor = "svc.agent", MetaType = "agent" };
        UserDto[] allUsers = [entitled, notEntitled, agent];
        GroupDto[] groups = [new() { Descriptor = "vssgp.g" }];
        var memberships = new Dictionary<string, GroupDto[]> { [entitled.Descriptor] = groups };
        var administrators = new HashSet<string> { "aad.nested-admin" };
        var entitlementSummary = new UserEntitlementsDto { Id = "e-1", User = entitled };
        var entitlementDetail = new GetUserEntitlementsByUserEntitlementIdResponseDto { Id = "e-1", User = entitled };
        var privateToken = new SessionTokenWithUser { User = entitled, SessionToken = new SessionTokenDto { DisplayName = "priv", IsPublic = false } };
        var publicToken = new SessionTokenWithUser { User = notEntitled, SessionToken = new SessionTokenDto { DisplayName = "pub", IsPublic = true } };

        var client = new Mock<IAdoApiClient>();
        client.Setup(c => c.GetAllUsersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(allUsers);
        client.Setup(c => c.GetAllGroupsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(groups);
        client.Setup(c => c.GetOrganizationAdministratorDescriptorsAsync(groups, It.IsAny<CancellationToken>())).ReturnsAsync(administrators);
        client.Setup(c => c.MatchUsersWithGroupMembershipsAsync(allUsers, groups, It.IsAny<CancellationToken>())).ReturnsAsync(memberships);
        client.Setup(c => c.SearchUserEntitlementsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([entitlementSummary]);
        client.Setup(c => c.GetUserEntitlementsByUserIdsAsync(
                It.Is<string[]>(ids => ids.SequenceEqual(new[] { "e-1" })), It.IsAny<CancellationToken>()))
            .ReturnsAsync([entitlementDetail]);
        client.Setup(c => c.GetSessionTokenDetailsForPersonalAccessTokenAsync(
                It.IsAny<UserDto[]>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([privateToken, publicToken]);

        var result = await CreateService(client.Object).GetRawAuditDataAsync(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var data = result.Value;
        data.AllUsers.Should().Equal(allUsers);
        data.UserGroupMemberships.Should().BeSameAs(memberships);
        data.OrganizationAdministratorDescriptors.Should().BeSameAs(administrators);
        data.UsersWithProjectEntitlements.Should().Equal(entitlementDetail);
        data.PrivateSessionTokenDetailsWithUser.Select(t => t.SessionToken.DisplayName).Should().Equal("priv");
        data.PublicSessionTokenDetailsWithUser.Select(t => t.SessionToken.DisplayName).Should().Equal("pub");

        // Service accounts (agent) have no PATs worth auditing: only member and guest users are asked.
        client.Verify(c => c.GetSessionTokenDetailsForPersonalAccessTokenAsync(
            It.Is<UserDto[]>(users => users.SequenceEqual(new[] { entitled, notEntitled })),
            null,
            It.IsAny<CancellationToken>()), Times.Once);
    }
}