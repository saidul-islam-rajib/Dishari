namespace Platform.Architecture.Tests;

public sealed class ArchitectureTests
{
    private readonly ArchitectureRules _rules = ArchitectureRules.Load();

    public static TheoryData<string> Projects => new(SourceProjects.Files.Keys);

    [Theory]
    [MemberData(nameof(Projects))]
    public void Every_project_follows_its_layer(string project)
    {
        _rules.FindBroken(project, SourceProjects.ReadReferences(project)).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Every_project_has_a_rule(string project)
    {
        _rules.Covers(project).ShouldBeTrue();
    }

    [Theory]
    [InlineData("Platform.Accounts.Domain", "Platform.Accounts.Infrastructure")]
    [InlineData("Platform.Accounts.Domain", "Platform.Accounts.Application")]
    [InlineData("Platform.Accounts.Domain", "Platform.Application")]
    [InlineData("Platform.Accounts.Domain", "Microsoft.EntityFrameworkCore")]
    [InlineData("Platform.Accounts.Contracts", "Platform.Accounts.Domain")]
    [InlineData("Platform.Accounts.Application", "Platform.Accounts.Infrastructure")]
    [InlineData("Platform.Accounts.Application", "Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData("Platform.Accounts.Application", "Microsoft.AspNetCore.App")]
    [InlineData("Platform.Accounts.Infrastructure", "Platform.Accounts.Api")]
    [InlineData("Platform.Accounts.Api", "Microsoft.EntityFrameworkCore.Relational")]
    [InlineData("Platform.Accounts.Api", "Npgsql")]
    [InlineData("Platform.Accounts.Api", "Platform.Rides.Application")]
    [InlineData("Platform.Accounts.Application", "Platform.Rides.Domain")]
    [InlineData("Platform.Gateway", "Platform.Accounts.Api")]
    [InlineData("Platform.Gateway", "Platform.Accounts.Application")]
    [InlineData("Platform.Application", "Platform.Messaging")]
    public void A_wrong_dependency_is_refused(string project, string reference)
    {
        _rules.FindBroken(project, [reference]).ShouldBe([reference]);
    }

    [Theory]
    [InlineData("Platform.Domain", "System.Runtime")]
    [InlineData("Platform.Accounts.Domain", "Platform.Domain")]
    [InlineData("Platform.Accounts.Application", "Platform.Application")]
    [InlineData("Platform.Accounts.Application", "Platform.Domain")]
    [InlineData("Platform.Accounts.Application", "Platform.Rides.Contracts")]
    [InlineData("Platform.Accounts.Infrastructure", "Microsoft.EntityFrameworkCore")]
    [InlineData("Platform.Accounts.Api", "Platform.Accounts.Infrastructure")]
    [InlineData("Platform.Accounts.Api", "Platform.Accounts.Application")]
    public void A_right_dependency_is_accepted(string project, string reference)
    {
        _rules.FindBroken(project, [reference]).ShouldBeEmpty();
    }

    [Fact]
    public void Compiled_references_are_read()
    {
        SourceProjects.ReadReferences("Platform.Gateway").ShouldContain("Microsoft.AspNetCore");
    }
}
