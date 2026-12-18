using System.Reflection;
using System.Reflection.Emit;

using AdoExport.Api.Versioning;

using Microsoft.Extensions.Configuration;

namespace AdoExport.Api.Tests.Versioning;

public class BuildInfoTests
{
    private static Assembly CreateAssembly(string assemblyVersion, string? informationalVersion)
    {
        var builder = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("BuildInfoTests.Dynamic") { Version = Version.Parse(assemblyVersion) },
            AssemblyBuilderAccess.Run);

        if (informationalVersion is not null)
        {
            var constructor = typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!;
            builder.SetCustomAttribute(new CustomAttributeBuilder(constructor, [informationalVersion]));
        }

        return builder;
    }

    [Test]
    public void TheCurrentVersionIsTheOneTheBuildSets()
    {
        // Directory.Build.props sets Version and AssemblyVersion together.
        BuildInfo
            .CurrentVersion
            .Should()
            .Be(typeof(Program).Assembly.GetName().Version!.ToString(3));
    }

    [TestCase("1.6.0", "1.6.0")]
    [TestCase("1.6.0+0123456789abcdef", "1.6.0")]
    [TestCase("1.7.0-preview.1+0123456789abcdef", "1.7.0-preview.1")]
    public void TakesTheVersionInFrontOfTheSourceRevision(string informational, string expected)
    {
        BuildInfo.ReadVersion(CreateAssembly("9.9.9.0", informational)).Should().Be(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("+0123456789abcdef")]
    public void FallsBackToTheAssemblyVersion(string? informational)
    {
        BuildInfo.ReadVersion(CreateAssembly("2.3.4.0", informational)).Should().Be("2.3.4");
    }

    [TestCase("0123456789abcdef0123456789abcdef01234567", "0123456789abcdef0123456789abcdef01234567")]
    [TestCase("  0123456789ABCDEF0123456789ABCDEF01234567\n", "0123456789abcdef0123456789abcdef01234567")]
    [TestCase("0123456", "0123456")]
    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("   ", null)]
    [TestCase("012345", null)]
    [TestCase("not-a-commit", null)]
    [TestCase("$(Build.SourceVersion)", null)]
    [TestCase("0123456789abcdef0123456789abcdef01234567 and more", null)]
    public void NormalizesTheCommit(string? value, string? expected)
    {
        BuildInfo.NormalizeCommit(value).Should().Be(expected);
    }

    [Test]
    public void ReadsTheCommitFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [BuildInfo.SourceCommitKey] = "abcdef0" })
            .Build();

        var info = BuildInfo.From(configuration);

        info.Version.Should().Be(BuildInfo.CurrentVersion);
        info.Commit.Should().Be("abcdef0");
    }

    [Test]
    public void ReportsNoCommitWhenConfigurationHasNone()
    {
        BuildInfo.From(new ConfigurationBuilder().Build()).Commit.Should().BeNull();
    }

    [Test]
    [NonParallelizable]
    public void ReadsTheCommitFromTheEnvironmentVariableTheImageSets()
    {
        // ADOAUDITOR__SOURCECOMMIT in the Dockerfile has to land on the key the code reads.
        const string variable = "ADOAUDITOR__SOURCECOMMIT";
        var before = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, "abcdef0");

        try
        {
            var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();

            BuildInfo.From(configuration).Commit.Should().Be("abcdef0");
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, before);
        }
    }
}