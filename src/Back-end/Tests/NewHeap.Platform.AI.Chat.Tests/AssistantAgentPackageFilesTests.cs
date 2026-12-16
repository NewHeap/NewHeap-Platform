using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Agent packages as a folder of files (AO-13): a deterministic, lossless conversion between the package's
/// JSON and a folder an application keeps in a repository, a hand-edited part reported with its fresh hash,
/// parts the layout does not know yet travelling as JSON files, and a ZIP that is read within bounds and
/// never outside the folder.
/// </summary>
public sealed class AssistantAgentPackageFilesTests
{
    private const string Intake = "project-intake-desk";
    private const string Kickoff = "project-kickoff-desk";
    private const string Planner = "project-planner";

    private const string MemorySchema = "{\n  \"type\": \"object\",\n  \"properties\": {\n    \"lastRoundAt\": { \"type\": \"string\", \"format\": \"date-time\" }\n  }\n}";
    private const string IntakeInstructions = "# Intake\n\nLook at every new project.\n\n- Check that the plan is complete.\n- Hand it to the kickoff desk.\n";
    private const string TriageInstructions = "Sort new projects by **urgency** (\"urgent\" first) & by date.";
    private const string IntakeRules = "const projects = await read('projects.search', { status: 'draft' });\nfor (const project of projects) {\n  await write('projects.complete-task', { projectId: project.id });\n}\nreturn { handled: projects.length };";
    private const string ResultSchema = "{\n  \"type\": \"object\",\n  \"required\": [\"urgency\"],\n  \"properties\": { \"urgency\": { \"type\": \"string\" } }\n}";
    private const string WindowsInstructions = "Start the project.\r\nExplain why.";
    private const string ActiveProjects = "operations.active-projects";

    [Fact]
    public void A_package_goes_to_files_and_back_byte_for_byte()
    {
        var json = NhAssistantAgentPackageFormat.Write(Package());
        var package = NhAssistantAgentPackageFormat.Read(json).Data!;

        var files = NhAssistantAgentPackageFiles.ToFiles(package);
        var read = NhAssistantAgentPackageFiles.FromFiles(files);

        Assert.True(read.Success, Message(read));
        Assert.Empty(read.Data!.EditedParts);
        Assert.Equal(json, NhAssistantAgentPackageFormat.Write(read.Data.Package));
        // And again from the ZIP an export downloads.
        var zipped = NhAssistantAgentPackageFiles.FromZip(NhAssistantAgentPackageFiles.ToZip(package));
        Assert.True(zipped.Success, Message(zipped));
        Assert.Equal(json, NhAssistantAgentPackageFormat.Write(zipped.Data!.Package));
    }

