using System.Net;

namespace AdoExport.Client.AdoApi;

/// <summary>
/// Azure DevOps answered a successful request with something other than JSON.
/// </summary>
/// <remarks>
/// For an unauthenticated call that is the HTML sign-in page, even with a success status.
/// The body is deliberately not part of the message, so that it cannot end up in a log.
/// </remarks>
public sealed class NonJsonResponseException : Exception
{
    public NonJsonResponseException(HttpStatusCode statusCode, string? mediaType)
        : base($"Azure DevOps answered with status {(int)statusCode} and content type '{mediaType ?? "none"}' instead of JSON")
    {
        StatusCode = statusCode;
        MediaType = mediaType;
    }

    public HttpStatusCode StatusCode { get; }

    public string? MediaType { get; }
}
