using AdoExport.Auditing.Model;

namespace AdoExport.Auditing;

public sealed class CreateAuditData
{
    /// <summary>
    /// Gets metadata about the audit.
    /// </summary>
    public required AuditMetadata Metadata { get; init; }

    /// <summary>
    /// Gets or sets the snapshot of the organization based on which an audit can be created.
    /// </summary>
    public OrganizationSnapshot? ExportedData { get; set; }
}