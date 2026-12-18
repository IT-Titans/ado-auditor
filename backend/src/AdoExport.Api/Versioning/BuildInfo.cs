using System.Reflection;
using System.Text.RegularExpressions;

namespace AdoExport.Api.Versioning;

/// <summary>
/// What the running application says about the build it comes from.
/// </summary>
/// <remarks>
/// The version is the one <c>Directory.Build.props</c> sets and is read from the assembly,
/// so there is no second place to keep it. The commit is not known to the code. The image
/// build receives it as <c>ADOAUDITOR_SOURCE_COMMIT</c> and stores it as
/// <c>ADOAUDITOR__SOURCECOMMIT</c>, the same way the branch reaches the application. A
/// build without it, such as <c>dotnet run</c> or a test, has no commit.
/// </remarks>
/// <param name="Version">The version of this application, for example <c>1.6.0</c>.</param>
/// <param name="Commit">
/// The commit the image was built from, in lower case, or <c>null</c> when it is not known.
/// </param>
public sealed partial record BuildInfo(string Version, string? Commit)
{
    /// <summary>
    /// The configuration key holding the commit the running image was built from.
    /// </summary>
    public const string SourceCommitKey = "AdoAuditor:SourceCommit";

    /// <summary>
    /// The version of this application. The report footer reads it as well.
    /// </summary>
    public static string CurrentVersion { get; } = ReadVersion(typeof(BuildInfo).Assembly);

    /// <summary>
    /// The build information of this application, with the commit taken from
    /// <paramref name="configuration" />.
    /// </summary>
    public static BuildInfo From(IConfiguration configuration)
    {
        Guard.IsNotNull(configuration);

        return new BuildInfo(CurrentVersion, NormalizeCommit(configuration[SourceCommitKey]));
    }

    internal static string ReadVersion(Assembly assembly)
    {
        Guard.IsNotNull(assembly);

        // The SDK may append the source revision after a plus sign. The version is what
        // stands in front of it; the commit has its own field.
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        var version = informational?.Split('+')[0].Trim();
        if (string.IsNullOrEmpty(version) == false)
        {
            return version;
        }

        return assembly.GetName().Version?.ToString(3) ?? "unknown";
    }

    /// <summary>
    /// Accepts a full or abbreviated hexadecimal commit hash and nothing else. A value
    /// that is empty, or that a pipeline failed to substitute, is reported as no commit
    /// instead of being passed on to every caller.
    /// </summary>
    internal static string? NormalizeCommit(string? value)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed) || CommitHash().IsMatch(trimmed) == false)
        {
            return null;
        }

        return trimmed.ToLowerInvariant();
    }

    [GeneratedRegex("^[0-9a-fA-F]{7,64}$")]
    private static partial Regex CommitHash();
}