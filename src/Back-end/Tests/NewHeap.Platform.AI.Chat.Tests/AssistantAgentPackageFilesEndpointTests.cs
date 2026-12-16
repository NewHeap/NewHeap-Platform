using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// The endpoints of agent packages as a folder of files (AO-13): behind the administration policy, the
/// export as the ZIP of the folder and the read of such a ZIP into the package that the existing preview
/// and import take, with the parts edited by hand, the bounds and the refusals of paths outside the folder.
/// </summary>
public sealed class AssistantAgentPackageFilesEndpointTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string Base = "/api/assistant/";

    [Fact]
    public async Task The_folder_endpoints_require_the_administration_policy_and_lead_into_the_import()
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, PackagePrincipalFactory>());
                // The endpoints store definitions only; this host runs no background operations.
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: AssistantAgentPackageTests.Configure);
        using var admin = app.CreateClient(admin: true);
        using var user = app.CreateClient();
        var package = JsonDocument.Parse(NhAssistantAgentPackageFormat.Write(AssistantAgentPackageTests.Desks(locked: true))).RootElement;
        var options = new { serviceAccounts = new Dictionary<string, string> { [AssistantAgentPackageTests.Kickoff] = PackagePrincipalFactory.Account } };
        using (var imported = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.Import, Json(new { package, options })))
        {
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
        }

        // Without the administration policy both endpoints answer 403 with the contract body.
        var agentIds = new[] { AssistantAgentPackageTests.Intake, AssistantAgentPackageTests.Kickoff };
        using (var forbidden = await user.PostAsync(Base + NhAssistantAgentPackageRoutes.ExportFiles, Json(new { agentIds })))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal("assistant-forbidden", (await ReadJsonAsync(forbidden)).GetProperty("code").GetString());
        }
        using (var forbidden = await user.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, Zip(NhAssistantAgentPackageFiles.ToZip(AssistantAgentPackageTests.Desks()))))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal("assistant-forbidden", (await ReadJsonAsync(forbidden)).GetProperty("code").GetString());
        }

        // The export downloads the folder as a ZIP, with the references outside the selection in the header.
        using var export = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ExportFiles, Json(new { agentIds }));
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("application/zip", export.Content.Headers.ContentType!.MediaType);
        Assert.Equal("agent-package-" + AssistantAgentPackageTests.PackageId + ".zip", export.Content.Headers.ContentDisposition!.FileNameStar ?? export.Content.Headers.ContentDisposition.FileName);
        Assert.Equal("[]", Assert.Single(export.Headers.GetValues(NhAssistantAgentPackageRoutes.WarningsHeader)));
        var zip = await export.Content.ReadAsByteArrayAsync();
        using (var archive = new ZipArchive(new MemoryStream(zip)))
        {
            Assert.Contains(archive.Entries, entry => entry.FullName == "package.json");
            Assert.Contains(archive.Entries, entry => entry.FullName == "agents/project-kickoff-desk/skills/kickoff/instructions.md");
        }

        // Read back, it is the package the JSON export gives, ready for the preview, which changes nothing.
        using var json = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.Export, Json(new { agentIds }));
        var exported = await json.Content.ReadAsStringAsync();
        using var read = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, Zip(zip));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var body = await ReadJsonAsync(read);
        Assert.Equal(["package", "editedParts"], body.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(0, body.GetProperty("editedParts").GetArrayLength());
        Assert.Equal(exported, NhAssistantAgentPackageFormat.Write(NhAssistantAgentPackageFormat.Read(body.GetProperty("package")).Data!));
        using (var preview = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.Preview, Json(new { package = body.GetProperty("package"), options })))
        {
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            var parts = (await ReadJsonAsync(preview)).GetProperty("parts").EnumerateArray().ToArray();
            Assert.All(parts, part => Assert.Equal("unchanged", part.GetProperty("outcome").GetString()));
        }

        // A hand-edited instruction file is named with its change, and the preview shows the skill as changed.
        var files = NhAssistantAgentPackageFiles.ReadZip(zip).Data!
            .Select(file => file.Path == "agents/project-kickoff-desk/skills/kickoff/instructions.md"
                ? file with { Content = "Start the project when the plan and the budget are approved.\n" }
                : file)
            .ToArray();
        using var edited = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, Zip(NhAssistantAgentPackageFiles.ToZip(files)));
        var editedBody = await ReadJsonAsync(edited);
        var change = Assert.Single(editedBody.GetProperty("editedParts").EnumerateArray());
        Assert.Equal(
            (AssistantAgentPackageTests.Kickoff, "skill:kickoff", "changed"),
            (change.GetProperty("agentId").GetString(), change.GetProperty("part").GetString(), change.GetProperty("change").GetString()));
        using (var preview = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.Preview, Json(new { package = editedBody.GetProperty("package"), options })))
        {
            var skill = (await ReadJsonAsync(preview)).GetProperty("parts").EnumerateArray()
                .Single(part => part.GetProperty("agentId").GetString() == AssistantAgentPackageTests.Kickoff && part.GetProperty("part").GetString() == "skill:kickoff");
            Assert.Equal("changed", skill.GetProperty("outcome").GetString());
        }

        // Another content type, a path outside the folder and a ZIP above its bounds are refused.
        using (var wrongType = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, new ByteArrayContent(zip) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") } }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrongType.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, (await ReadJsonAsync(wrongType)).GetProperty("code").GetString());
        }
        var outside = NhAssistantAgentPackageFiles.ReadZip(zip).Data!.Append(new NhAssistantAgentPackageFile("x", "{}")).ToArray();
        using (var slip = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, Zip(Rename(NhAssistantAgentPackageFiles.ToZip(outside), "x", "../../outside.json"))))
        {
            Assert.Equal(HttpStatusCode.BadRequest, slip.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, (await ReadJsonAsync(slip)).GetProperty("code").GetString());
        }
        using (var large = await admin.PostAsync(Base + NhAssistantAgentPackageRoutes.ReadFiles, Zip(new byte[NhAssistantAgentPackageFiles.MaxZipBytes + 1])))
        {
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.PackageTooLarge, (await ReadJsonAsync(large)).GetProperty("code").GetString());
        }
    }

    /// <summary>
    /// The ZIP with one entry renamed, as a hostile tool could write it; <see cref="ZipArchive"/> writes any
    /// name it is given.
    /// </summary>
    private static byte[] Rename(byte[] zip, string from, string to)
    {
        using var source = new ZipArchive(new MemoryStream(zip));
        using var buffer = new MemoryStream();
        using (var target = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var input = entry.Open();
                using var output = target.CreateEntry(entry.FullName == from ? to : entry.FullName).Open();
                input.CopyTo(output);
            }
        }

        return buffer.ToArray();
    }

    private static ByteArrayContent Zip(byte[] zip)
    {
        var content = new ByteArrayContent(zip);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        return content;
    }

    private static StringContent Json(object value)
    {
        return new StringContent(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json");
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
