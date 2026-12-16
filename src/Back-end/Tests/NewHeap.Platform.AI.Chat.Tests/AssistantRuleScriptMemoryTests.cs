using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentBuilder;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Scripting;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// The working memory of rule scripts (AO-7, lane RM): a live script reads its thread's memory as
/// <c>memory</c> and keeps a patch with <c>updateMemory</c> under the memory schema, so its next run resumes
/// from its cursor; a patch that does not fit changes nothing; a dry run and a candidate in shadow record the
/// patch with what the memory would become and keep nothing. An agent created in the administration has a
/// memory through a JSON Schema in its run settings, checked when saved, carried by agent packages; without
/// one <c>memory</c> is null and every patch is refused with a code. Only administrators save it. On both
/// relational providers.
/// </summary>
public sealed class AssistantRuleScriptMemoryTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string CodeAgent = "project-assistant";
    private const string AdminAgent = "intake-round";
    private const string Administrator = "admin-1";
    private const string OtherAdministrator = "admin-2";
    private const string PackageId = "intake-round-package";
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 7, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The schema of the intake round's memory: a cursor of the items it handled, from 0, and nothing else.
    /// </summary>
    private const string CursorSchema = """
        {
          "type": "object",
          "properties": {
            "cursor": { "type": "integer", "minimum": 0, "description": "The last item the round handled." },
            "seen": { "type": "array", "items": { "type": "string" }, "maxItems": 10 }
          },
          "additionalProperties": false
        }
        """;

    /// <summary>
    /// Resumes from the cursor in memory, moves it one on and ends with what happened.
    /// </summary>
    private const string CursorScript = """
        const cursor = memory?.cursor ?? 0;
        const saved = await updateMemory({ cursor: cursor + 1 });
        done("Cursor " + cursor + " to " + (saved.memory?.cursor ?? "none") + " (" + (saved.code ?? "kept") + ").");
        """;

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_live_script_resumes_from_its_cursor_and_a_patch_outside_the_schema_changes_nothing(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        Assert.True((await SaveScriptAsync(host, CodeAgent, CursorScript, 0, live: true)).Success);

        // The first run starts from an empty memory, the next one from where the first stopped.
        var first = await RunAsync(host, CodeAgent);
        var second = await RunAsync(host, CodeAgent);
        Assert.Equal((NhAssistantTurnStatuses.Completed, NhAssistantRunKinds.Rule), (first.Outcome, first.Kind));
        Assert.Contains("Cursor 0 to 1 (kept).", await AnswerAsync(host, first), StringComparison.Ordinal);
        Assert.Contains("Cursor 1 to 2 (kept).", await AnswerAsync(host, second), StringComparison.Ordinal);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, CodeAgent));
        Assert.Equal(0, host.Services.GetRequiredService<AlertRuleScript>().Runs);

        // A value of the wrong type and a property the type does not have are refused with a code the script
        // sees, as UpdateMemoryAsync returns false to a code rule; the memory stays as it was.
        Assert.True((await SaveScriptAsync(host, CodeAgent, """
            const wrongType = await updateMemory({ cursor: "three" });
            const unknown = await updateMemory({ other: 1 });
            done([wrongType.updated, wrongType.code, unknown.code].join("|"));
            """, 1, live: true)).Success);
        var refused = await RunAsync(host, CodeAgent);
        Assert.Equal(NhAssistantTurnStatuses.Completed, refused.Outcome);
        Assert.Contains(
            "false|" + NhAssistantErrorCodes.MemoryInvalid + "|" + NhAssistantErrorCodes.MemoryInvalid,
            await AnswerAsync(host, refused),
            StringComparison.Ordinal);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, CodeAgent));

        // The catalog the editor shows names the schema the memory follows, generated from Memory<TMemory>.
        var catalog = await RuleScriptsAsync(host, scripts => scripts.GetCatalogAsync(CodeAgent, null));
        Assert.Equal(1, catalog.Data!.MemorySchemaVersion);
        Assert.Contains("\"cursor\"", catalog.Data.MemorySchema, StringComparison.Ordinal);
        Assert.Contains("updateMemory", catalog.Data.PlatformFunctions, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_dry_run_and_a_candidate_in_shadow_record_the_patch_with_what_the_memory_would_become_and_keep_nothing(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        Assert.True((await SaveScriptAsync(host, CodeAgent, CursorScript, 0, live: true)).Success);
        await RunAsync(host, CodeAgent);
        Assert.Equal("""{"cursor":1}""", await MemoryAsync(host, CodeAgent));

        // A candidate in shadow that jumps ten ahead and remembers what it saw, then tries a value that does not fit.
        const string jumping = """
            const cursor = memory?.cursor ?? 0;
            const moved = await updateMemory({ cursor: cursor + 10 });
            const seen = await updateMemory({ seen: [subject.id] });
            const wrong = await updateMemory({ cursor: "far" });
            done([run.mode, moved.updated, moved.code, seen.memory.cursor, wrong.code].join("|"));
            """;
        var candidate = await SaveScriptAsync(host, CodeAgent, jumping, 1, live: false, shadow: true);
        Assert.True(candidate.Success, string.Join(",", candidate.AllErrorMessages));

        // The live script moves the cursor on; the candidate saw the same memory and kept nothing.
        var run = await RunAsync(host, CodeAgent);
        Assert.Equal(NhAssistantTurnStatuses.Completed, run.Outcome);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, CodeAgent));
        var shadowRun = Assert.Single(await RuleScriptsAsync(host, scripts => scripts.GetShadowRunsAsync(CodeAgent, null, 2)));
        var shadowSubject = Assert.Single(shadowRun.Subjects);
        Assert.Equal("shadow|false|" + NhAssistantRuleScriptCodes.DryRunWrite + "|11|" + NhAssistantErrorCodes.MemoryInvalid, shadowSubject.End!.Text);
        Assert.Equal(
            [
                (1, NhAssistantRuleScriptMemoryOutcomes.WouldUpdate, (string?)null, """{"cursor":11}""", """{"cursor":11}"""),
                (2, NhAssistantRuleScriptMemoryOutcomes.WouldUpdate, null, """{"seen":["global"]}""", """{"cursor":11,"seen":["global"]}"""),
                (3, NhAssistantRuleScriptMemoryOutcomes.Refused, NhAssistantErrorCodes.MemoryInvalid, """{"cursor":"far"}""", null)
            ],
            shadowSubject.MemoryPatches.Select(patch => (patch.Update, patch.Outcome, patch.Code, patch.Patch, patch.Memory)).ToArray());

        // A dry run reads the memory the live runs kept and leaves it alone.
        var dryRun = await RuleScriptsAsync(host, scripts => scripts.DryRunAsync(
            CodeAgent,
            null,
            2,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(NhAiSystemSubjects.Global.Type, NhAiSystemSubjects.Global.Id)]),
            new NhAssistantRuleScriptAuthor(Administrator)));
        Assert.True(dryRun.Success, string.Join(",", dryRun.AllErrorMessages));
        var drySubject = Assert.Single(dryRun.Data!.Subjects);
        Assert.Equal("dry-run|false|" + NhAssistantRuleScriptCodes.DryRunWrite + "|12|" + NhAssistantErrorCodes.MemoryInvalid, drySubject.End!.Text);
        Assert.Equal("""{"cursor":12}""", drySubject.MemoryPatches[0].Memory);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, CodeAgent));
        Assert.Equal(dryRun.Data.Id, (await RuleScriptsAsync(host, scripts => scripts.GetDryRunAsync(CodeAgent, null, 2)))!.Id);
        Assert.Equal(
            NhAssistantRuleScriptMemoryOutcomes.Refused,
            (await RuleScriptsAsync(host, scripts => scripts.GetDryRunAsync(CodeAgent, null, 2)))!.Subjects[0].MemoryPatches[2].Outcome);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_administration_agent_keeps_memory_under_the_schema_its_run_settings_hold(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        await CreateAdminAgentAsync(host);

        // Without a schema the agent keeps no memory: memory is null and every patch is refused with a code.
        Assert.True((await SaveSettingsAsync(host, Settings())).Success);
        Assert.True((await SaveScriptAsync(host, AdminAgent, CursorScript, 0, live: true)).Success);
        var none = await RunAsync(host, AdminAgent);
        Assert.Contains("Cursor 0 to none (" + NhAssistantErrorCodes.MemoryNotConfigured + ").", await AnswerAsync(host, none), StringComparison.Ordinal);
        Assert.Null((await RuleScriptsAsync(host, scripts => scripts.GetCatalogAsync(AdminAgent, null))).Data!.MemorySchema);

        // A schema that is not JSON, describes no object, uses a keyword the platform does not enforce or is
        // too long is refused, as is a schema without its version and a version without a schema.
        Assert.Equal(("memorySchema", NhAssistantFieldErrors.Invalid), FieldError(await SaveSettingsAsync(host, Settings("{ not json", 1, expectedVersion: 1))));
        Assert.Equal(("memorySchema", NhAssistantFieldErrors.Invalid), FieldError(await SaveSettingsAsync(host, Settings("""{"type":"array"}""", 1, expectedVersion: 1))));
        var pattern = await SaveSettingsAsync(host, Settings("""{"type":"object","properties":{"code":{"type":"string","pattern":"^[A-Z]+$"}}}""", 1, expectedVersion: 1));
        Assert.Equal(("memorySchema", NhAssistantFieldErrors.Invalid), FieldError(pattern));
        Assert.Contains("memory.code: the keyword \"pattern\" is not supported", string.Join(" ", pattern.AllErrorMessages), StringComparison.Ordinal);
        var tooLong = "{\"type\":\"object\",\"description\":\"" + new string('x', NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength) + "\"}";
        Assert.Equal(("memorySchema", NhAssistantFieldErrors.TooLong), FieldError(await SaveSettingsAsync(host, Settings(tooLong, 1, expectedVersion: 1))));
        Assert.Equal(("memorySchemaVersion", NhAssistantFieldErrors.Required), FieldError(await SaveSettingsAsync(host, Settings(CursorSchema, null, expectedVersion: 1))));
        Assert.Equal(("memorySchemaVersion", NhAssistantFieldErrors.Invalid), FieldError(await SaveSettingsAsync(host, Settings(null, 2, expectedVersion: 1))));

        // With a schema the agent keeps a memory as an agent in code does: its rule script resumes from its cursor.
        var saved = await SaveSettingsAsync(host, Settings(CursorSchema, 1, expectedVersion: 1));
        Assert.True(saved.Success, string.Join(",", saved.AllErrorMessages));
        Assert.Equal((CursorSchema.Trim(), 1), (saved.Data!.MemorySchema, saved.Data.MemorySchemaVersion));
        Assert.Equal(CursorSchema.Trim(), State(host).AgentRuns[AdminAgent].MemorySchema);
        var first = await RunAsync(host, AdminAgent);
        var second = await RunAsync(host, AdminAgent);
        Assert.Contains("Cursor 0 to 1 (kept).", await AnswerAsync(host, first), StringComparison.Ordinal);
        Assert.Contains("Cursor 1 to 2 (kept).", await AnswerAsync(host, second), StringComparison.Ordinal);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, AdminAgent));
        var catalog = (await RuleScriptsAsync(host, scripts => scripts.GetCatalogAsync(AdminAgent, null))).Data!;
        Assert.Equal((CursorSchema.Trim(), 1), (catalog.MemorySchema, catalog.MemorySchemaVersion));

        // Its model gets the memory functions with the schema, as for Memory<TMemory>.
        var functions = host.Services.GetRequiredService<NhAssistantMemoryService>()
            .CreateFunctions(Guid.NewGuid(), State(host).AgentRuns[AdminAgent]);
        Assert.Equal(["memory_get", "memory_update"], functions.Select(function => function.Name));
        Assert.Contains("\"additionalProperties\": false", functions[1].Description, StringComparison.Ordinal);

        // A patch outside the schema is refused with the place it does not fit, and nothing changes.
        Assert.True((await SaveScriptAsync(host, AdminAgent, """
            const saved = await updateMemory({ cursor: -1, other: true });
            done(saved.code + "|" + saved.message);
            """, 1, live: true)).Success);
        var outside = await RunAsync(host, AdminAgent);
        Assert.Contains(NhAssistantErrorCodes.MemoryInvalid + "|The memory does not fit its schema: memory.cursor: at least 0.", await AnswerAsync(host, outside), StringComparison.Ordinal);
        Assert.Equal("""{"cursor":2}""", await MemoryAsync(host, AdminAgent));

        // A save that leaves the schema out keeps it; a new version whose schema the memory no longer fits
        // clears it before the next run reads it.
        var kept = await SaveSettingsAsync(host, Settings(null, null, expectedVersion: 2) with { RetryCount = 1 });
        Assert.Equal((CursorSchema.Trim(), 1), (kept.Data!.MemorySchema, kept.Data.MemorySchemaVersion));
        Assert.True((await SaveSettingsAsync(host, Settings("""{"type":"object","properties":{"cursor":{"type":"integer","maximum":1}},"additionalProperties":false}""", 2, expectedVersion: 3))).Success);
        Assert.True((await SaveScriptAsync(host, AdminAgent, CursorScript, 2, live: true)).Success);
        var cleared = await RunAsync(host, AdminAgent);
        Assert.Contains("Cursor 0 to 1 (kept).", await AnswerAsync(host, cleared), StringComparison.Ordinal);
        Assert.Equal("""{"cursor":1}""", await MemoryAsync(host, AdminAgent));

        // An empty schema removes the memory again.
        var removed = await SaveSettingsAsync(host, Settings(string.Empty, null, expectedVersion: 4));
        Assert.Equal((null, null), (removed.Data!.MemorySchema, removed.Data.MemorySchemaVersion));
        Assert.Null(State(host).AgentRuns[AdminAgent].MemorySchema);
        var gone = await RunAsync(host, AdminAgent);
        Assert.Contains("(" + NhAssistantErrorCodes.MemoryNotConfigured + ")", await AnswerAsync(host, gone), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_agent_package_carries_the_memory_schema_and_locks_it(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        await CreateAdminAgentAsync(host);
        Assert.True((await SaveSettingsAsync(host, Settings())).Success);

        // Without a schema the package leaves it out, so its hash stays as it was before the schema existed.
        var plain = await PackagesAsync(host, packages => packages.ExportAsync([AdminAgent], new NhAssistantAgentPackageExportOptions(PackageId), Administrator));
        Assert.Null(Assert.Single(plain.Data!.Package.Agents).RunSettings!.MemorySchema);
        Assert.DoesNotContain("memorySchema", NhAssistantAgentPackageFormat.Write(plain.Data.Package), StringComparison.Ordinal);

        Assert.True((await SaveSettingsAsync(host, Settings(CursorSchema, 3, expectedVersion: 1))).Success);
        var exported = await PackagesAsync(host, packages => packages.ExportAsync([AdminAgent], new NhAssistantAgentPackageExportOptions(PackageId), Administrator));
        var exportedAgent = Assert.Single(exported.Data!.Package.Agents);
        Assert.Equal((CursorSchema.Trim(), 3), (exportedAgent.RunSettings!.MemorySchema, exportedAgent.RunSettings.MemorySchemaVersion));
        Assert.NotEqual(Assert.Single(plain.Data.Package.Agents).Hashes!["runSettings"], exportedAgent.Hashes!["runSettings"]);
        var read = NhAssistantAgentPackageFormat.Read(NhAssistantAgentPackageFormat.Write(exported.Data.Package));
        Assert.True(read.Success);

        // Imported as another agent, the schema arrives; one that is no schema refuses the part as a save does.
        var copy = exportedAgent with { Id = "intake-round-copy", Hashes = null };
        var invalid = exported.Data.Package with
        {
            Package = new NhAssistantAgentPackageInfo("intake-round-invalid", 1),
            Agents = [copy with { RunSettings = copy.RunSettings! with { MemorySchema = """{"type":"object","anyOf":[]}""" } }]
        };
        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(invalid, new NhAssistantAgentPackageImportOptions())))!.Data!;
        Assert.False(preview.Importable);
        Assert.Equal([NhAssistantFieldErrors.Invalid], preview.Parts.Single(part => part.Part == NhAssistantPackagePartKinds.RunSettings).Errors!["memorySchema"]);
        // The copy arrives linked to its package, which locks the schema like any field of the run settings.
        Assert.Contains("memorySchema", NhAssistantPackageLockFields.RunSettings);
        var lockedCopy = copy with
        {
            Locks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [NhAssistantPackagePartKinds.RunSettings] = ["memorySchema"] }
        };
        var package = exported.Data.Package with { Package = new NhAssistantAgentPackageInfo("intake-round-copy", 1), Agents = [lockedCopy] };
        var imported = await PackagesAsync(host, packages => packages.ImportAsync(package, new NhAssistantAgentPackageImportOptions(), Administrator));
        Assert.True(imported.Success, string.Join(", ", imported.AllErrorMessages));
        Assert.Equal((CursorSchema.Trim(), 3), (State(host).AgentRuns["intake-round-copy"].MemorySchema, State(host).AgentRuns["intake-round-copy"].MemorySchemaVersion));

        // The same schema written differently is no change; another schema is refused while the lock holds.
        var current = (await ConfigureAsync(host, configuration => configuration.GetAsync("intake-round-copy")))!.RunSettings!;
        var reformatted = await ConfigureAsync(host, configuration => configuration.SaveRunSettingsAsync(
            "intake-round-copy",
            Settings(JsonSerializer.Serialize(JsonDocument.Parse(CursorSchema).RootElement), 3, current.Version),
            Administrator));
        Assert.True(reformatted.Success, string.Join(", ", reformatted.AllErrorMessages));
        Assert.Equal(
            ("memorySchema", NhAssistantFieldErrors.Locked),
            FieldError(await ConfigureAsync(host, configuration => configuration.SaveRunSettingsAsync(
                "intake-round-copy",
                Settings(CursorSchema, 4, current.Version + 1),
                Administrator))));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Only_an_administrator_saves_a_memory_schema_over_http_and_a_dry_run_names_the_patch(AssistantTestProvider provider)
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services => services.AddNewHeapPlatformAIScripting(),
            assistantBuilder: assistant => assistant.UseRuleScriptsAsData(scripts => scripts.ForAgentsCreatedInAdministration()),
            provider: provider);
        using var user = app.CreateClient();
        using var admin = app.CreateClient(Administrator, admin: true);
        using (var created = await admin.PostAsync("/api/assistant/admin/agents", ServerSentEventReader.Json(new
               {
                   id = AdminAgent,
                   displayName = "Intake round",
                   description = "Goes through new intake items.",
                   instructions = "Handle the next intake items.",
                   toolSelectors = new[] { "projects.*" },
                   mcpServerIds = Array.Empty<string>(),
                   autonomy = "propose",
                   worksOnApplication = true
               })))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var route = $"/api/assistant/admin/agents/{AdminAgent}/run-settings";
        var body = new { accountability = "agent", memorySchema = CursorSchema, memorySchemaVersion = 1 };

        // Without the administration policy nothing is saved.
        using var forbidden = await user.PutAsync(route, ServerSentEventReader.Json(body));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // A schema the platform does not enforce is a content-free field error.
        using var refused = await admin.PutAsync(route, ServerSentEventReader.Json(new { accountability = "agent", memorySchema = """{"type":"object","$ref":"#/x"}""", memorySchemaVersion = 1 }));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var refusal = await ReadJsonAsync(refused);
        Assert.Equal(NhAssistantAdminErrorCodes.ValidationFailed, refusal.GetProperty("code").GetString());
        Assert.Equal(NhAssistantFieldErrors.Invalid, refusal.GetProperty("errors").GetProperty("memorySchema")[0].GetString());

        using var saved = await admin.PutAsync(route, ServerSentEventReader.Json(body));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var settings = await ReadJsonAsync(saved);
        Assert.Equal((CursorSchema.Trim(), 1), (settings.GetProperty("memorySchema").GetString(), settings.GetProperty("memorySchemaVersion").GetInt32()));

        // The script's catalog names the schema; a dry run returns the recorded patch.
        var scripts = $"/api/assistant/admin/agents/{AdminAgent}/rule-script";
        using var catalog = await admin.GetAsync(scripts + "/catalog");
        Assert.Equal(CursorSchema.Trim(), (await ReadJsonAsync(catalog)).GetProperty("memorySchema").GetString());
        using var version = await admin.PostAsync(scripts + "/versions", ServerSentEventReader.Json(new { script = CursorScript, writes = Array.Empty<string>(), expectedRevision = 0 }));
        Assert.Equal(HttpStatusCode.OK, version.StatusCode);
        using var dryRun = await admin.PostAsync(scripts + "/versions/1/dry-run", ServerSentEventReader.Json(new { subjects = new[] { new { type = "nh-system", id = "global" } } }));
        Assert.Equal(HttpStatusCode.OK, dryRun.StatusCode);
        var patch = Assert.Single((await ReadJsonAsync(dryRun)).GetProperty("subjects")[0].GetProperty("memoryPatches").EnumerateArray());
        Assert.Equal(
            (1, NhAssistantRuleScriptMemoryOutcomes.WouldUpdate, """{"cursor":1}""", """{"cursor":1}"""),
            (patch.GetProperty("update").GetInt32(), patch.GetProperty("outcome").GetString(), patch.GetProperty("patch").GetString(), patch.GetProperty("memory").GetString()));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_builder_names_a_missing_memory_schema_and_sets_it_after_the_approval(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("builder_read_agent", new { input = new { agentId = AdminAgent } })
            .RespondWithText("The rule script keeps a cursor, but the agent has no memory schema.")
            .RespondWithFunctionCall("builder_save_run_settings", new
            {
                input = new
                {
                    agentId = AdminAgent,
                    expectedVersion = 1,
                    memorySchema = JsonDocument.Parse(CursorSchema).RootElement,
                    memorySchemaVersion = 1,
                    reason = "The round keeps its cursor."
                }
            })
            .RespondWithFunctionCall("builder_read_agent", new { input = new { agentId = AdminAgent } })
            .RespondWithText("The round keeps its cursor now.");
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            model,
            configure: services => services.AddNewHeapPlatformAIScripting(),
            assistantBuilder: assistant => assistant
                .AddAgentBuilder()
                .UseRuleScriptsAsData(scripts => scripts.ForAgentsCreatedInAdministration()),
            provider: provider);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
            Assert.True((await configuration.CreateAgentAsync(
                new NhAssistantAgentRequest(AdminAgent, "Intake round", "Goes through new intake items.", "Handle the next intake items.", ["projects.*"], NhAiAutonomyLevel.Propose, WorksOnApplication: true),
                Administrator)).Success);
            Assert.True((await configuration.SaveRunSettingsAsync(AdminAgent, Settings(), Administrator)).Success);
            Assert.True((await scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>().SaveAsync(
                AdminAgent,
                null,
                new NhAssistantRuleScriptSaveRequest(CursorScript, [], 0),
                new NhAssistantRuleScriptAuthor(Administrator))).Success);
        }

        using var administrator = app.CreateClient(Administrator, admin: true);
        var conversation = await CreateBuilderConversationAsync(administrator);

        // The blocker names the setting and the tool that sets it.
        await SendAsync(administrator, conversation, "Why does the intake round forget where it was?");
        var blocker = FunctionResult(model, 0).GetProperty("data").GetProperty("blockers").EnumerateArray()
            .Single(item => item.GetProperty("code").GetString() == "memory-schema-missing");
        Assert.Equal(("memorySchema", NhAssistantAgentBuilderTools.SaveRunSettings), (blocker.GetProperty("setting").GetString(), blocker.GetProperty("fix").GetString()));

        // The schema waits for the approval on a card that names it, and is then saved with its version.
        var asked = await SendAsync(administrator, conversation, "Give it a memory for its cursor.");
        var card = Assert.Single(asked, evt => evt.Name == "approval.required").Data;
        Assert.Contains(
            card.GetProperty("presentation").GetProperty("fields").EnumerateArray(),
            field => field.GetProperty("label").GetString() is "Memory schema version" or "Versie van het geheugenschema" && field.GetProperty("value").GetString() == "1");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.Null((await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().GetAsync(AdminAgent))!.RunSettings!.MemorySchema);
        }

        await DecideAsync(administrator, conversation, card, "approve");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var settings = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().GetAsync(AdminAgent))!.RunSettings!;
            Assert.Equal(1, settings.MemorySchemaVersion);
            Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(CursorSchema).RootElement, JsonDocument.Parse(settings.MemorySchema!).RootElement), settings.MemorySchema);
        }

        Assert.DoesNotContain(
            FunctionResult(model, 2).GetProperty("data").GetProperty("blockers").EnumerateArray(),
            item => item.GetProperty("code").GetString() == "memory-schema-missing");
    }

    private async Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<TimeProvider>(new AssistantTestClock(Start));
                services.AddSingleton<AlertTestSubjects>();
                services.AddSingleton<AlertRuleScript>();
                services.AddSingleton(Substitute.For<INhBackgroundOperationService>());
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, AlertPrincipalFactory>());
                services.AddNewHeapPlatformAIScripting();
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<AlertTestSubjectResolver>()
                .ConfigureAgent(CodeAgent, agent => agent
                    .WorksOnApplication()
                    .Grant("projects.*")
                    .UseRuleHandler<AlertTestRules>()
                    // The working memory of an agent in code: its schema is the type.
                    .Memory<IntakeMemory>(1))
                .UseRuleScriptsAsData(scripts => scripts
                    .ForAgent(CodeAgent)
                    .ForAgentsCreatedInAdministration()));
    }

    private static async Task CreateAdminAgentAsync(AssistantTestHost host)
    {
        var created = await ConfigureAsync(host, configuration => configuration.CreateAgentAsync(
            new NhAssistantAgentRequest(AdminAgent, "Intake round", "Goes through new intake items.", "Handle the next intake items.", ["projects.*"], NhAiAutonomyLevel.Propose, WorksOnApplication: true),
            Administrator));
        Assert.True(created.Success, string.Join(", ", created.AllErrorMessages));
    }

    /// <summary>
    /// The run settings of the intake round: it answers for itself, with the memory schema and version given.
    /// </summary>
    private static NhAssistantAgentRunSettingsRequest Settings(string? memorySchema = null, int? memorySchemaVersion = null, int? expectedVersion = null)
    {
        return new NhAssistantAgentRunSettingsRequest(NhAssistantAccountabilities.Agent, ExpectedVersion: expectedVersion, Reason: "Go through the intake")
        {
            MemorySchema = memorySchema,
            MemorySchemaVersion = memorySchemaVersion
        };
    }

    private static Task<TaskResult<NhAssistantAgentRunSettingsDto>> SaveSettingsAsync(AssistantTestHost host, NhAssistantAgentRunSettingsRequest request)
    {
        return ConfigureAsync(host, configuration => configuration.SaveRunSettingsAsync(AdminAgent, request, Administrator));
    }

    /// <summary>
    /// Saves a rule script of the agent's own rules, live or as a candidate, by another administrator than
    /// the one who changes the run settings.
    /// </summary>
    private static Task<TaskResult<NhAssistantRuleScriptVersionDto>> SaveScriptAsync(
        AssistantTestHost host,
        string agentId,
        string script,
        int revision,
        bool live,
        bool shadow = false)
    {
        return RuleScriptsAsync(host, scripts => scripts.SaveAsync(
            agentId,
            null,
            new NhAssistantRuleScriptSaveRequest(script, [], revision, null, live, shadow),
            new NhAssistantRuleScriptAuthor(OtherAdministrator)));
    }

    private static async Task<T> RuleScriptsAsync<T>(AssistantTestHost host, Func<INhAssistantRuleScripts, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>());
    }

    private static async Task<T> ConfigureAsync<T>(AssistantTestHost host, Func<INhAssistantAgentConfiguration, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>());
    }

    private static async Task<T> PackagesAsync<T>(AssistantTestHost host, Func<INhAssistantAgentPackages, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>());
    }

    /// <summary>
    /// The one field error of a refused save.
    /// </summary>
    private static (string Field, string Error) FieldError(TaskResult result)
    {
        Assert.False(result.Success);
        Assert.Equal(NhAssistantAdminErrorCodes.ValidationFailed, NhAssistantResults.CodeOf(result));
        var (field, errors) = Assert.Single(NhAssistantResults.FieldErrorsOf(result));
        return (field, Assert.Single(errors));
    }

    /// <summary>
    /// The working memory of the agent's live thread about the whole application.
    /// </summary>
    private static async Task<string?> MemoryAsync(AssistantTestHost host, string agentId)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var thread = await context.Threads
            .AsNoTracking()
            .SingleAsync(item => item.AgentId == agentId
                && item.SubjectType == NhAiSystemSubjects.Global.Type
                && item.SubjectId == NhAiSystemSubjects.Global.Id
                && !item.Shadow);
        return thread.MemoryJson;
    }

    /// <summary>
    /// The text of the rule turn's answer in the thread.
    /// </summary>
    private static async Task<string> AnswerAsync(AssistantTestHost host, RunResult run)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var message = await context.Messages
            .AsNoTracking()
            .Where(item => item.ConversationId == run.ConversationId && item.TurnId == run.TurnId && item.Role == NhAssistantMessageRoles.Assistant)
            .SingleAsync();
        return message.PartsJson;
    }

    /// <summary>
    /// A headless run of the agent on the whole application in its live thread, without an initiator.
    /// </summary>
    private static async Task<RunResult> RunAsync(AssistantTestHost host, string agentId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var info = (await services.GetRequiredService<NhAssistantSubjectAccessService>().DescribeAsync(NhAiSystemSubjects.Global, CancellationToken.None))!;
        var agent = (await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(agentId, includeDisabled: true, CancellationToken.None))!;
        var thread = (await services.GetRequiredService<NhAssistantThreadService>().GetOrCreateAsync(agent, info, CancellationToken.None)).Data!;
        var run = new AssistantRun
        {
            Id = Guid.NewGuid(),
            ConversationId = thread.ConversationId,
            TriggerId = "intake-round",
            AccountableOwnerId = thread.AccountableOwnerId,
            Status = NhAssistantRunStatuses.Queued,
            AgentVersion = agent.Definition.Version,
            CreatedAt = DateTimeOffset.UtcNow,
            ConcurrencyStamp = Guid.NewGuid()
        };
        await services.GetRequiredService<NhAssistantRunStore>().AddRunAsync(run, CancellationToken.None);
        var options = services.GetRequiredService<NhAssistantRegistrationState>().AgentRuns[agentId];
        var agentTurn = new NhAssistantAgentTurnContext(thread, info, options, run.Id, run.TriggerId, null, thread.AccountableOwnerId, IsRequestTurn: false);
        var result = await services.GetRequiredService<INhAssistantTurnRunner>().RunAgentTurnAsync(
            new NhAssistantAgentTurnRequest(agentTurn, [new NhAssistantAgentTurnInput(Guid.NewGuid(), null, run.TriggerId, "Next round.")]),
            CancellationToken.None);
        return new RunResult(result.Outcome, result.ErrorCode, result.Kind, result.TurnId, thread.ConversationId);
    }

    private static NhAssistantRegistrationState State(AssistantTestHost host)
    {
        return host.Services.GetRequiredService<NhAssistantRegistrationState>();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static JsonElement FunctionResult(NhAiScriptedChatClient model, int index)
    {
        var result = model.FunctionResults[index].Result;
        return result is JsonElement element ? element : JsonSerializer.SerializeToElement(result);
    }

    private static async Task<Guid> CreateBuilderConversationAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/assistant/conversations", ServerSentEventReader.Json(new { agentId = NhAssistantAgentBuilderIds.AgentId }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<IReadOnlyList<ServerSentEventReader.ServerSentEvent>> SendAsync(HttpClient client, Guid conversationId, string text)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/messages",
            ServerSentEventReader.Json(new { text, clientMessageId = Guid.NewGuid().ToString("N") }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ServerSentEventReader.ReadAllAsync(response)).Events;
    }

    private static async Task DecideAsync(HttpClient client, Guid conversationId, JsonElement approval, string decision)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/approvals/{approval.GetProperty("approvalId").GetString()}/decide",
            ServerSentEventReader.Json(new { decision, expectedProposalHash = approval.GetProperty("proposalHash").GetString() }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await ServerSentEventReader.ReadAllAsync(response);
    }

    private sealed record RunResult(string Outcome, string? ErrorCode, string Kind, Guid? TurnId, Guid ConversationId);

    /// <summary>The working memory of the agent in code: the cursor of the items it handled.</summary>
    public sealed class IntakeMemory
    {
        public int Cursor { get; set; }

        public List<string>? Seen { get; set; }
    }
}
