using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules;

public abstract class AuditRule
{
    protected AuditRule(OrganizationSnapshot snapshot)
    {
        Guard.IsNotNull(snapshot);

        Snapshot = snapshot;
    }

    protected OrganizationSnapshot Snapshot { get; }
}