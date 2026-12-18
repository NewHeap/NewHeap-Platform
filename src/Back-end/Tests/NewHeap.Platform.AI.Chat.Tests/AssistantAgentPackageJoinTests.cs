using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-27: an import lets an agent the host has outside every package join the package, explicitly, with
/// <see cref="NhAssistantAgentPackageImportOptions.Join"/>: its parts take the package's version and are linked as
/// an import of an agent of the package links them, with the usual locks and conflicts. Without the option such an
/// agent refuses the package, as before.
/// </summary>
public sealed class AssistantAgentPackageJoinTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string Intake = AssistantAgentPackageTests.Intake;
    private const string Kickoff = AssistantAgentPackageTests.Kickoff;
    private const string Planner = AssistantAgentPackageTests.Planner;
    private const string PackageId = AssistantAgentPackageTests.PackageId;
    private const string Admin = AssistantAgentPackageTests.Admin;

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_agent_of_no_package_joins_the_package_only_when_the_import_names_it(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        // The host made the kickoff desk by hand, with instructions of its own.
        var created = await ConfigurationAsync(host, service => service.CreateAgentAsync(
            new NhAssistantAgentRequest(Kickoff, "Kickoff desk", "Starts projects.", "Start projects our way.", ["projects.*"], NhAiAutonomyLevel.Execute),
            Admin));
        Assert.True(created.Success, string.Join(", ", created.AllErrorMessages));
        var overlay = new NhAssistantPackageAgent(
            Planner,
            NhAssistantAgentSources.Code,
            new NhAssistantPackageAgentDefinition(Description: "Plans projects and their kickoff."));
        var package = AssistantAgentPackageTests.Desks(locked: true, more: [overlay]);

        // Without the option the desk refuses the package, as before.
        var refused = (await PackagesAsync(host, packages => packages.PreviewImportAsync(package, AssistantAgentPackageTests.Options()))).Data!;
        Assert.False(refused.Importable);
        var refusedPart = Part(refused, Kickoff, "agent");
        Assert.Equal((NhAssistantPackagePartOutcomes.Refused, NhAssistantAdminErrorCodes.AgentExists, (bool?)null), (refusedPart.Outcome, refusedPart.Code, refusedPart.JoinsPackage));

        // Named in Join, the desk joins: its parts take the package's version, the definition shows it joins.
        var join = AssistantAgentPackageTests.Options() with { Join = [Kickoff] };
        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(package, join))).Data!;
        Assert.True(preview.Importable);
        var joining = Part(preview, Kickoff, "agent");
        Assert.Equal((NhAssistantPackagePartOutcomes.Changed, false, (bool?)true), (joining.Outcome, joining.ChangedLocally, joining.JoinsPackage));
        Assert.Equal(NhAssistantPackagePartOutcomes.Created, Part(preview, Kickoff, "skill:kickoff").Outcome);
        // The agent the import creates does not join, and an agent in code joins with its first overlay.
        Assert.Null(Part(preview, Intake, "agent").JoinsPackage);
        Assert.True(Part(preview, Planner, "agent").JoinsPackage);

        var imported = await PackagesAsync(host, packages => packages.ImportAsync(package, join, Admin));

        Assert.True(imported.Success, string.Join(", ", imported.AllErrorMessages));
        Assert.True(imported.Data!.Parts.Single(part => part.AgentId == Kickoff && part.Part == "agent").JoinsPackage);
        var row = (await host.Services.GetRequiredService<Persistence.NhAssistantAdminStore>().FindAgentAsync(Kickoff, CancellationToken.None))!;
        Assert.Equal("Explain why you start the project.", row.Instructions);
        var link = (await PackagesAsync(host, packages => packages.GetLinkAsync(Kickoff)))!;
        Assert.Equal(PackageId, link.PackageId);
        Assert.Equal(["instructions"], link.Parts.Single(part => part.Part == "agent").LockedFields);
        Assert.Contains(Kickoff, (await PackagesAsync(host, packages => packages.GetPackageAsync(PackageId)))!.AgentIds);
        // The package's locks hold for the desk that joined, as for every agent of the package.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var ownWording = new NhAssistantAgentInput(Kickoff, "Kickoff desk", "Starts projects.", "Start projects our way.", ["projects.*"], [], null, NhAiAutonomyLevel.Execute);
            var locked = await scope.ServiceProvider.GetRequiredService<NhAssistantAgentAdministration>().UpdateAsync(ownWording, row.Version, Admin, CancellationToken.None);
            Assert.Equal([NhAssistantFieldErrors.Locked], NhAssistantResults.FieldErrorsOf(locked)["instructions"]);
        }
        // Audited as an import: the desk's change as its save, then the package; no event of its own.
        Assert.Contains(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentUpdated && evt.ObjectId == Kickoff);
        Assert.Contains(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageImported && evt.PackageId == PackageId && evt.ResultCode == "created");

        // Once it belongs to the package, the same import again changes nothing and joins nothing.
        var again = (await PackagesAsync(host, packages => packages.PreviewImportAsync(package, join))).Data!;
        Assert.All(again.Parts, part => Assert.Equal(NhAssistantPackagePartOutcomes.Unchanged, part.Outcome));
        Assert.All(again.Parts, part => Assert.Null(part.JoinsPackage));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Join_names_agents_of_the_package_and_never_takes_an_agent_of_another_package(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var package = AssistantAgentPackageTests.Desks();
        Assert.True((await PackagesAsync(host, packages => packages.ImportAsync(package, AssistantAgentPackageTests.Options(), Admin))).Success);

        // Join names agents of the package only.
        var outside = await PackagesAsync(host, packages => packages.PreviewImportAsync(package, AssistantAgentPackageTests.Options() with { Join = ["project-other-desk"] }));
        Assert.Equal(["invalid"], NhAssistantResults.FieldErrorsOf(outside)["join"]);

        // The desks belong to that package now: another package cannot take them, also when it names them.
        var other = package with { Package = new NhAssistantAgentPackageInfo("other-desks", 1) };
        var refused = (await PackagesAsync(host, packages => packages.PreviewImportAsync(other, AssistantAgentPackageTests.Options() with { Join = [Intake, Kickoff] }))).Data!;
        Assert.Equal(NhAssistantAdminErrorCodes.AgentExists, Part(refused, Kickoff, "agent").Code);
        Assert.Null(Part(refused, Kickoff, "agent").JoinsPackage);

        // Unlinked as a whole, the desk belongs to no package and may join one again.
        Assert.True((await PackagesAsync(host, packages => packages.UnlinkAsync(Kickoff, null, Admin))).Success);
        var rejoined = (await PackagesAsync(host, packages => packages.PreviewImportAsync(
            package with { Package = package.Package with { Version = 2 } },
            AssistantAgentPackageTests.Options() with { Join = [Kickoff] }))).Data!;
        Assert.True(rejoined.Importable);
        Assert.Equal((NhAssistantPackagePartOutcomes.Unchanged, (bool?)true), (Part(rejoined, Kickoff, "agent").Outcome, Part(rejoined, Kickoff, "agent").JoinsPackage));
    }

    private async Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, PackagePrincipalFactory>());
            },
            assistantBuilder: AssistantAgentPackageTests.Configure);
    }

    private static NhAssistantAgentPackagePartDto Part(NhAssistantAgentPackagePreviewDto preview, string agentId, string part)
    {
        return preview.Parts.Single(item => item.AgentId == agentId && item.Part == part);
    }

    private static Task<T> PackagesAsync<T>(AssistantTestHost host, Func<INhAssistantAgentPackages, Task<T>> action)
    {
        return AssistantAgentPackageTests.PackagesAsync(host, action);
    }

    private static async Task<T> ConfigurationAsync<T>(AssistantTestHost host, Func<INhAssistantAgentConfiguration, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>());
    }
}
