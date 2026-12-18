using System.ComponentModel.DataAnnotations;

using AdoExport.Api.Controllers.Models;

namespace AdoExport.Api.Tests.Controllers;

public class OrganizationNameAttributeTests
{
    [TestCase("contoso-dev")]
    [TestCase("contoso")]
    [TestCase("Contoso")]
    [TestCase("a")]
    [TestCase("7")]
    [TestCase("a1")]
    [TestCase("a-b")]
    [TestCase("a--b")]
    [TestCase("1-2-3")]
    public void IsValidName_accepts_the_names_azure_devops_allows(string name)
    {
        OrganizationNameAttribute.IsValidName(name).Should().BeTrue();
    }

    [Test]
    public void IsValidName_accepts_49_characters()
    {
        OrganizationNameAttribute.IsValidName(new string('a', 49)).Should().BeTrue();
        OrganizationNameAttribute.IsValidName("a" + new string('-', 47) + "b").Should().BeTrue();
    }

    [Test]
    public void IsValidName_rejects_50_characters()
    {
        OrganizationNameAttribute.IsValidName(new string('a', 50)).Should().BeFalse();
        OrganizationNameAttribute.IsValidName(new string('a', 5000)).Should().BeFalse();
    }

    [TestCase("a/b", Description = "path separator")]
    [TestCase("a\\b", Description = "backslash")]
    [TestCase("a b", Description = "space")]
    [TestCase(" contoso", Description = "leading space")]
    [TestCase("contoso ", Description = "trailing space")]
    [TestCase("-a", Description = "leading hyphen")]
    [TestCase("a-", Description = "trailing hyphen")]
    [TestCase("-", Description = "only a hyphen")]
    [TestCase("contosä", Description = "non-ASCII letter")]
    [TestCase("äcontoso", Description = "non-ASCII letter at the start")]
    [TestCase("contoso\u0663", Description = "Arabic-Indic digit, matched by \\d in .NET")]
    [TestCase("contoso\uFF21", Description = "fullwidth letter")]
    [TestCase("contoso\n", Description = "trailing line feed, which $ would let pass")]
    [TestCase("contoso\r\n", Description = "trailing CRLF")]
    [TestCase("con\ntoso", Description = "line feed in the middle")]
    [TestCase("con_toso", Description = "underscore")]
    [TestCase("contoso.dev", Description = "dot")]
    [TestCase("..", Description = "dots only")]
    [TestCase("contoso?x=1", Description = "query string")]
    [TestCase("contoso#x", Description = "fragment")]
    [TestCase("user@contoso", Description = "at sign")]
    [TestCase("", Description = "empty")]
    [TestCase("   ", Description = "blank")]
    public void IsValidName_rejects_everything_else(string name)
    {
        OrganizationNameAttribute.IsValidName(name).Should().BeFalse();
    }

    [Test]
    public void IsValidName_rejects_null()
    {
        OrganizationNameAttribute.IsValidName(null).Should().BeFalse();
    }

    [Test]
    public void IsValid_leaves_a_missing_value_to_the_required_attribute()
    {
        new OrganizationNameAttribute().IsValid(null).Should().BeTrue();
    }

    [Test]
    public void IsValid_rejects_a_value_that_is_not_a_string()
    {
        new OrganizationNameAttribute().IsValid(42).Should().BeFalse();
    }

    [Test]
    public void The_error_message_tells_which_characters_are_allowed()
    {
        var model = Model("a/b");
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        valid.Should().BeFalse();
        results.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("letters A-Z, digits and hyphens").And.Contain("49 characters");
    }

    [Test]
    public void A_valid_model_passes_validation()
    {
        var model = Model("contoso-dev");

        Validator.TryValidateObject(model, new ValidationContext(model), [], validateAllProperties: true).Should().BeTrue();
    }

    private static StartAuditModel Model(string organization) => new()
    {
        Organization = organization,
        Pat = "pat",
        Email = "someone@example.com",
        AcceptedDataPolicy = true,
        AcceptedAnonymousAuditLogging = false,
    };
}
