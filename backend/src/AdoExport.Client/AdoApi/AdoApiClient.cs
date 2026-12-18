using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json;

using AdoExport.Client.AdoApi.Helpers;
using AdoExport.Client.AdoApi.Http;
using AdoExport.Client.AdoApi.Models;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// ReSharper disable ConvertClosureToMethodGroup

namespace AdoExport.Client.AdoApi;

public sealed class AdoApiClient : IAdoApiClient
{
    /// <summary>
    /// Suffix of the principal name of the group that makes its members administrators of the organization.
    /// </summary>
    public const string OrganizationAdministratorsGroupSuffix = "\\Project Collection Administrators";

    /// <summary>
    /// Upper bound for the groups walked below the administrators group. Azure DevOps only returns one nesting
    /// level per request, so this keeps a pathological organization from turning into an unbounded request chain.
    /// </summary>
    public const int MaxGroupsVisitedForOrganizationAdministrators = 300;

    /// <summary>
    /// Number of user entitlements asked for per request. The endpoint does not have to return every entry in
    /// one answer, so the list is read in pages until one comes back short.
    /// </summary>
    public const int UserEntitlementsPageSize = 100;

    /// <summary>
    /// Upper bound for the pages of user entitlements, so that an endpoint that keeps answering with full pages
    /// cannot turn into an unbounded request chain.
    /// </summary>
    public const int MaxUserEntitlementPages = 1000;

    /// <summary>
    /// Name of the HTTP client that carries the requests to Azure DevOps. It is registered with the retry
    /// handler for throttled requests.
    /// </summary>
    public const string HttpClientName = "AzureDevOps";

    private const string ApiVersion = "7.1-preview.1";

    private readonly ILogger _logger;

    private readonly IHttpClientFactory _clientFactory;

    private readonly IClientConfigProvider _clientConfigProvider;

    private readonly AdoApiConfiguration _configuration;

    public AdoApiClient(
        ILogger<AdoApiClient> logger,
        IHttpClientFactory clientFactory,
        IClientConfigProvider clientConfigProvider,
        IOptions<AdoApiConfiguration> options)
    {
        Guard.IsNotNull(logger);
        Guard.IsNotNull(clientFactory);
        Guard.IsNotNull(clientConfigProvider);
        Guard.IsNotNull(options);

        _logger = logger;
        _clientFactory = clientFactory;
        _clientConfigProvider = clientConfigProvider;
        _configuration = options.Value;
    }