    [Fact]
    public void The_folder_holds_instructions_as_markdown_rule_scripts_as_javascript_and_parts_as_json()
    {
        var files = Folder(NhAssistantAgentPackageFiles.ToFiles(Package()));
        JsonNode intakeFiles() => Json(files["package.json"])["agents"]![0]!;

        Assert.Equal(
            [
                "agents/project-intake-desk/agent.json",
                "agents/project-intake-desk/consultations/project/consultation.json",
                "agents/project-intake-desk/consultations/project/instructions.md",
                "agents/project-intake-desk/instructions.md",
                "agents/project-intake-desk/memory-schema.json",
                "agents/project-intake-desk/metadata/cost-center.json",
                "agents/project-intake-desk/metadata/priority.json",
                "agents/project-intake-desk/rules.js",
                "agents/project-intake-desk/rules.json",
                "agents/project-intake-desk/run-settings.json",
                "agents/project-intake-desk/skills/triage/instructions.md",
                "agents/project-intake-desk/skills/triage/result-schema.json",
                "agents/project-intake-desk/skills/triage/rules.js",
                "agents/project-intake-desk/skills/triage/rules.json",
                "agents/project-intake-desk/skills/triage/skill.json",
                "agents/project-intake-desk/subject-sets/operations.active-projects.json",
                "agents/project-intake-desk/triggers/daily-round.json",
                "agents/project-intake-desk/triggers/intake-webhook.json",
                "agents/project-kickoff-desk/agent.json",
                "agents/project-kickoff-desk/hand-offs/project.json",
                "agents/project-kickoff-desk/instructions.md",
                "agents/project-kickoff-desk/run-settings.json",
                "agents/project-kickoff-desk/skills/kickoff/skill.json",
                "agents/project-planner/agent.json",
                "agents/project-planner/instructions.md",
                "agents/project-planner/skills/progress-note/instructions.md",
                "agents/project-planner/skills/progress-note/skill.json",
                "package.json"
            ],
            files.Keys.ToArray());

        // Texts as they are, with a final newline.
        Assert.Equal(IntakeInstructions + "\n", files["agents/project-intake-desk/instructions.md"]);
        Assert.Equal(TriageInstructions + "\n", files["agents/project-intake-desk/skills/triage/instructions.md"]);
        Assert.Equal(IntakeRules + "\n", files["agents/project-intake-desk/rules.js"]);
        Assert.Equal("return { handled: 0 };\n", files["agents/project-intake-desk/skills/triage/rules.js"]);
        Assert.Equal(MemorySchema + "\n", files["agents/project-intake-desk/memory-schema.json"]);
        // A skill's result schema (AO-11) is a file of its own next to the skill, as every text property
        // whose name ends with Schema.
        Assert.Equal(ResultSchema + "\n", files["agents/project-intake-desk/skills/triage/result-schema.json"]);
        Assert.Equal("result-schema.json", Json(files["agents/project-intake-desk/skills/triage/skill.json"])["resultSchema"]!["$file"]!.GetValue<string>());

        // A part names its texts; the rule script names the tools it writes.
        var agent = Json(files["agents/project-intake-desk/agent.json"]);
        Assert.Equal("instructions.md", agent["instructions"]!["$file"]!.GetValue<string>());
        Assert.Equal("Intake desk", agent["displayName"]!.GetValue<string>());
        var rules = Json(files["agents/project-intake-desk/rules.json"]);
        Assert.Equal("rules.js", rules["script"]!["$file"]!.GetValue<string>());
        Assert.Equal("projects.complete-task", rules["writes"]![0]!.GetValue<string>());
        Assert.Equal("memory-schema.json", Json(files["agents/project-intake-desk/run-settings.json"])["memorySchema"]!["$file"]!.GetValue<string>());

        // A subject set (AO-9) is a JSON file named after it, with its filters and order in it; a filter
        // without a value leaves the value out and reads back the same.
        var subjectSet = Json(files["agents/project-intake-desk/subject-sets/operations.active-projects.json"]);
        Assert.Equal(("project", 10), (subjectSet["source"]!.GetValue<string>(), subjectSet["maxSubjectsPerTick"]!.GetValue<int>()));
        Assert.Equal(["status", "deadline"], subjectSet["filters"]!.AsArray().Select(filter => filter!["key"]!.GetValue<string>()).ToArray());
        Assert.Null(subjectSet["filters"]![1]!["value"]);
        Assert.Equal("agents/project-intake-desk/subject-sets/operations.active-projects.json", intakeFiles()["subjectSets"]![0]!["$file"]!.GetValue<string>());

        // A webhook trigger carries its subject mapping, never a secret.
        var webhook = Json(files["agents/project-intake-desk/triggers/intake-webhook.json"]);
        Assert.Equal(("webhook", "project", "data.projectId"), (webhook["source"]!.GetValue<string>(), webhook["subjectType"]!.GetValue<string>(), webhook["subjectField"]!.GetValue<string>()));
        Assert.DoesNotContain("secret", files["agents/project-intake-desk/triggers/intake-webhook.json"], StringComparison.OrdinalIgnoreCase);

        // A text with a carriage return stays in the part's JSON, so no checkout changes it.
        var kickoffSkill = Json(files["agents/project-kickoff-desk/skills/kickoff/skill.json"]);
        Assert.Equal(WindowsInstructions, kickoffSkill["instructions"]!.GetValue<string>());

        // package.json: the layout, the format, the package, the agents with their groups, locks, every
        // part's hash and a reference to each part's file; metadata values by name.
        var manifest = Json(files["package.json"]);
        Assert.Equal(
            ["layout", "layoutVersion", "format", "formatVersion", "package", "agents"],
            manifest.AsObject().Select(property => property.Key).ToArray());
        Assert.Equal(NhAssistantAgentPackageFiles.Layout, manifest["layout"]!.GetValue<string>());
        var intake = manifest["agents"]![0]!;
        Assert.Equal("agents/project-intake-desk/agent.json", intake["definition"]!["$file"]!.GetValue<string>());
        Assert.Equal("agents/project-intake-desk/skills/triage/skill.json", intake["skills"]![0]!["$file"]!.GetValue<string>());
        Assert.Equal("agents/project-intake-desk/metadata/cost-center.json", intake["metadata"]!["cost-center"]!["$file"]!.GetValue<string>());
        Assert.Equal("project-desks", intake["groups"]![0]!.GetValue<string>());
        Assert.Equal("instructions", intake["locks"]!["agent"]![0]!.GetValue<string>());
        Assert.Equal(
            ["agent", "consultation:project", "metadata:cost-center", "metadata:priority", "ruleScript", "ruleScript:triage", "runSettings", "skill:triage", "subjectSet:operations.active-projects", "trigger:daily-round", "trigger:intake-webhook"],
            intake["hashes"]!.AsObject().Select(property => property.Key).ToArray());
        Assert.Equal("{\n  \"code\": \"CC-100\"\n}\n", files["agents/project-intake-desk/metadata/cost-center.json"]);
        Assert.Equal("3\n", files["agents/project-intake-desk/metadata/priority.json"]);
    }

