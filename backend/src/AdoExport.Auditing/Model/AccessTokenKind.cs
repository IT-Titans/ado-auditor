namespace AdoExport.Auditing.Model;

/// <summary>
/// What an <see cref="AccessToken" /> is.
/// </summary>
public enum AccessTokenKind
{
    /// <summary>
    /// A personal access token.
    /// </summary>
    PersonalAccessToken = 0,

    /// <summary>
    /// The public key of an SSH key. Azure DevOps lists it in the same answer as the personal access tokens.
    /// </summary>
    SshKey,
}