    /// <inheritdoc />
    public async Task<GetUserEntitlementsByUserEntitlementIdResponseDto> GetUserEntitlementsByUserIdAsync(string userEntitlementId, CancellationToken cancellationToken)
    {
        Guard.IsNotNullOrWhiteSpace(userEntitlementId);

        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        _logger.LogTrace("Requesting user entitlements for user id {UserId}", userEntitlementId);

        var responseContent = await RequestAsync(
            QueryHelpers.BuildUrlWithQueryString(
                $"https://vsaex.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/userentitlements/{UrlSegment.Escape(userEntitlementId)}",
                new Dictionary<string, string?>
                {
                    { "api-version", ApiVersion},
                }),
            cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.Deserialize<GetUserEntitlementsByUserEntitlementIdResponseDto>(responseContent) ??
               throw new SerializationException($"Failed to deserialize user entitlements for user id '{userEntitlementId}'");
    }

    /// <inheritdoc />
    public async Task<GetUserEntitlementsByUserEntitlementIdResponseDto[]> GetUserEntitlementsByUserIdsAsync(string[] userEntitlementIds, CancellationToken cancellationToken)
    {
        var entitlements = new ConcurrentQueue<GetUserEntitlementsByUserEntitlementIdResponseDto>();
        await Parallel.ForEachAsync(userEntitlementIds, CreateParallelOptions(cancellationToken), async (userEntitlementId, token) =>
            {
                // Get User entitlements for a specific user using the userId -> contains a list of projectEntitlements and groupAssignments
                var userEntitlements = await GetUserEntitlementsByUserIdAsync(userEntitlementId, token)
                    .ConfigureAwait(false);

                entitlements.Enqueue(userEntitlements);
            })
            .ConfigureAwait(false);

        return entitlements.ToArray();
    }

    /// <inheritdoc />
    public async Task<UserDto[]> GetAllUsersAsync(CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        _logger.LogTrace("Requesting all users");

        var users = new List<UserDto>();

        string? continuationToken = null;
        do
        {
            _logger.LogTrace("Requesting all users {WithOrWithout} continuationToken", (string.IsNullOrWhiteSpace(continuationToken) ? "without" : "with"));

            var responseContent = await RequestAsync(
                     QueryHelpers.BuildUrlWithQueryString(
                         $"https://vssps.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/graph/users",
                         new Dictionary<string, string?>
                         {
                             { "continuationToken", continuationToken },
                             { "api-version", ApiVersion},
                         }),
                     cancellationToken)
                .ConfigureAwait(false);

            var allUsersResponse = JsonSerializer.Deserialize<GetAllUsersResponseDto>(responseContent) ??
                                   throw new SerializationException("Failed to deserialize all users");

            users.AddRange(allUsersResponse.Value ?? throw new SerializationException("Failed to deserialize the users"));
            continuationToken = allUsersResponse.ContinuationToken;
        } while (string.IsNullOrEmpty(continuationToken) == false);

        return users.ToArray();
    }

    /// <inheritdoc />
    public async Task<SessionTokenDto[]> GetSessionTokenDetailsForPersonalAccessTokenAsync(string subjectDescriptor, bool? isPublic, CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        _logger.LogTrace("Requesting Session Token Details for Personal Access Token for subject descriptor {SubjectDescriptor}", subjectDescriptor);
        var sessionTokens = new List<SessionTokenDto>();

        string? continuationToken = null;
        do
        {
            _logger.LogTrace("Requesting all {PublicOrPrivate} session token details {WithOrWithout} continuationToken", (isPublic.HasValue == false ? "all" : isPublic.Value ? "public" : "private"), (string.IsNullOrWhiteSpace(continuationToken) ? "without" : "with"));

            var queryParams = new Dictionary<string, string?>
            {
                { "continuationToken", continuationToken },
                { "api-version", ApiVersion },
            };

            if (isPublic.HasValue)
            {
                queryParams.Add("isPublic", isPublic.ToString());
            }

            var responseContent = await RequestAsync(
                    QueryHelpers.BuildUrlWithQueryString(
                        $"https://vssps.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/tokenadmin/personalaccesstokens/{UrlSegment.Escape(subjectDescriptor)}",
                        queryParams),
                            cancellationToken)
                .ConfigureAwait(false);

            var allSessionTokensResponse = JsonSerializer.Deserialize<GetSessionTokenDetailsForPersonalAccessTokenResponseDto>(responseContent) ??
                                           throw new SerializationException("Failed to deserialize all session token details");

            sessionTokens.AddRange(allSessionTokensResponse.Value ?? throw new SerializationException("Failed to deserialize the session tokens"));

            continuationToken = allSessionTokensResponse.ContinuationToken;
        } while (string.IsNullOrEmpty(continuationToken) == false);
        return sessionTokens.OfType<SessionTokenDto>().ToArray();
    }

    /// <inheritdoc />
    public async Task<SessionTokenWithUser[]> GetSessionTokenDetailsForPersonalAccessTokenAsync(UserDto[] users, bool? isPublic, CancellationToken cancellationToken)
    {
        var sessionTokenDetails = new ConcurrentQueue<SessionTokenWithUser>();
        await Parallel.ForEachAsync(users, CreateParallelOptions(cancellationToken), async (user, token) =>
            {
                // Get User entitlements for a specific user using the userId -> contains a list of projectEntitlements and groupAssignments
                var sessionTokenDetailsResponse = await GetSessionTokenDetailsForPersonalAccessTokenAsync(RequiredMember.Text(user.Descriptor, "user", "descriptor"), isPublic, token)
                    .ConfigureAwait(false);

                foreach (var sessionTokenDetail in sessionTokenDetailsResponse)
                {
                    sessionTokenDetails.Enqueue(new SessionTokenWithUser()
                    {
                        User = user,
                        SessionToken = sessionTokenDetail,
                    });
                }
            })
            .ConfigureAwait(false);

        return sessionTokenDetails.ToArray();
    }

    /// <inheritdoc />
    public async Task<UserEntitlementsDto[]> SearchUserEntitlementsAsync(CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        var userEntitlements = new List<UserEntitlementsDto>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 0; ; page++)
        {
            if (page >= MaxUserEntitlementPages)
            {
                // Stopping silently would drop users from the audit; say so instead.
                _logger.LogWarning(
                    "Stopped reading user entitlements after {Limit} pages, the list of users may be incomplete",
                    MaxUserEntitlementPages);
                break;
            }

            _logger.LogTrace("Requesting user entitlements, page {Page}", page);

            // In this version of the API the list is paged by offset: "top" and "skip".
            var responseContent = await RequestAsync(
                QueryHelpers.BuildUrlWithQueryString(
                    $"https://vsaex.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/userentitlements",
                    new Dictionary<string, string?>
                    {
                        { "top", UserEntitlementsPageSize.ToString(CultureInfo.InvariantCulture) },
                        { "skip", (page * UserEntitlementsPageSize).ToString(CultureInfo.InvariantCulture) },
                        { "api-version", ApiVersion},
                    }),
                cancellationToken)
                .ConfigureAwait(false);

            var userEntitlementsResponse = JsonSerializer.Deserialize<GetAllUserEntitlementsResponseDto>(responseContent) ??
                   throw new SerializationException("Failed to deserialize all user entitlements");

            var entries = userEntitlementsResponse.Value ?? [];
            var newEntries = entries.Where(entry => entry.Id is null || seenIds.Add(entry.Id)).ToArray();
            userEntitlements.AddRange(newEntries);

            if (entries.Length < UserEntitlementsPageSize)
            {
                break;
            }

            if (newEntries.Length == 0)
            {
                // A full page without a single new entry means the offset was ignored; asking again would never end.
                _logger.LogWarning("The user entitlements endpoint returned the same page twice, stopped reading at page {Page}", page);
                break;
            }
        }

        return userEntitlements.ToArray();
    }