    [Fact]
    public void The_same_package_always_gives_the_same_files()
    {
        var package = Package();
        var first = NhAssistantAgentPackageFiles.ToFiles(package);
        var again = NhAssistantAgentPackageFiles.ToFiles(NhAssistantAgentPackageFormat.Read(NhAssistantAgentPackageFormat.Write(package)).Data!);

        Assert.Equal(first, again);
        Assert.All(first, file =>
        {
            Assert.EndsWith("\n", file.Content, StringComparison.Ordinal);
            Assert.DoesNotContain('\r', file.Content);
            Assert.False(file.Content.StartsWith('\uFEFF'));
        });
        Assert.Equal(first.Select(file => file.Path).Order(StringComparer.Ordinal), first.Select(file => file.Path));
        // Non-ASCII stays readable.
        Assert.Contains("Pr\u00fcft", Folder(first)["agents/project-kickoff-desk/agent.json"], StringComparison.Ordinal);
        Assert.Equal(NhAssistantAgentPackageFiles.ToZip(package), NhAssistantAgentPackageFiles.ToZip(package));
    }

    [Fact]
    public void A_package_without_hashes_gets_them_in_package_json_and_back()
    {
        var package = Package();
        var withoutHashes = package with { Agents = package.Agents.Select(agent => agent with { Hashes = null }).ToArray() };

        var read = NhAssistantAgentPackageFiles.FromFiles(NhAssistantAgentPackageFiles.ToFiles(withoutHashes));

        Assert.True(read.Success, Message(read));
        Assert.Empty(read.Data!.EditedParts);
        Assert.Equal(NhAssistantAgentPackageFormat.Write(package), NhAssistantAgentPackageFormat.Write(read.Data.Package));
    }

