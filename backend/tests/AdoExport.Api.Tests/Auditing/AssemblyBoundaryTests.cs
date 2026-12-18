using AdoExport.Auditing;
using AdoExport.Client.AdoApi;

namespace AdoExport.Api.Tests.Auditing;

/// <summary>
/// The rules audit the domain model of their own assembly. If they depend on how the client reads the answers of
/// Azure DevOps, a change in those answers reaches the rules again. This project is the one that sees both sides.
/// </summary>
[TestFixture]
public class AssemblyBoundaryTests
{
    [Test]
    public void TheAuditingAssemblyDoesNotReferenceTheClientAssembly()
    {
        var clientAssemblyName = typeof(AdoApiClient).Assembly.GetName().Name;

        var referenced = typeof(Auditor).Assembly.GetReferencedAssemblies().Select(name => name.Name);

        referenced.Should().NotContain(clientAssemblyName);
    }

    [Test]
    public void TheClientAssemblyDoesNotReferenceTheAuditingAssembly()
    {
        var auditingAssemblyName = typeof(Auditor).Assembly.GetName().Name;

        var referenced = typeof(AdoApiClient).Assembly.GetReferencedAssemblies().Select(name => name.Name);

        referenced.Should().NotContain(auditingAssemblyName);
    }
}