    /// <inheritdoc />
    public async Task<GroupDto[]> GetAllGroupsAsync(CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        var groups = new List<GroupDto>();

        string? continuationToken = null;
        do
        {
            _logger.LogTrace("Requesting all groups {WithOrWithout} continuationToken", (string.IsNullOrWhiteSpace(continuationToken) ? "without" : "with"));

            var responseContent = await RequestAsync(
                    QueryHelpers.BuildUrlWithQueryString(
                        $"https://vssps.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/graph/groups",
                        new Dictionary<string, string?>
                        {
                            { "continuationToken", continuationToken },
                            { "api-version", ApiVersion},
                        }),
                    cancellationToken)
                .ConfigureAwait(false);

            var allGroupsResponse = JsonSerializer.Deserialize<GetAllGroupsResponseDto>(responseContent) ??
                                           throw new SerializationException("Failed to deserialize all groups");

            groups.AddRange(allGroupsResponse.Value ?? throw new SerializationException("Failed to deserialize the groups"));

            continuationToken = allGroupsResponse.ContinuationToken;
        } while (string.IsNullOrEmpty(continuationToken) == false);

        return groups.ToArray();
    }

    /// <inheritdoc />
    public async Task<GraphMembershipDto[]> GetMembershipsAsync(string subjectDescriptor, CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        _logger.LogTrace("Requesting memberships for subjectDescriptor {Descriptor}", subjectDescriptor);

        var responseContent = await RequestAsync(
            QueryHelpers.BuildUrlWithQueryString(
                $"https://vssps.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/graph/memberships/{UrlSegment.Escape(subjectDescriptor)}",
                new Dictionary<string, string?>
                {
                    { "api-version", ApiVersion},
                }),
            cancellationToken)
            .ConfigureAwait(false);

        var membershipsResponse = JsonSerializer.Deserialize<GetSubjectMembershipsResponseDto>(responseContent) ??
               throw new SerializationException("Failed to deserialize subject memberships groups");

        return membershipsResponse.Value ?? throw new SerializationException("Failed to deserialize the subject memberships");
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, GroupDto[]>> MatchUsersWithGroupMembershipsAsync(UserDto[] usersToMatch, GroupDto[] allGroups, CancellationToken cancellationToken)
    {
        var userGroupMemberships = new ConcurrentDictionary<string, GroupDto[]>();
        await Parallel.ForEachAsync(usersToMatch, CreateParallelOptions(cancellationToken), async (user, token) =>
            {
                var descriptor = RequiredMember.Text(user.Descriptor, "user", "descriptor");
                var memberships = await GetMembershipsAsync(descriptor, token).ConfigureAwait(false);
                var groups = new List<GroupDto>();
                foreach (var membership in memberships)
                {
                    groups.AddRange(allGroups.Where(group => group.Descriptor == membership.ContainerDescriptor));
                }

                userGroupMemberships.TryAdd(descriptor, groups.ToArray());
            })
            .ConfigureAwait(false);

        return userGroupMemberships.ToDictionary();
    }

    /// <inheritdoc />
    public async Task<HashSet<string>> GetOrganizationAdministratorDescriptorsAsync(GroupDto[] allGroups, CancellationToken cancellationToken)
    {
        Guard.IsNotNull(allGroups);

        var groupsByDescriptor = new Dictionary<string, GroupDto>(StringComparer.Ordinal);
        var groupDescriptors = new List<(GroupDto Group, string Descriptor)>(allGroups.Length);
        foreach (var group in allGroups)
        {
            var descriptor = group.Descriptor ?? throw new IncompleteAnswerException("group", "descriptor");
            groupDescriptors.Add((group, descriptor));
            groupsByDescriptor.TryAdd(descriptor, group);
        }

        var visitedGroups = new HashSet<string>(StringComparer.Ordinal);
        var toVisit = new Queue<string>();
        foreach (var (_, descriptor) in groupDescriptors.Where(entry =>
                     entry.Group.PrincipalName?.EndsWith(OrganizationAdministratorsGroupSuffix, StringComparison.Ordinal) == true))
        {
            if (visitedGroups.Add(descriptor))
            {
                toVisit.Enqueue(descriptor);
            }
        }

        var administrators = new HashSet<string>(StringComparer.Ordinal);
        var requestedGroups = 0;
        while (toVisit.TryDequeue(out var groupDescriptor))
        {
            if (requestedGroups >= MaxGroupsVisitedForOrganizationAdministrators)
            {
                // Stopping silently would report people as non-administrators; say so instead.
                _logger.LogWarning(
                    "Stopped walking the organization administrators group after {Limit} groups, the list of administrators may be incomplete",
                    MaxGroupsVisitedForOrganizationAdministrators);
                break;
            }

            requestedGroups++;

            // Only direct members come back, so nested groups have to be followed one level at a time.
            var members = await GetMembersAsync(groupDescriptor, cancellationToken).ConfigureAwait(false);
            foreach (var member in members)
            {
                var memberDescriptor = member.MemberDescriptor ?? throw new IncompleteAnswerException("membership", "memberDescriptor");
                if (groupsByDescriptor.ContainsKey(memberDescriptor))
                {
                    if (visitedGroups.Add(memberDescriptor))
                    {
                        toVisit.Enqueue(memberDescriptor);
                    }
                }
                else
                {
                    // Users, but also members of a kind that is neither user nor group (e.g. service principals).
                    administrators.Add(memberDescriptor);
                }
            }
        }

        return administrators;
    }

    private async Task<GraphMembershipDto[]> GetMembersAsync(string containerDescriptor, CancellationToken cancellationToken)
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        _logger.LogTrace("Requesting members of containerDescriptor {Descriptor}", containerDescriptor);

        var responseContent = await RequestAsync(
                QueryHelpers.BuildUrlWithQueryString(
                    $"https://vssps.dev.azure.com/{UrlSegment.Escape(clientConfig.OrganizationName)}/_apis/graph/memberships/{UrlSegment.Escape(containerDescriptor)}",
                    new Dictionary<string, string?>
                    {
                        { "direction", "down" },
                        { "depth", "1" },
                        { "api-version", ApiVersion},
                    }),
                cancellationToken)
            .ConfigureAwait(false);

        var membersResponse = JsonSerializer.Deserialize<GetSubjectMembershipsResponseDto>(responseContent) ??
               throw new SerializationException("Failed to deserialize group members");

        return membersResponse.Value ?? throw new SerializationException("Failed to deserialize the group members");
    }

