namespace AdoExport.Client.AdoApi;

/// <summary>
/// Checks a member of an answer of Azure DevOps that the audit cannot go on without.
/// </summary>
public static class RequiredMember
{
    /// <summary>
    /// Returns <paramref name="value" /> when it holds text.
    /// </summary>
    /// <param name="value">The member as the answer delivered it.</param>
    /// <param name="entry">The kind of entry the member belongs to, for example <c>user</c>.</param>
    /// <param name="member">The name of the member, for example <c>descriptor</c>.</param>
    /// <exception cref="IncompleteAnswerException"><paramref name="value" /> is missing, empty or blank.</exception>
    public static string Text(string? value, string entry, string member)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new IncompleteAnswerException(entry, member)
            : value;
    }
}