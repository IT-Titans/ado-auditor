namespace AdoExport.Client.AdoApi;

/// <summary>
/// An entry of an answer of Azure DevOps lacks a member the client needs to go on, for example the descriptor
/// of a user, which every further request is addressed by.
/// </summary>
public sealed class IncompleteAnswerException : Exception
{
    public IncompleteAnswerException(string entry, string member)
        : base($"Azure DevOps answered with incomplete data: '{entry}.{member}' is missing or invalid")
    {
        Entry = entry;
        Member = member;
    }

    public string Entry { get; }

    public string Member { get; }
}