    [Fact]
    public void A_hand_edited_instruction_file_is_reported_and_taken_with_its_fresh_hash()
    {
        var files = Folder(NhAssistantAgentPackageFiles.ToFiles(Package()));
        const string edited = "Sort new projects by urgency, then by their budget.";
        files["agents/project-intake-desk/skills/triage/instructions.md"] = edited + "\n";

        var read = NhAssistantAgentPackageFiles.FromFiles(Files(files));

        Assert.True(read.Success, Message(read));
        var change = Assert.Single(read.Data!.EditedParts);
        Assert.Equal(new NhAssistantPackageEditedPart(Intake, "skill:triage", NhAssistantPackageEditedPartChanges.Changed), change);
        var intake = read.Data.Package.Agents.Single(agent => agent.Id == Intake);
        var skill = Assert.Single(intake.Skills!);
        Assert.Equal(edited, skill.Instructions);
        // The package carries the hash of what the files hold now, so the import checks no stale hash.
        Assert.Equal(NhAssistantAgentPackageFormat.HashOf(skill), intake.Hashes!["skill:triage"]);
    }

    [Fact]
    public void A_checkout_with_windows_line_endings_and_byte_order_marks_reads_as_the_same_package()
    {
        var package = Package();
        var files = NhAssistantAgentPackageFiles.ToFiles(package)
            .Select(file => file with { Content = "\uFEFF" + file.Content.Replace("\n", "\r\n", StringComparison.Ordinal) })
            .ToArray();

        var read = NhAssistantAgentPackageFiles.FromFiles(files);

        Assert.True(read.Success, Message(read));
        Assert.Empty(read.Data!.EditedParts);
        Assert.Equal(NhAssistantAgentPackageFormat.Write(package), NhAssistantAgentPackageFormat.Write(read.Data.Package));
    }

    [Fact]
    public void A_part_added_or_removed_by_hand_is_reported()
    {
        var files = Folder(NhAssistantAgentPackageFiles.ToFiles(Package()));
        var manifest = Json(files["package.json"]);
        var kickoff = manifest["agents"]![1]!.AsObject();
        // A new trigger, written by hand without a hash; the hand-off taken out.
        files["agents/project-kickoff-desk/triggers/weekly.json"] = """{ "id": "weekly", "source": "schedule", "skill": "kickoff", "cron": "0 8 * * 1", "message": "The weekly round." }""";
        kickoff["triggers"] = new JsonArray(new JsonObject { ["$file"] = "agents/project-kickoff-desk/triggers/weekly.json" });
        kickoff.Remove("handOffs");
        files.Remove("agents/project-kickoff-desk/hand-offs/project.json");
        files["package.json"] = manifest.ToJsonString();

        var read = NhAssistantAgentPackageFiles.FromFiles(Files(files));

        Assert.True(read.Success, Message(read));
        Assert.Equal(
            [
                new NhAssistantPackageEditedPart(Kickoff, "handOff:project", NhAssistantPackageEditedPartChanges.Removed),
                new NhAssistantPackageEditedPart(Kickoff, "trigger:weekly", NhAssistantPackageEditedPartChanges.Added)
            ],
            read.Data!.EditedParts);
        Assert.Equal("The weekly round.", read.Data.Package.Agents[1].Triggers!.Single().Message);
    }

    [Fact]
    public void A_part_the_layout_does_not_know_yet_travels_as_a_json_file_named_after_it()
    {
        // Records with a list of parts the format does not have yet and a skill with a result schema, as
        // lanes add them: the folder follows the records, not a fixed list.
        var future = new FuturePackage(
            NhAssistantAgentPackageFormat.Name,
            NhAssistantAgentPackageFormat.Version,
            new NhAssistantAgentPackageInfo("project-desks", 3),
            [
                new FutureAgent(
                    Intake,
                    NhAssistantAgentSources.Admin,
                    [new FutureSkill("triage", "Sorts new projects.", "Sort them.") { ResultSchema = "{ \"type\": \"object\" }" }],
                    [new FutureSubjectSet("late-projects", "projects", ["late"]), new FutureSubjectSet("draft-projects", "projects")],
                    new Dictionary<string, string>())
            ]);
        var json = JsonSerializer.SerializeToNode(future, FuturePackageJsonContext.Default.FuturePackage)!.AsObject();
        var types = new NhAssistantAgentPackageFiles.PartTypes(FuturePackageJsonContext.Default, typeof(FutureAgent));

        var files = Folder(NhAssistantAgentPackageFiles.WriteFolder(json, types, _ => new JsonObject()));
        var read = NhAssistantAgentPackageFiles.ReadFolder(Files(files), types);

        Assert.Contains("agents/project-intake-desk/subject-sets/late-projects.json", files.Keys);
        Assert.Contains("agents/project-intake-desk/subject-sets/draft-projects.json", files.Keys);
        Assert.Equal("{ \"type\": \"object\" }\n", files["agents/project-intake-desk/skills/triage/result-schema.json"]);
        Assert.True(read.Success, Message(read));
        Assert.True(JsonNode.DeepEquals(json, read.Data), read.Data!.ToJsonString());
    }

