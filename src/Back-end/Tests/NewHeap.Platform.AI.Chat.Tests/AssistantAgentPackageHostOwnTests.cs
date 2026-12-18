using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-28: an entry of agent metadata registered with <c>HostOwn()</c> names something of one installation
/// only. An agent package export leaves its values out, as JSON and as a folder of files, and says so in its
/// warnings; an import never writes, links or removes the importing host's own value, and never reports the
/// part as changed or left behind.
/// </summary>
public sealed class AssistantAgentPackageHostOwnTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string Intake = AssistantAgentPackageTests.Intake;
    private const string Admin = AssistantAgentPackageTests.Admin;
    private const string CostCenter = AssistantAgentPackageTests.CostCenter;
    private const string Queue = "escalation-queue";
    private const string QueuePart = "metadata:" + Queue;
    private const string PackageId = "intake-desk";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_export_leaves_an_entry_the_host_keeps_out_as_json_and_as_files_and_says_so(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, hostOwn: true);
        await CreateIntakeAsync(host, "queue-north");

        var exported = await PackagesAsync(host, packages => packages.ExportAsync([Intake], new NhAssistantAgentPackageExportOptions(PackageId), Admin));

        Assert.True(exported.Success, string.Join(", ", exported.AllErrorMessages));
        var agent = Assert.Single(exported.Data!.Package.Agents);
        Assert.Equal([CostCenter], agent.Metadata!.Keys);
        Assert.DoesNotContain(QueuePart, agent.Hashes!.Keys);
        Assert.DoesNotContain("queue-north", NhAssistantAgentPackageFormat.Write(exported.Data.Package), StringComparison.Ordinal);
        // The export says what it left out, so the importing host knows to set its own.
        var warning = Assert.Single(exported.Data.Warnings);
        Assert.Equal(
            (Intake, QueuePart, NhAssistantAgentPackageWarnings.HostOwnMetadata, Intake),
            (warning.AgentId, warning.Part, warning.Code, warning.ReferencedAgentId));

        // The folder of files leaves it out as well.
        var files = NhAssistantAgentPackageFiles.ToFiles(exported.Data.Package);
        Assert.Contains(files, file => file.Path == $"agents/{Intake}/metadata/{CostCenter}.json");
        Assert.DoesNotContain(files, file => file.Path.Contains(Queue, StringComparison.Ordinal) || file.Content.Contains("queue-north", StringComparison.Ordinal));

        // A read compares the same parts as the export, and the administration names the entry as the host's own.
        var read = await PackagesAsync(host, packages => packages.ReadAsync([Intake]));
        Assert.Equal(agent.Hashes, Assert.Single(read.Data!).Hashes);
        var metadata = (await ConfigurationAsync(host, service => service.GetMetadataAsync(Intake))).Data!;
        Assert.Equal((true, false), (metadata.Single(entry => entry.Name == Queue).HostOwn, metadata.Single(entry => entry.Name == CostCenter).HostOwn));
        Assert.True(Assert.Single(host.Services.GetRequiredService<INhAssistantAgentMetadata>().ListEntries(), entry => entry.Name == Queue).HostOwn);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_import_keeps_the_hosts_own_value_and_never_reports_the_part_as_changed_or_left_behind(AssistantTestProvider provider)
    {
        // A host that does not keep the entry for itself exports the queue with the desk.
        await using var other = await CreateHostAsync(provider, hostOwn: false);
        await CreateIntakeAsync(other, "queue-north");
        var carried = (await PackagesAsync(other, packages => packages.ExportAsync([Intake], new NhAssistantAgentPackageExportOptions(PackageId), Admin))).Data!.Package;
        Assert.Contains(QueuePart, Assert.Single(carried.Agents).Hashes!.Keys);

        // Created here, the desk gets the package's cost center and no queue: the queue is this host's own.
        await using var host = await CreateHostAsync(provider, hostOwn: true);
        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(carried, new NhAssistantAgentPackageImportOptions()))).Data!;
        Assert.True(preview.Importable);
        var kept = preview.Parts.Single(part => part.Part == QueuePart);
        Assert.Equal((NhAssistantPackagePartOutcomes.KeptLocal, (bool?)true), (kept.Outcome, kept.HostOwn));
        Assert.True((await PackagesAsync(host, packages => packages.ImportAsync(carried, new NhAssistantAgentPackageImportOptions(), Admin))).Success);
        Assert.Null(await QueueOfAsync(host));
        Assert.Equal("CC-100", (await ValueOfAsync(host, CostCenter))!.Value.GetProperty("code").GetString());
        Assert.DoesNotContain((await PackagesAsync(host, packages => packages.GetLinkAsync(Intake)))!.Parts, part => part.Part == QueuePart);

        // The host sets its own queue; an upgrade that carries another one keeps it, also when relinked.
        await SaveQueueAsync(host, "queue-south");
        var upgrade = carried with { Package = carried.Package with { Version = 2 } };
        var relink = new NhAssistantAgentPackageImportOptions(Relink: [new NhAssistantPackagePartReference(Intake, QueuePart)]);
        var upgraded = await PackagesAsync(host, packages => packages.ImportAsync(upgrade, relink, Admin));
        Assert.True(upgraded.Success, string.Join(", ", upgraded.AllErrorMessages));
        Assert.Equal(
            (NhAssistantPackagePartOutcomes.KeptLocal, false, (bool?)true),
            (upgraded.Data!.Parts.Single(part => part.Part == QueuePart).Outcome, upgraded.Data.Parts.Single(part => part.Part == QueuePart).ChangedLocally, upgraded.Data.Parts.Single(part => part.Part == QueuePart).HostOwn));
        Assert.Equal("queue-south", await QueueOfAsync(host));

        // A package exported by a host that keeps the queue for itself does not carry it: the host's queue stays,
        // and nothing reports it.
        var leftOut = upgrade with
        {
            Package = upgrade.Package with { Version = 3 },
            Agents = [Assert.Single(upgrade.Agents) with { Metadata = Assert.Single(upgrade.Agents).Metadata!.Where(item => item.Key != Queue).ToDictionary(), Hashes = null }]
        };
        var next = (await PackagesAsync(host, packages => packages.ImportAsync(leftOut, new NhAssistantAgentPackageImportOptions(), Admin))).Data!;
        Assert.DoesNotContain(next.Parts, part => part.Part == QueuePart);
        Assert.Equal("queue-south", await QueueOfAsync(host));
        Assert.DoesNotContain(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageUnlinked && evt.PackagePart == QueuePart);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_link_an_import_gave_the_part_before_the_entry_was_the_hosts_own_ends_without_a_report(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, hostOwn: true);
        await CreateIntakeAsync(host, "queue-south");
        var package = (await PackagesAsync(host, packages => packages.ExportAsync([Intake], new NhAssistantAgentPackageExportOptions(PackageId), Admin))).Data!.Package;
        Assert.True((await PackagesAsync(host, packages => packages.ImportAsync(package, new NhAssistantAgentPackageImportOptions(Relink: [new NhAssistantPackagePartReference(Intake)]), Admin))).Success);

        // An import before the application registered the entry with HostOwn() linked the queue.
        var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        await using (context)
        {
            context.AgentPackageLinks.Add(new AssistantAgentPackageLink
            {
                AgentId = Intake,
                PartKind = NhAssistantPackagePartKinds.Metadata,
                PartKey = Queue,
                PackageId = PackageId,
                PackageVersion = 1,
                Hash = new string('0', 64),
                LockedFieldsJson = "[\"value\"]",
                LinkedAt = DateTimeOffset.UtcNow,
                LinkedBy = Admin
            });
            await context.SaveChangesAsync();
        }

        var upgrade = package with { Package = package.Package with { Version = 2 } };
        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(upgrade, new NhAssistantAgentPackageImportOptions()))).Data!;
        var part = preview.Parts.Single(item => item.Part == QueuePart);
        Assert.Equal((NhAssistantPackagePartOutcomes.KeptLocal, (bool?)true), (part.Outcome, part.HostOwn));
        Assert.True((await PackagesAsync(host, packages => packages.ImportAsync(upgrade, new NhAssistantAgentPackageImportOptions(), Admin))).Success);

        // The link is gone, so its lock no longer holds, and no left-behind part was audited.
        Assert.DoesNotContain((await PackagesAsync(host, packages => packages.GetLinkAsync(Intake)))!.Parts, item => item.Part == QueuePart);
        await SaveQueueAsync(host, "queue-east");
        Assert.Equal("queue-east", await QueueOfAsync(host));
        Assert.DoesNotContain(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageUnlinked && evt.PackagePart == QueuePart);
    }

    private async Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider, bool hostOwn)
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
            assistantBuilder: assistant =>
            {
                AssistantAgentPackageTests.Configure(assistant);
                assistant.AddAgentMetadata<PackageEscalationQueue>(Queue, entry =>
                {
                    if (hostOwn)
                    {
                        entry.HostOwn();
                    }
                });
            });
    }

    /// <summary>
    /// The intake desk created in the administration with a cost center and this installation's queue.
    /// </summary>
    private static async Task CreateIntakeAsync(AssistantTestHost host, string queue)
    {
        var created = await ConfigurationAsync(host, service => service.CreateAgentAsync(
            new NhAssistantAgentRequest(Intake, "Intake desk", "Takes in new projects.", "Look at every new project.", ["projects.*"], NhAiAutonomyLevel.Execute)
            {
                Metadata = new Dictionary<string, JsonElement>
                {
                    [CostCenter] = JsonSerializer.SerializeToElement(new { code = "CC-100" }),
                    [Queue] = JsonSerializer.SerializeToElement(new { name = queue })
                }
            },
            Admin));
        Assert.True(created.Success, string.Join(", ", created.AllErrorMessages));
    }

    private static async Task SaveQueueAsync(AssistantTestHost host, string queue)
    {
        var version = (await ConfigurationAsync(host, service => service.GetMetadataAsync(Intake))).Data!.Single(entry => entry.Name == Queue).Version;
        var saved = await ConfigurationAsync(host, service => service.SaveMetadataAsync(
            Intake,
            Queue,
            new NhAssistantAgentMetadataRequest(JsonSerializer.SerializeToElement(new { name = queue }), version),
            Admin));
        Assert.True(saved.Success, string.Join(", ", saved.AllErrorMessages));
    }

    private static async Task<string?> QueueOfAsync(AssistantTestHost host)
    {
        return (await ValueOfAsync(host, Queue))?.GetProperty("name").GetString();
    }

    private static async Task<JsonElement?> ValueOfAsync(AssistantTestHost host, string name)
    {
        return (await ConfigurationAsync(host, service => service.GetMetadataAsync(Intake))).Data!.Single(entry => entry.Name == name).Value;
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

/// <summary>
/// A neutral entry of agent metadata that names something of one installation only: the queue its escalations
/// land in.
/// </summary>
public sealed record PackageEscalationQueue(string Name);
