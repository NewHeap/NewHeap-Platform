using System.Text;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-420: the command line of an application that keeps its agent packages in a repository as a folder
/// of files (<see cref="NhAssistantAgentPackageFiles"/>), next to the host that imports them. The sample's
/// API answers it before it builds the host, so it needs no database:
/// <code>
/// dotnet run --project src/Back-end/Applications/SampleProjectManagement.Api -- agent-package to-files agent-package-sample-project-desks.json packages/sample-project-desks
/// dotnet run --project src/Back-end/Applications/SampleProjectManagement.Api -- agent-package to-json packages/sample-project-desks agent-package-sample-project-desks.json
/// </code>
/// <c>to-files</c> writes the folder of a package's JSON as an export downloads it, and removes the files of
/// parts the package no longer has; <c>to-json</c> reads the folder back into the package's JSON, byte for
/// byte as the export writes it, and names the parts a person edited by hand. The platform does nothing
/// with version control: the repository, its reviews and its history are the application's.
/// </summary>
public static class SampleAgentPackageCommand
{
    /// <summary>The first argument of the command.</summary>
    public const string Name = "agent-package";

    private const string Usage = "Usage: agent-package to-files <package.json> <folder> | agent-package to-json <folder> <package.json>";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Whether the arguments ask for this command instead of the host.</summary>
    public static bool Matches(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Count > 0 && string.Equals(args[0], Name, StringComparison.Ordinal);
    }

    /// <summary>
    /// Runs the command and answers its exit code: 0 when it converted the package, 1 when the package or
    /// the folder was refused (with the code and why), 2 for other arguments.
    /// </summary>
    public static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        switch (args)
        {
            case [Name, "to-files", var json, var folder]:
                return await ToFilesAsync(json, folder, output, cancellationToken);
            case [Name, "to-json", var folder, var json]:
                return await ToJsonAsync(folder, json, output, cancellationToken);
            default:
                await output.WriteLineAsync(Usage);
                return 2;
        }
    }

    /// <summary>
    /// Writes the folder of <paramref name="package"/>: its files, and no file of a part it no longer has. A
    /// folder that holds files but no <c>package.json</c> is no package folder and stays as it is; hidden
    /// files and folders, such as <c>.gitkeep</c>, stay too.
    /// </summary>
    /// <exception cref="InvalidOperationException">The folder holds files but is no package folder.</exception>
    public static async Task WriteFolderAsync(NhAssistantAgentPackage package, string folder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var root = Path.GetFullPath(folder);
        var files = NhAssistantAgentPackageFiles.ToFiles(package);
        var existing = Directory.Exists(root) ? OwnFiles(root).ToArray() : [];
        if (existing.Length > 0 && !File.Exists(Path.Combine(root, NhAssistantAgentPackageFiles.ManifestPath)))
        {
            throw new InvalidOperationException("The folder holds files but no package.json; choose an empty folder or a package folder.");
        }

        var written = files.Select(file => Path.GetFullPath(Path.Combine(root, file.Path))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var stale in existing.Where(path => !written.Contains(path)))
        {
            File.Delete(stale);
        }
        foreach (var file in files)
        {
            var path = Path.Combine(root, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, file.Content, Utf8, cancellationToken);
        }
        foreach (var empty in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                     .OrderByDescending(path => path.Length)
                     .Where(path => !IsHidden(root, path) && !Directory.EnumerateFileSystemEntries(path).Any()))
        {
            Directory.Delete(empty);
        }
    }

    /// <summary>
    /// The files of a package folder with their paths relative to it, for
    /// <see cref="NhAssistantAgentPackageFiles.FromFiles"/> or <see cref="NhAssistantAgentPackageFiles.ToZip(IEnumerable{NhAssistantAgentPackageFile})"/>;
    /// hidden files and folders, such as <c>.git</c>, are left out.
    /// </summary>
    public static async Task<IReadOnlyList<NhAssistantAgentPackageFile>> ReadFolderAsync(string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var root = Path.GetFullPath(folder);
        var files = new List<NhAssistantAgentPackageFile>();
        foreach (var path in OwnFiles(root))
        {
            files.Add(new NhAssistantAgentPackageFile(
                Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'),
                await File.ReadAllTextAsync(path, Utf8, cancellationToken)));
        }

        return files.OrderBy(file => file.Path, StringComparer.Ordinal).ToArray();
    }

    private static async Task<int> ToFilesAsync(string json, string folder, TextWriter output, CancellationToken cancellationToken)
    {
        var read = NhAssistantAgentPackageFormat.Read(await File.ReadAllBytesAsync(json, cancellationToken));
        if (!read.Success)
        {
            await output.WriteLineAsync(Describe(read));
            return 1;
        }

        await WriteFolderAsync(read.Data!, folder, cancellationToken);
        await output.WriteLineAsync($"Wrote {read.Data!.Package.Id} {read.Data.Package.Version} to {folder}.");
        return 0;
    }

    private static async Task<int> ToJsonAsync(string folder, string json, TextWriter output, CancellationToken cancellationToken)
    {
        var read = NhAssistantAgentPackageFiles.FromFiles(await ReadFolderAsync(folder, cancellationToken));
        if (!read.Success)
        {
            await output.WriteLineAsync(Describe(read));
            return 1;
        }

        // A part edited by hand gets its fresh hash; say which, so the review sees what changed.
        foreach (var edited in read.Data!.EditedParts)
        {
            await output.WriteLineAsync($"Edited by hand: {edited.Part} of {edited.AgentId} ({edited.Change}).");
        }

        await File.WriteAllTextAsync(json, NhAssistantAgentPackageFormat.Write(read.Data.Package), Utf8, cancellationToken);
        await output.WriteLineAsync($"Wrote {read.Data.Package.Package.Id} {read.Data.Package.Package.Version} to {json}.");
        return 0;
    }

    /// <summary>The files of a folder that are not hidden, with full paths.</summary>
    private static IEnumerable<string> OwnFiles(string root)
    {
        return Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Where(path => !IsHidden(root, path))
            : [];
    }

    private static bool IsHidden(string root, string path)
    {
        return Path.GetRelativePath(root, path)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => segment.StartsWith('.'));
    }

    private static string Describe(NewHeap.Platform.Common.Models.TaskResult result)
    {
        return string.Join(
            "; ",
            result.GetResultItems().Select(item => item.Name + ": " + string.Join(" ", item.ErrorMessages.Select(message => message.ToString()))));
    }
}