    [Theory]
    [InlineData("../package.json")]
    [InlineData("/etc/package.json")]
    [InlineData("C:/package.json")]
    [InlineData("agents/../../evil.json")]
    [InlineData("agents\\..\\..\\evil.json")]
    [InlineData("agents/./agent.json")]
    public void A_zip_with_a_path_outside_the_folder_is_refused(string path)
    {
        var zip = Zip([.. NhAssistantAgentPackageFiles.ToFiles(Package()).Select(file => (file.Path, file.Content)), (path, "{}")]);

        var read = NhAssistantAgentPackageFiles.FromZip(zip);

        Assert.False(read.Success);
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(read));
    }

    [Fact]
    public void A_zip_or_folder_above_its_bounds_is_refused()
    {
        var bomb = Zip([("package.json", new string(' ', NhAssistantAgentPackageFiles.MaxTotalBytes + 1))]);
        var crowded = Zip(Enumerable.Range(0, NhAssistantAgentPackageFiles.MaxFiles + 1).Select(index => ($"agents/a/{index}.json", "{}")).ToArray());
        var many = Enumerable.Range(0, NhAssistantAgentPackageFiles.MaxFiles + 1).Select(index => new NhAssistantAgentPackageFile($"agents/a/{index}.json", "{}"));

        Assert.Equal(NhAssistantErrorCodes.PackageTooLarge, Code(NhAssistantAgentPackageFiles.ReadZip(new byte[NhAssistantAgentPackageFiles.MaxZipBytes + 1])));
        Assert.Equal(NhAssistantErrorCodes.PackageTooLarge, Code(NhAssistantAgentPackageFiles.ReadZip(bomb)));
        Assert.Equal(NhAssistantErrorCodes.PackageTooLarge, Code(NhAssistantAgentPackageFiles.ReadZip(crowded)));
        Assert.Equal(NhAssistantErrorCodes.PackageTooLarge, Code(NhAssistantAgentPackageFiles.FromFiles(many)));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(NhAssistantAgentPackageFiles.ReadZip(Encoding.UTF8.GetBytes("no zip"))));
    }

    [Fact]
    public void A_folder_is_read_strictly()
    {
        var files = Folder(NhAssistantAgentPackageFiles.ToFiles(Package()));

        // A file no part names, a file a part names that is missing, a file twice, no package.json and a
        // file that is no JSON are refused; a newer layout version is a format this host does not read.
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(Read(files, folder => folder["agents/project-intake-desk/notes.md"] = "Notes")));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(Read(files, folder => folder.Remove("agents/project-intake-desk/rules.js"))));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(Read(files, folder => folder.Remove("package.json"))));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(Read(files, folder => folder["agents/project-intake-desk/agent.json"] = "{ not json")));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(NhAssistantAgentPackageFiles.FromFiles([.. Files(files), new NhAssistantAgentPackageFile("Package.json", "{}")])));
        Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, Code(Read(files, folder => folder["package.json"] = NhAssistantAgentPackageFormat.Write(Package()))));
        Assert.Equal(NhAssistantErrorCodes.PackageFormatUnsupported, Code(Read(files, folder => folder["package.json"] = folder["package.json"].Replace("\"layoutVersion\": 1", "\"layoutVersion\": 2", StringComparison.Ordinal))));
        // What the format does not define is refused as for a JSON package.
        Assert.Equal(NhAssistantErrorCodes.PackageFormatUnsupported, Code(Read(files, folder => folder["agents/project-intake-desk/agent.json"] = folder["agents/project-intake-desk/agent.json"].Replace("\"displayName\"", "\"history\": [],\n  \"displayName\"", StringComparison.Ordinal))));

        // Hidden files and a ZIP of the folder itself are fine.
        Assert.True(Read(files, folder => folder[".gitkeep"] = string.Empty).Success);
        var zipped = NhAssistantAgentPackageFiles.FromZip(Zip(files.Select(file => ("project-desks/" + file.Key, file.Value)).Append(("__MACOSX/project-desks/._package.json", "x")).ToArray()));
        Assert.True(zipped.Success, Message(zipped));
    }

    /// <summary>
    /// Three agents as an export writes them: the intake desk with a definition, run settings with alert
    /// kinds and a memory schema, a skill with a result schema, a schedule and a webhook trigger, a consultation, metadata, a
    /// group, locks and rule scripts of its own and of its skill; the kickoff desk with a skill whose
    /// instructions have Windows line endings and the hand-off it accepts; and an overlay of an agent in
    /// code with a skill.
    /// </summary>
    private static NhAssistantAgentPackage Package()
    {
        var intake = new NhAssistantPackageAgent(
            Intake,
            NhAssistantAgentSources.Admin,
            new NhAssistantPackageAgentDefinition("Intake desk", "Takes in new projects.", IntakeInstructions, ToolSelectors: ["projects.*", "assistant.handoff.*"], Autonomy: "execute"),
            new NhAssistantPackageRunSettings(NhAssistantAccountabilities.Agent, DailyToolCalls: 40)
            {
                AlertKinds = ["deadline-missed", "project-stalled"],
                KeepsPlan = true,
                MemorySchema = MemorySchema,
                MemorySchemaVersion = 2
            },
            Skills: [new NhAssistantPackageSkill("triage", "Sorts new projects.", TriageInstructions, Tools: ["projects.search"]) { ResultSchema = ResultSchema }],
            Triggers:
            [
                new NhAssistantPackageTrigger("daily-round", NhAssistantDataTriggerSources.Schedule, Skill: "triage", Cron: "0 7 * * 1-5", TimeZone: "Europe/Amsterdam", SubjectSet: ActiveProjects, Message: "Do the daily round."),
                new NhAssistantPackageTrigger("intake-webhook", NhAssistantDataTriggerSources.Webhook, Message: "A project arrived from the portal.")
                {
                    SubjectType = "project",
                    SubjectField = "data.projectId"
                }
            ],
            Consultations: [new NhAssistantPackageConsultation("project", "Knows the intake of projects.", "Answer from the intake notes only.")],
            Metadata: new Dictionary<string, JsonElement>
            {
                ["cost-center"] = JsonSerializer.SerializeToElement(new { code = "CC-100" }),
                ["priority"] = JsonSerializer.SerializeToElement(3)
            },
            Groups: ["project-desks"],
            Locks: new Dictionary<string, IReadOnlyList<string>> { ["agent"] = ["instructions"], ["skill:triage"] = ["*"] })
        {
            RuleScripts =
            [
                new NhAssistantPackageRuleScript(IntakeRules, Writes: ["projects.complete-task"]),
                new NhAssistantPackageRuleScript("return { handled: 0 };", "triage")
            ],
            // The subject set as data its daily round names (AO-9): a part of its own, never the objects it lists.
            SubjectSets =
            [
                new NhAssistantPackageSubjectSet(
                    ActiveProjects,
                    "Active projects, the earliest deadline first.",
                    "project",
                    10,
                    [new NhAssistantPackageSubjectSetFilter("status", "==", "Active"), new NhAssistantPackageSubjectSetFilter("deadline", "IS NOT")],
                    [new NhAssistantPackageSubjectSetOrder("deadline", "asc")])
            ]
        };
        var kickoff = new NhAssistantPackageAgent(
            Kickoff,
            NhAssistantAgentSources.Admin,
            new NhAssistantPackageAgentDefinition("Kickoff desk", "Pr\u00fcft and starts projects \u2013 \u00e9tape 1.", "Explain why you start the project.", ToolSelectors: ["projects.*"], Autonomy: "execute"),
            new NhAssistantPackageRunSettings(NhAssistantAccountabilities.ServiceAccount),
            Skills: [new NhAssistantPackageSkill("kickoff", "Starts a project that is ready.", WindowsInstructions, Tools: ["projects.*"])],
            HandOffs: [new NhAssistantPackageHandOff("project", [Intake], "Starts projects that are ready.")]);
        var planner = new NhAssistantPackageAgent(
            Planner,
            NhAssistantAgentSources.Code,
            new NhAssistantPackageAgentDefinition(Instructions: "Plan the project's next steps."),
            Skills: [new NhAssistantPackageSkill("progress-note", "Writes a progress note.", "Write a short note.")]);
        IReadOnlyList<NhAssistantPackageAgent> agents = [intake, kickoff, planner];
        return new NhAssistantAgentPackage(
            NhAssistantAgentPackageFormat.Name,
            NhAssistantAgentPackageFormat.Version,
            new NhAssistantAgentPackageInfo("project-desks", 2, "The intake and kickoff desks."),
            agents.Select(agent => agent with { Hashes = NhAssistantAgentPackageService.HashesOf(agent) }).ToArray());
    }

    private static TaskResult<NhAssistantAgentPackageFromFiles> Read(IReadOnlyDictionary<string, string> files, Action<Dictionary<string, string>> change)
    {
        var copy = new Dictionary<string, string>(files, StringComparer.Ordinal);
        change(copy);
        return NhAssistantAgentPackageFiles.FromFiles(Files(copy));
    }

    private static SortedDictionary<string, string> Folder(IEnumerable<NhAssistantAgentPackageFile> files)
    {
        return new SortedDictionary<string, string>(files.ToDictionary(file => file.Path, file => file.Content), StringComparer.Ordinal);
    }

    private static NhAssistantAgentPackageFile[] Files(IReadOnlyDictionary<string, string> folder)
    {
        return folder.Select(file => new NhAssistantAgentPackageFile(file.Key, file.Value)).ToArray();
    }

    private static JsonNode Json(string text)
    {
        return JsonNode.Parse(text)!;
    }

    private static byte[] Zip(IReadOnlyList<(string Path, string Content)> entries)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                using var stream = archive.CreateEntry(path, CompressionLevel.Fastest).Open();
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        return buffer.ToArray();
    }

    private static string? Code(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    private static string Message(TaskResult result)
    {
        return string.Join("; ", result.GetResultItems().Select(item => item.Name + ": " + string.Join(" ", item.ErrorMessages.Select(message => message.ToString()))));
    }
}

/// <summary>A package of records with parts the format does not have yet, as a later lane adds them.</summary>
public sealed record FuturePackage(string Format, int FormatVersion, NhAssistantAgentPackageInfo Package, IReadOnlyList<FutureAgent> Agents);

/// <summary>An agent with a list of subject sets, a part the folder layout does not name.</summary>
public sealed record FutureAgent(
    string Id,
    string Source,
    IReadOnlyList<FutureSkill>? Skills = null,
    IReadOnlyList<FutureSubjectSet>? SubjectSets = null,
    IReadOnlyDictionary<string, string>? Hashes = null);

/// <summary>A skill with a result schema, a text property the folder layout does not name.</summary>
public sealed record FutureSkill(string Id, string Description, string? Instructions = null)
{
    public string? ResultSchema { get; init; }
}

/// <summary>A subject set as data.</summary>
public sealed record FutureSubjectSet(string Id, string Resource, IReadOnlyList<string>? Filters = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FuturePackage))]
internal sealed partial class FuturePackageJsonContext : JsonSerializerContext;
