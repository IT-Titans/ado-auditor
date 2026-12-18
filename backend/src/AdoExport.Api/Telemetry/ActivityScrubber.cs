using System.Diagnostics;

using OpenTelemetry;

namespace AdoExport.Api.Telemetry;

/// <summary>
/// Removes from every span of the instrumentation libraries what must never leave the
/// process: the audit id in the path and the query, the organisation name and the user
/// descriptors in the address of a call to Azure DevOps, and everything else not listed.
/// </summary>
/// <remarks>
/// A list of what may stay, not of what must go. The instrumentation libraries add tags with
/// their versions and so does the runtime, and a tag that is new tomorrow is dropped until
/// somebody decides it is harmless. The spans of <see cref="AuditorTelemetry" /> pass
/// untouched; they hold what that class puts there.
/// <para>
/// Registered ahead of the exporter, so the exporter only ever sees what is left.
/// </para>
/// </remarks>
internal sealed class ActivityScrubber : BaseProcessor<Activity>
{
    /// <summary>
    /// The attribute that names the part of the Azure DevOps API a call went to.
    /// </summary>
    public const string ApiAreaTag = "ado.api.area";

    private const string UrlFullTag = "url.full";

    private static readonly HashSet<string> AllowedTags = new(StringComparer.Ordinal)
    {
        "http.request.method",
        "http.response.status_code",
        "http.route",
        "url.scheme",
        "network.protocol.name",
        "network.protocol.version",
        "server.address",
        "server.port",
        "error.type",
        ApiAreaTag,
    };

    // The first segment after /_apis/ of the three APIs the backend calls. Anything else is
    // reported as "other" and never as the segment itself.
    private static readonly HashSet<string> KnownApiAreas = new(StringComparer.OrdinalIgnoreCase)
    {
        "graph",
        "userentitlements",
        "tokenadmin",
    };

    public override void OnEnd(Activity data)
    {
        Guard.IsNotNull(data);

        if (data.Source.Name == AuditorTelemetry.Name)
        {
            return;
        }

        var apiArea = data.Kind == ActivityKind.Client
            ? ApiAreaOf(data.GetTagItem(UrlFullTag) as string)
            : null;

        foreach (var tag in data.TagObjects.ToArray())
        {
            if (AllowedTags.Contains(tag.Key) == false)
            {
                data.SetTag(tag.Key, null);
            }
        }

        if (apiArea is not null)
        {
            data.SetTag(ApiAreaTag, apiArea);
        }
    }

    internal static string? ApiAreaOf(string? url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) == false)
        {
            return null;
        }

        var segments = uri.Segments;
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (segments[index].TrimEnd('/').Equals("_apis", StringComparison.OrdinalIgnoreCase))
            {
                var area = segments[index + 1].TrimEnd('/');

                return KnownApiAreas.Contains(area) ? area.ToLowerInvariant() : "other";
            }
        }

        return null;
    }
}