    private Task<ClientConfig> GetClientConfigAsync()
    {
        return _clientConfigProvider.GetConfigAsync();
    }

    private async Task<HttpClient> GetAuthorizedClientAsync()
    {
        var clientConfig = await GetClientConfigAsync().ConfigureAwait(false);

        var client = _clientFactory.CreateClient(HttpClientName);

        client.DefaultRequestHeaders.Accept.Clear();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Add("User-Agent", "AdoAuditor.App");
        client.DefaultRequestHeaders.Add("X-TFS-FedAuthRedirect", "Suppress");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"PAT:{clientConfig.Pat}")));

        return client;
    }

    private ParallelOptions CreateParallelOptions(CancellationToken cancellationToken)
    {
        return new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = _configuration.MaxDegreeOfParallelism,
        };
    }

    private async Task<string> RequestAsync(string requestUri, CancellationToken cancellationToken)
    {
        var client = await GetAuthorizedClientAsync().ConfigureAwait(false);

        using var response = await client.GetAsync(requestUri, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            // The retry handler has already spent its allowance. The wait Azure DevOps named is the only
            // part of the answer the caller needs, and an exception cannot carry the headers.
            throw new AdoThrottledException(RetryAfterHeader.Read(response.Headers, TimeProvider.System.GetUtcNow()));
        }

        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (IsJson(response, content) == false)
        {
            throw new NonJsonResponseException(response.StatusCode, response.Content.Headers.ContentType?.MediaType);
        }

        return content;
    }

    /// <summary>
    /// Tells a JSON answer from the HTML sign-in page that Azure DevOps sends with a success status when the
    /// credentials are not accepted. A missing content type is not held against the answer, but a body that
    /// starts like markup is, whatever the header claims.
    /// </summary>
    private static bool IsJson(HttpResponseMessage response, string content)
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is not null
            && mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) == false
            && mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase) == false)
        {
            return false;
        }

        return content.AsSpan().TrimStart().StartsWith("<", StringComparison.Ordinal) == false;
    }
}