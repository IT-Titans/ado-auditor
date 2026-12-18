using FluentResults;

namespace AdoExport.Client.AdoApi.Errors;

/// <summary>
/// Azure DevOps answered, but an entry of the answer lacks a member the audit cannot do without.
/// </summary>
/// <remarks>
/// The error names the kind of entry and the member, never a value from the organization, so that it can be
/// logged and shown as it is.
/// </remarks>
public class IncompleteAnswerError : Error
{
    public IncompleteAnswerError(string entry, string member)
        : base($"Azure DevOps answered with incomplete data: '{entry}.{member}' is missing or invalid")
    {
        Entry = entry;
        Member = member;
    }

    /// <summary>
    /// Gets the kind of entry, for example <c>user</c>.
    /// </summary>
    public string Entry { get; }

    /// <summary>
    /// Gets the member of the entry, for example <c>descriptor</c>.
    /// </summary>
    public string Member { get; }
}