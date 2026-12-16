using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-9: subject sets an administrator composes over a gateway resource that code declares as a source. A
/// data schedule names a set as it names one in code; a tick reads it with the agent's own delegated gateway
/// reads, so an object the agent may not read never starts it. The gateway here is a stand-in that answers
/// per reader: the person of the request, or the person an agent's scope reads for.
/// </summary>
public sealed class AssistantSubjectSetTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string Reviewer = "project-reviewer";
    private const string SetName = "active-projects";
    private const string Schedule = "daily-active-projects";
    private const string Admin = "admin-1";
    private const string OtherAdmin = "admin-2";
    private const string Account = KnownAccountPrincipalFactory.First;
    private const string Url = "/api/assistant/admin/subject-sets";

    private static readonly string ProjectA = "aaaaaaaa000000000000000000000001";
    private static readonly string ProjectB = "bbbbbbbb000000000000000000000002";
    private static readonly string ProjectC = "cccccccc000000000000000000000003";
    private static readonly string ProjectD = "dddddddd000000000000000000000004";
    private static readonly string ProjectE = "eeeeeeee000000000000000000000005";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_data_schedule_starts_on_what_its_set_selects_in_its_order_up_to_its_maximum_and_never_on_an_object_the_agent_may_not_read(
        AssistantTestProvider provider)
    {
        await using var app = await StartAsync(provider);
        using var admin = app.CreateClient(Admin, admin: true);

        using (var saved = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var set = await ReadAsync(saved);
            Assert.Equal(1, set.GetProperty("version").GetInt32());
            Assert.Equal("project", set.GetProperty("subjectType").GetString());
            Assert.True(set.GetProperty("inEffect").GetBoolean());
            // The keys and operators as the gateway publishes them.
            var filter = Assert.Single(set.GetProperty("filters").EnumerateArray().ToArray());
            Assert.Equal(("status", "eq", "Active"), (filter.GetProperty("key").GetString(), filter.GetProperty("operator").GetString(), filter.GetProperty("value").GetString()));
        }

        var trigger = await SaveScheduleAsync(app, AgentId);
        Assert.True(trigger.Success, string.Join(", ", trigger.AllErrorMessages));
        using (var catalog = await admin.GetAsync("/api/assistant/admin/run-catalog"))
        {
            var block = (await ReadAsync(catalog)).GetProperty("subjectSets").EnumerateArray()
                .Single(item => item.GetProperty("name").GetString() == SetName);
            Assert.True(block.GetProperty("definedAsData").GetBoolean());
            Assert.Equal("project", block.GetProperty("subjectType").GetString());
        }

        var gateway = app.Services.GetRequiredService<SubjectSetGateway>();
        gateway.ClearCalls();
        var receipts = await TickAsync(app);

        // B is due first but only the administrator may read it; D is done; E is beyond the maximum.
        Assert.Equal(2, receipts.Count);
        Assert.All(receipts, receipt => Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome));
        Assert.Equal([ProjectA, ProjectC], await SubjectsOfAsync(app, receipts));
        Assert.All(gateway.Calls, call => Assert.Equal(Account, call.Reader));
        Assert.NotEmpty(gateway.Calls);
        Assert.False(await HasThreadAsync(app, ProjectB));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_set_keeps_its_versions_a_schedule_reads_the_live_one_and_a_set_a_trigger_names_stays(AssistantTestProvider provider)
    {
        await using var app = await StartAsync(provider);
        using var admin = app.CreateClient(Admin, admin: true);
        using (var first = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }
        using (var second = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 3, expectedVersion: 1)))
        {
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Equal(2, (await ReadAsync(second)).GetProperty("version").GetInt32());
        }
        using (var stale = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 1, expectedVersion: 1)))
        {
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal(NhAssistantAdminErrorCodes.VersionConflict, (await ReadAsync(stale)).GetProperty("code").GetString());
        }

        using (var versions = await admin.GetAsync($"{Url}/{SetName}/versions"))
        {
            var list = (await ReadAsync(versions)).EnumerateArray().ToArray();
            Assert.Equal([(2, "live", 3), (1, "superseded", 2)], list.Select(item => (
                item.GetProperty("version").GetInt32(),
                item.GetProperty("status").GetString(),
                item.GetProperty("maxSubjectsPerTick").GetInt32())).ToArray());
        }

        // The live version selects at most three now.
        Assert.True((await SaveScheduleAsync(app, AgentId)).Success);
        Assert.Equal([ProjectA, ProjectC, ProjectE], await SubjectsOfAsync(app, await TickAsync(app)));

        using (var inUse = await admin.DeleteAsync($"{Url}/{SetName}"))
        {
            Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.SubjectSetInUse, (await ReadAsync(inUse)).GetProperty("code").GetString());
        }
        using (var sets = await admin.GetAsync(Url))
        {
            var set = Assert.Single((await ReadAsync(sets)).GetProperty("sets").EnumerateArray().ToArray());
            var use = Assert.Single(set.GetProperty("usedBy").EnumerateArray().ToArray());
            Assert.Equal((AgentId, Schedule), (use.GetProperty("agentId").GetString(), use.GetProperty("triggerId").GetString()));
        }

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var removed = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().RemoveTriggerAsync(AgentId, Schedule, null, Admin);
            Assert.True(removed.Success);
        }
        using (var removed = await admin.DeleteAsync($"{Url}/{SetName}?expectedVersion=2"))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }
        using (var sets = await admin.GetAsync(Url))
        {
            Assert.Empty((await ReadAsync(sets)).GetProperty("sets").EnumerateArray());
        }
        using (var history = await admin.GetAsync($"{Url}/{SetName}/versions"))
        {
            Assert.All((await ReadAsync(history)).EnumerateArray(), item => Assert.Equal("superseded", item.GetProperty("status").GetString()));
        }

        var audit = app.Services.GetRequiredService<CapturedBusinessAuditSink>().Events
            .Where(evt => evt.Kind == NhAssistantAuditEventKind.AdminSubjectSetDefinitionChanged)
            .Select(evt => (evt.ObjectId, evt.AgentVersion, evt.ResultCode, evt.ActorId))
            .ToArray();
        Assert.Equal([(SetName, 1, "created", Admin), (SetName, 2, "changed", Admin), (SetName, 2, "removed", Admin)], audit);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_agent_package_carries_the_sets_its_triggers_name_locks_them_and_never_overwrites_a_set_it_did_not_bring(
        AssistantTestProvider provider)
    {
        await using var app = await StartAsync(provider);
        using var admin = app.CreateClient(Admin, admin: true);
        using (var saved = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }
        using (var other = await admin.PutAsJsonAsync($"{Url}/done-projects", new { description = "Done projects.", source = "project", filters = new[] { new { key = "status", @operator = "eq", value = "Done" } }, maxSubjectsPerTick = 5 }))
        {
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }
        Assert.True((await SaveScheduleAsync(app, AgentId)).Success);
        var locks = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>
        {
            [AgentId] = new Dictionary<string, IReadOnlyList<string>> { ["subjectSet:" + SetName] = ["maxSubjectsPerTick"] }
        };

        // The agent carries the set its schedule names, with its source, filters, order and maximum; never the
        // objects it lists, nor a set no trigger of it names.
        var exported = await PackagesAsync(app, packages => packages.ExportAsync([AgentId], new NhAssistantAgentPackageExportOptions("project-checks", Locks: locks), Admin));
        Assert.True(exported.Success, string.Join(", ", exported.AllErrorMessages));
        var agent = Assert.Single(exported.Data!.Package.Agents);
        var carried = Assert.Single(agent.SubjectSets!);
        Assert.Equal((SetName, "project", 2), (carried.Name, carried.Source, carried.MaxSubjectsPerTick));
        Assert.Equal(("status", "eq", "Active"), (carried.Filters![0].Key, carried.Filters[0].Operator, carried.Filters[0].Value));
        Assert.Equal(("deadline", "asc"), (carried.OrderBy![0].Key, carried.OrderBy[0].Direction));
        Assert.Contains("subjectSet:" + SetName, agent.Hashes!.Keys);
        Assert.Equal(["maxSubjectsPerTick"], agent.Locks!["subjectSet:" + SetName]);
        var json = NhAssistantAgentPackageFormat.Write(exported.Data.Package);
        Assert.DoesNotContain(ProjectA, json, StringComparison.Ordinal);
        Assert.DoesNotContain("done-projects", json, StringComparison.Ordinal);
        // As a folder of files, the set is a JSON file of its own next to the triggers (AO-13).
        var files = NhAssistantAgentPackageFiles.ToFiles(exported.Data.Package);
        Assert.Contains(files, file => file.Path == $"agents/{AgentId}/subject-sets/{SetName}.json");
        Assert.Equal(json, NhAssistantAgentPackageFormat.Write(NhAssistantAgentPackageFiles.FromFiles(files).Data!.Package));

        // On this host the set is as the package has it: the import links it and its lock holds.
        var preview = await PackagesAsync(app, packages => packages.PreviewImportAsync(exported.Data.Package, new NhAssistantAgentPackageImportOptions()));
        Assert.True(preview.Data!.Importable, Describe(preview.Data));
        var setPart = preview.Data.Parts.Single(part => part.Part == "subjectSet:" + SetName);
        Assert.Equal(NhAssistantPackagePartOutcomes.Unchanged, setPart.Outcome);
        Assert.Equal(["maxSubjectsPerTick"], setPart.LockedFields);
        Assert.True((await PackagesAsync(app, packages => packages.ImportAsync(exported.Data.Package, new NhAssistantAgentPackageImportOptions(), Admin))).Success);
        using (var locked = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 3, expectedVersion: 1)))
        {
            Assert.Equal(HttpStatusCode.BadRequest, locked.StatusCode);
            Assert.Equal([NhAssistantFieldErrors.Locked], (await ReadAsync(locked)).GetProperty("errors").GetProperty("maxSubjectsPerTick").EnumerateArray().Select(item => item.GetString()));
        }
        using (var described = await admin.PutAsJsonAsync($"{Url}/{SetName}", new { description = "Active projects first.", source = "project", filters = new[] { new { key = "status", @operator = "eq", value = "Active" } }, orderBy = new[] { new { key = "deadline", direction = "asc" } }, maxSubjectsPerTick = 2, expectedVersion = 1 }))
        {
            Assert.Equal(HttpStatusCode.OK, described.StatusCode);
        }
        using (var removal = await admin.DeleteAsync($"{Url}/{SetName}"))
        {
            Assert.Equal(HttpStatusCode.Conflict, removal.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.PackageLocked, (await ReadAsync(removal)).GetProperty("code").GetString());
        }

        // A next version of the package changes the set it brought, changed locally or not.
        var upgrade = Repackaged(exported.Data.Package, 2, carried with { MaxSubjectsPerTick = 1 });
        var changed = await PackagesAsync(app, packages => packages.PreviewImportAsync(upgrade, new NhAssistantAgentPackageImportOptions()));
        var changedPart = changed.Data!.Parts.Single(part => part.Part == "subjectSet:" + SetName);
        Assert.Equal((NhAssistantPackagePartOutcomes.Changed, true), (changedPart.Outcome, changedPart.ChangedLocally));
        Assert.True((await PackagesAsync(app, packages => packages.ImportAsync(upgrade, new NhAssistantAgentPackageImportOptions(), Admin))).Success);
        using (var versions = await admin.GetAsync($"{Url}/{SetName}/versions"))
        {
            var live = (await ReadAsync(versions)).EnumerateArray().First();
            Assert.Equal((3, 1), (live.GetProperty("version").GetInt32(), live.GetProperty("maxSubjectsPerTick").GetInt32()));
        }
        Assert.Contains(app.Services.GetRequiredService<CapturedBusinessAuditSink>().Events, evt =>
            evt.Kind == NhAssistantAuditEventKind.AdminSubjectSetDefinitionChanged && evt.ObjectId == SetName && evt.AgentVersion == 3 && evt.ResultCode == "changed");

        // A set the host has with another definition that the package did not bring is a conflict, and a set
        // whose source this host does not declare is refused with its code: nothing of the package is imported.
        var refused = Repackaged(
            exported.Data.Package,
            3,
            carried with { MaxSubjectsPerTick = 1 },
            new NhAssistantPackageSubjectSet("done-projects", "Projects that are done.", "project", 5, [new NhAssistantPackageSubjectSetFilter("status", "eq", "Done")]),
            new NhAssistantPackageSubjectSet("open-invoices", "Open invoices.", "invoice", 5));
        var refusal = await PackagesAsync(app, packages => packages.PreviewImportAsync(refused, new NhAssistantAgentPackageImportOptions()));
        Assert.False(refusal.Data!.Importable);
        var conflict = refusal.Data.Parts.Single(part => part.Part == "subjectSet:done-projects");
        Assert.Equal((NhAssistantPackagePartOutcomes.Refused, NhAssistantErrorCodes.SubjectSetConflict), (conflict.Outcome, conflict.Code));
        var unknownSource = refusal.Data.Parts.Single(part => part.Part == "subjectSet:open-invoices");
        Assert.Equal((NhAssistantPackagePartOutcomes.Refused, NhAssistantErrorCodes.SubjectSourceNotFound), (unknownSource.Outcome, unknownSource.Code));
        Assert.Equal([NhAssistantFieldErrors.NotFound], unknownSource.Errors!["source"]);
        Assert.False((await PackagesAsync(app, packages => packages.ImportAsync(refused, new NhAssistantAgentPackageImportOptions(), Admin))).Success);
        using (var sets = await admin.GetAsync(Url))
        {
            var listed = (await ReadAsync(sets)).GetProperty("sets").EnumerateArray().ToArray();
            Assert.Equal([SetName, "done-projects"], listed.Select(item => item.GetProperty("name").GetString()).Order(StringComparer.Ordinal).ToArray());
            Assert.Equal("Done projects.", listed.Single(item => item.GetProperty("name").GetString() == "done-projects").GetProperty("description").GetString());
        }
    }

    [Fact]
    public async Task A_source_code_did_not_declare_an_unknown_filter_or_order_field_and_a_name_in_code_are_refused_with_codes()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql);
        using var admin = app.CreateClient(Admin, admin: true);

        await AssertRefusedAsync(
            admin,
            SetName,
            new { description = "Invoices.", source = "invoice", maxSubjectsPerTick = 1 },
            HttpStatusCode.BadRequest,
            NhAssistantErrorCodes.SubjectSourceNotFound,
            ("source", NhAssistantFieldErrors.NotFound));
        await AssertRefusedAsync(
            admin,
            SetName,
            Projects([new { key = "budget", @operator = "gte", value = "100" }], []),
            HttpStatusCode.BadRequest,
            NhAssistantErrorCodes.SubjectSetFieldInvalid,
            ("filters[0].key", NhAssistantFieldErrors.NotFound));
        await AssertRefusedAsync(
            admin,
            SetName,
            Projects([new { key = "status", @operator = "contains", value = "Act" }], []),
            HttpStatusCode.BadRequest,
            NhAssistantErrorCodes.SubjectSetFieldInvalid,
            ("filters[0].operator", NhAssistantFieldErrors.NotFound));
        await AssertRefusedAsync(
            admin,
            SetName,
            Projects([new { key = "status", @operator = "eq", value = "Archived" }], []),
            HttpStatusCode.BadRequest,
            NhAssistantErrorCodes.SubjectSetFieldInvalid,
            ("filters[0].value", NhAssistantFieldErrors.Invalid));
        await AssertRefusedAsync(
            admin,
            SetName,
            Projects([], [new { key = "owner", direction = "asc" }]),
            HttpStatusCode.BadRequest,
            NhAssistantErrorCodes.SubjectSetFieldInvalid,
            ("orderBy[0].key", NhAssistantFieldErrors.NotFound));
        // The source allows at most 50 per tick.
        await AssertRefusedAsync(
            admin,
            SetName,
            ActiveProjects(maxSubjectsPerTick: 51),
            HttpStatusCode.BadRequest,
            NhAssistantAdminErrorCodes.ValidationFailed,
            ("maxSubjectsPerTick", NhAssistantFieldErrors.Invalid));
        using (var inCode = await admin.PutAsJsonAsync($"{Url}/code-projects", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            Assert.Equal(HttpStatusCode.Conflict, inCode.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.SubjectSetInCode, (await ReadAsync(inCode)).GetProperty("code").GetString());
        }

        using var sets = await admin.GetAsync(Url);
        var body = await ReadAsync(sets);
        Assert.Empty(body.GetProperty("sets").EnumerateArray());
        var source = Assert.Single(body.GetProperty("sources").EnumerateArray().ToArray());
        Assert.Equal(("project", "project", "id", 50, true), (
            source.GetProperty("name").GetString(),
            source.GetProperty("subjectType").GetString(),
            source.GetProperty("idField").GetString(),
            source.GetProperty("maxSubjectsPerTick").GetInt32(),
            source.GetProperty("available").GetBoolean()));
        Assert.Equal(["deadline", "status"], source.GetProperty("filterFields").EnumerateArray().Select(field => field.GetProperty("key").GetString()).Order().ToArray());
    }

    [Fact]
    public async Task An_agent_without_gateway_reads_cannot_use_a_set_and_a_tick_that_cannot_read_it_starts_nothing()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql);
        using var admin = app.CreateClient(Admin, admin: true);
        using (var saved = await admin.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        // At save: the reviewer answers to itself and reads nothing through the gateway.
        var refused = await SaveScheduleAsync(app, Reviewer);
        Assert.False(refused.Success);
        Assert.Equal(NhAssistantErrorCodes.SubjectSetUnreadable, NhAssistantResults.CodeOf(refused));
        Assert.Equal(NhAssistantFieldErrors.Invalid, NhAssistantResults.FieldErrorsOf(refused)["subjectSet"].Single());

        // At a tick: the reader refuses the reviewer with the same code before any read.
        var gateway = app.Services.GetRequiredService<SubjectSetGateway>();
        gateway.ClearCalls();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var set = scope.ServiceProvider.GetRequiredService<NhAssistantRegistrationState>().Snapshot!.DataSubjectSets[SetName];
            var read = await scope.ServiceProvider.GetRequiredService<INhAssistantDataSubjectSetReader>().ReadAsync(set, Reviewer, 10, CancellationToken.None);
            Assert.Equal(NhAssistantErrorCodes.SubjectSetUnreadable, NhAssistantResults.CodeOf(read));
        }
        Assert.Empty(gateway.Calls);

        // A tick whose source the gateway no longer publishes starts nothing and says why.
        Assert.True((await SaveScheduleAsync(app, AgentId)).Success);
        gateway.Published = false;
        var receipt = Assert.Single(await TickAsync(app));
        Assert.Equal((NhAssistantTriggerOutcomes.Rejected, NhAssistantErrorCodes.SubjectSourceNotFound), (receipt.Outcome, receipt.ReasonCode));
        var audit = Assert.Single(app.Services.GetRequiredService<CapturedBusinessAuditSink>().Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentSubjectSetRefused);
        Assert.Equal((AgentId, Schedule, SetName, NhAssistantErrorCodes.SubjectSourceNotFound), (audit.AgentId, audit.TriggerId, audit.ObjectId, audit.ResultCode));
    }

    [Fact]
    public async Task The_preview_reads_with_the_administrators_own_rights_bounded_with_the_count_and_only_administrators_reach_the_sets()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql);
        var gateway = app.Services.GetRequiredService<SubjectSetGateway>();
        // Many more active projects than a preview lists, which only the administrator may read.
        for (var index = 0; index < 30; index++)
        {
            gateway.Add(new GatewayProject($"ffffffff{index.ToString("D24", CultureInfo.InvariantCulture)}", "Active", new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(index), [Admin]));
        }

        using var admin = app.CreateClient(Admin, admin: true);
        using (var bounded = await admin.PostAsJsonAsync($"{Url}/preview", ActiveProjects(maxSubjectsPerTick: 50)))
        {
            Assert.Equal(HttpStatusCode.OK, bounded.StatusCode);
            var preview = await ReadAsync(bounded);
            Assert.Equal(34, preview.GetProperty("count").GetInt32());
            Assert.Equal(NhAssistantSubjectSetLimits.MaxPreviewSubjects, preview.GetProperty("subjects").GetArrayLength());
        }

        gateway.ClearCalls();
        using (var first = await admin.PostAsJsonAsync($"{Url}/preview", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            var preview = await ReadAsync(first);
            // The administrator reads B, which the agent may not, so it comes first.
            Assert.Equal(34, preview.GetProperty("count").GetInt32());
            Assert.Equal(2, preview.GetProperty("maxSubjectsPerTick").GetInt32());
            Assert.Equal(
                [(ProjectB, "Project bbbbbbbb"), (ProjectA, "Project aaaaaaaa")],
                preview.GetProperty("subjects").EnumerateArray().Select(item => (item.GetProperty("id").GetString(), item.GetProperty("displayName").GetString())).ToArray());
        }
        Assert.All(gateway.Calls, call => Assert.Equal(Admin, call.Reader));

        using var otherAdmin = app.CreateClient(OtherAdmin, admin: true);
        using (var nothing = await otherAdmin.PostAsJsonAsync($"{Url}/preview", ActiveProjects(maxSubjectsPerTick: 2)))
        {
            var preview = await ReadAsync(nothing);
            Assert.Equal(0, preview.GetProperty("count").GetInt32());
            Assert.Empty(preview.GetProperty("subjects").EnumerateArray());
        }

        // People without the administration policy reach none of it.
        using var person = app.CreateClient("user-1");
        var calls = gateway.Calls.Count;
        foreach (var response in new[]
                 {
                     await person.GetAsync(Url),
                     await person.GetAsync($"{Url}/{SetName}/versions"),
                     await person.PutAsJsonAsync($"{Url}/{SetName}", ActiveProjects(maxSubjectsPerTick: 2)),
                     await person.DeleteAsync($"{Url}/{SetName}"),
                     await person.PostAsJsonAsync($"{Url}/preview", ActiveProjects(maxSubjectsPerTick: 2))
                 })
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }
        Assert.Equal(calls, gateway.Calls.Count);
        using var anonymous = app.CreateClient(user: null, access: false);
        using var unauthenticated = await anonymous.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    private static object ActiveProjects(int maxSubjectsPerTick, int? expectedVersion = null)
    {
        return new
        {
            description = "Active projects, the earliest deadline first.",
            source = "project",
            filters = new[] { new { key = "Status", @operator = "EQ", value = "Active" } },
            orderBy = new[] { new { key = "deadline", direction = "asc" } },
            maxSubjectsPerTick,
            expectedVersion,
            reason = "Daily check of active projects."
        };
    }

    /// <summary>
    /// The package as a next version brings it: the agent with <paramref name="subjectSets"/> and without locks
    /// or hashes, as a tool may write it.
    /// </summary>
    private static NhAssistantAgentPackage Repackaged(NhAssistantAgentPackage package, int version, params NhAssistantPackageSubjectSet[] subjectSets)
    {
        var agent = package.Agents.Single() with { SubjectSets = subjectSets, Locks = null, Hashes = null };
        return package with { Package = package.Package with { Version = version }, Agents = [agent] };
    }

    private static async Task<T> PackagesAsync<T>(AssistantWebApplication app, Func<INhAssistantAgentPackages, Task<T>> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>());
    }

    private static string Describe(NhAssistantAgentPackagePreviewDto preview)
    {
        return string.Join(
            "; ",
            preview.Parts.Select(part => $"{part.AgentId}/{part.Part}: {part.Outcome} {part.Code} {string.Join(",", (part.Errors ?? new Dictionary<string, string[]>()).Select(error => error.Key + "=" + string.Join("|", error.Value)))}"));
    }

    private static object Projects(object[] filters, object[] orderBy)
    {
        return new { description = "Projects.", source = "project", filters, orderBy, maxSubjectsPerTick = 2 };
    }

    private static async Task AssertRefusedAsync(
        HttpClient admin,
        string name,
        object body,
        HttpStatusCode status,
        string code,
        (string Field, string Error) fieldError)
    {
        using var response = await admin.PutAsJsonAsync($"{Url}/{name}", body);
        Assert.Equal(status, response.StatusCode);
        var error = await ReadAsync(response);
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.Contains(fieldError.Error, error.GetProperty("errors").GetProperty(fieldError.Field).EnumerateArray().Select(item => item.GetString()));
    }

    private static async Task<TaskResult<NhAssistantDataTriggerDto>> SaveScheduleAsync(AssistantWebApplication app, string agentId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().SaveTriggerAsync(
            agentId,
            Schedule,
            new NhAssistantDataTriggerRequest(NhAssistantDataTriggerSources.Schedule, Cron: "0 7 * * *", SubjectSet: SetName, Message: "Daily check"),
            Admin);
    }

    private static async Task<IReadOnlyList<NhAssistantTriggerReceipt>> TickAsync(AssistantWebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<NhAssistantScheduledTriggerJob>();
        // Every tick is a minute of its own, so a later tick does not deduplicate against an earlier one.
        return await job.RunAsync(Schedule, DateTimeOffset.UtcNow.AddMinutes(Interlocked.Increment(ref _ticks)), CancellationToken.None);
    }

    private static int _ticks;

    private static async Task<string[]> SubjectsOfAsync(AssistantWebApplication app, IReadOnlyList<NhAssistantTriggerReceipt> receipts)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var runs = scope.ServiceProvider.GetRequiredService<NhAssistantRunStore>();
        var subjects = new List<string>();
        foreach (var receipt in receipts)
        {
            var thread = (await runs.FindThreadByConversationAsync(receipt.ConversationId!.Value, CancellationToken.None))!;
            subjects.Add(thread.SubjectId);
        }

        return subjects.ToArray();
    }

    private static async Task<bool> HasThreadAsync(AssistantWebApplication app, string projectId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var runs = scope.ServiceProvider.GetRequiredService<NhAssistantRunStore>();
        var subject = (await scope.ServiceProvider.GetRequiredService<NhAssistantSubjectAccessService>()
            .DescribeAsync(new NhAiSubjectRef("project", projectId), CancellationToken.None))!;
        return await runs.FindThreadAsync(subject.ScopeKey, AgentId, subject.Subject, CancellationToken.None) is not null
               || await runs.FindThreadAsync(subject.ScopeKey, AgentId, subject.Subject, CancellationToken.None, true) is not null;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider)
    {
        return AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<CapturedBusinessAuditSink>();
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, KnownAccountPrincipalFactory>());
                // Gateway reads need the host to issue a person's delegated read credential.
                services.AddSingleton<INhAiDelegatedReadSurface, TestReadSurface>();
                services.AddScoped<INhAiDelegatedReadCredentialIssuer, TestNoCredentialIssuer>();
                services.AddSingleton<SubjectSetGateway>();
                services.AddScoped<INhAiGatewayResources>(provider => provider.GetRequiredService<SubjectSetGateway>().For(provider));
                // Runs are recorded when they are queued, not executed by background operations.
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(provider => provider.GetRequiredService<RecordingOperations>().Service);
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: assistant => assistant
                .AddBusinessAuditSink<CapturedBusinessAuditSinkAdapter>()
                .AddSubjectType<TestSubjectResolver>()
                .AddAgent(AssistantTestData.Agent(Reviewer))
                .AddSubjectSet("code-projects", "Projects in code.", CodeProjectsAsync)
                .AddGatewaySubjectSource("project", "project", maxSubjectsPerTick: 50)
                .ConfigureAgent(AgentId, agent => agent
                    .ServiceAccount(Account)
                    .AllowGatewayReads())
                .ConfigureAgent(Reviewer, agent => agent.Grant("projects.*")),
            provider: provider);
    }

    private static async IAsyncEnumerable<NhAiSubjectRef> CodeProjectsAsync(
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        yield return new NhAiSubjectRef("project", ProjectA);
    }

    /// <summary>A project as the stand-in gateway lists it, with who may read it.</summary>
    internal sealed record GatewayProject(string Id, string Status, DateTimeOffset Deadline, IReadOnlyList<string> Readers);

    /// <summary>
    /// Stands in for the API bridge gateway: one resource of projects, filtered by status and deadline and
    /// ordered by deadline or name, of which every reader sees only the projects they may read. The reader is
    /// the person an agent's scope reads for when it allows gateway reads, otherwise the person of the request.
    /// </summary>
    internal sealed class SubjectSetGateway
    {
        private readonly List<GatewayProject> _projects =
        [
            new(ProjectA, "Active", new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero), [Account, Admin]),
            new(ProjectB, "Active", new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero), [Admin]),
            new(ProjectC, "Active", new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero), [Account, Admin]),
            new(ProjectD, "Done", new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero), [Account, Admin]),
            new(ProjectE, "Active", new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero), [Account, Admin])
        ];

        private readonly List<(string Reader, NhAiGatewayQuery Query)> _calls = [];

        public bool Published { get; set; } = true;

        public IReadOnlyList<(string Reader, NhAiGatewayQuery Query)> Calls
        {
            get
            {
                lock (_calls)
                {
                    return _calls.ToArray();
                }
            }
        }

        public void ClearCalls()
        {
            lock (_calls)
            {
                _calls.Clear();
            }
        }

        public void Add(GatewayProject project)
        {
            lock (_projects)
            {
                _projects.Add(project);
            }
        }

        public INhAiGatewayResources For(IServiceProvider services)
        {
            return new Reader(this, services);
        }

        private NhAiGatewayQueryResult Answer(string reader, NhAiGatewayQuery query)
        {
            lock (_calls)
            {
                _calls.Add((reader, query));
            }

            IEnumerable<GatewayProject> visible;
            lock (_projects)
            {
                visible = _projects.Where(project => project.Readers.Contains(reader)).ToArray();
            }
            foreach (var filter in query.Filters)
            {
                visible = filter.Key switch
                {
                    "status" when filter.Operator == "eq" => visible.Where(project => project.Status == filter.Value),
                    "status" when filter.Operator == "neq" => visible.Where(project => project.Status != filter.Value),
                    "deadline" when filter.Operator == "lte" => visible.Where(project => project.Deadline <= DateTimeOffset.Parse(filter.Value!, CultureInfo.InvariantCulture)),
                    "deadline" when filter.Operator == "gte" => visible.Where(project => project.Deadline >= DateTimeOffset.Parse(filter.Value!, CultureInfo.InvariantCulture)),
                    _ => throw new InvalidOperationException("The set reached the gateway with a filter it does not offer.")
                };
            }
            var ordered = visible.ToArray().AsEnumerable();
            foreach (var order in query.OrderBy.Reverse())
            {
                ordered = (order.Key, order.Direction) switch
                {
                    ("deadline", "desc") => ordered.OrderByDescending(project => project.Deadline),
                    ("deadline", _) => ordered.OrderBy(project => project.Deadline),
                    ("name", "desc") => ordered.OrderByDescending(project => project.Id, StringComparer.Ordinal),
                    _ => ordered.OrderBy(project => project.Id, StringComparer.Ordinal)
                };
            }

            var all = ordered.ToArray();
            if (query.CountOnly)
            {
                return new NhAiGatewayQueryResult([], all.Length);
            }

            var page = all
                .Skip((query.Page - 1) * query.ItemsPerPage)
                .Take(query.ItemsPerPage)
                .Select(project => JsonSerializer.SerializeToElement(
                    query.Fields.Contains("id")
                        ? new Dictionary<string, object> { ["id"] = project.Id }
                        : new Dictionary<string, object> { ["id"] = project.Id, ["status"] = project.Status }))
                .ToArray();
            return new NhAiGatewayQueryResult(page, all.Length);
        }

        private sealed class Reader(SubjectSetGateway owner, IServiceProvider services) : INhAiGatewayResources
        {
            public IReadOnlyCollection<string> ToolIds { get; } =
                ["sample-gateway.search-resources", "sample-gateway.describe-resource", "sample-gateway.query", "sample-gateway.get"];

            public Task<TaskResult<JsonElement>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
            {
                return Task.FromResult(TaskResult<JsonElement>.Failed("api-bridge-not-found", "Not used."));
            }

            public Task<TaskResult<JsonElement>> DescribeAsync(string resource, CancellationToken cancellationToken)
            {
                return Task.FromResult(TaskResult<JsonElement>.Failed("api-bridge-not-found", "Not used."));
            }

            public NhAiGatewayQueryShape? ShapeOf(string resource)
            {
                return owner.Published && resource == "project"
                    ? new NhAiGatewayQueryShape(
                        "project",
                        "Project",
                        [
                            new NhAiGatewayFilterField("status", "enum", ["eq", "neq"], ["Active", "OnHold", "Done"]),
                            new NhAiGatewayFilterField("deadline", "date-time", ["lte", "gte"], null)
                        ],
                        ["deadline", "name"],
                        ["id", "name", "status", "deadline"])
                    : null;
            }

            public Task<TaskResult<NhAiGatewayQueryResult>> QueryAsync(NhAiGatewayQuery query, CancellationToken cancellationToken)
            {
                var reader = NhAiAgentInvocationScopes.Current is { AllowGatewayReads: true } scope
                    ? scope.GatewayReadActorId!
                    : services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "nobody";
                return Task.FromResult(TaskResult<NhAiGatewayQueryResult>.Succeeded(owner.Answer(reader, query)));
            }
        }
    }
}
