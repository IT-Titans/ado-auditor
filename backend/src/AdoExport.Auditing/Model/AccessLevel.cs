namespace AdoExport.Auditing.Model;

/// <summary>
/// The access level that is assigned to a user.
/// </summary>
public sealed class AccessLevel
{
    /// <summary>
    /// Gets a value indicating whether the user's license is active.
    /// </summary>
    public required bool IsActive { get; init; }
}