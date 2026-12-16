using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// An agent package as a folder of files (AO-13), next to its JSON document
/// (<see cref="NhAssistantAgentPackageFormat"/>), so an application can keep its packages in a repository
/// and review them: instructions as Markdown and rule scripts as JavaScript instead of escaped strings.
/// <para>
/// <c>package.json</c> is the package itself with every part replaced by a reference to its file,
/// <c>{ "$file": "agents/{agentId}/agent.json" }</c>: the layout and its version, the format and its
/// version, the package's id, version and description, and per agent its id, source, groups, locks and the
/// SHA-256 of every part. Per agent under <c>agents/{agentId}/</c>: the definition <c>agent.json</c> with
/// its instructions in <c>instructions.md</c>; the run settings <c>run-settings.json</c> with a memory
/// schema in <c>memory-schema.json</c>; the rule script of the agent's own rules <c>rules.js</c> with the
/// tools it writes in <c>rules.json</c>; a skill <c>skills/{skillId}/skill.json</c> with
/// <c>instructions.md</c>, and its rule script <c>skills/{skillId}/rules.js</c> with <c>rules.json</c>; a
/// trigger <c>triggers/{triggerId}.json</c>; a consultation <c>consultations/{subjectType}/consultation.json</c>
/// with <c>instructions.md</c>; a hand-off <c>hand-offs/{subjectType}.json</c>; a metadata value
/// <c>metadata/{name}.json</c>. A text a part names lives next to its file (<c>{ "$file": "instructions.md" }</c>).
/// </para>
/// <para>
/// The conversion follows the format's records: a value of an object type is a part with a file of its
/// own, a list or map of them a file per item, and everything else stays in <c>package.json</c>; so a
/// part this layout does not name yet travels as a JSON file named after its property and key, such as
/// <c>agents/{agentId}/subject-sets/{id}.json</c>. A part's <c>instructions</c> and <c>script</c> and every
/// text property whose name ends with <c>Schema</c> become files of their own, unless the text holds a
/// carriage return or a byte order mark, which a text file does not keep; then it stays in the part's
/// JSON. Files are UTF-8 without a byte order mark, with <c>\n</c> line endings, two spaces of indentation
/// and a final newline; the same package always gives the same files, and the folder reads back to the
/// same package (<see cref="FromFiles"/>), byte for byte as <see cref="NhAssistantAgentPackageFormat.Write"/>
/// writes it for a package with the hashes an export gives it.
/// </para>
/// <para>
/// Reading checks the folder strictly: every path relative and inside the folder, each file once, every
/// file a part names present and every file named by <c>package.json</c> or a part (a hidden file such as
/// <c>.gitkeep</c> and <c>__MACOSX/</c> excepted), and then the package as
/// <see cref="NhAssistantAgentPackageFormat.Read(ReadOnlySpan{byte})"/> reads it. A part whose files a person
/// changed no longer has the hash <c>package.json</c> records: reading accepts it with its fresh hash and
/// reports it in <see cref="NhAssistantAgentPackageFromFiles.EditedParts"/>, so an import shows it and
/// never takes a stale hash on trust. The platform itself does nothing with version control.
/// </para>
/// </summary>
public static class NhAssistantAgentPackageFiles
{
    /// <summary>The value of <c>layout</c> in <c>package.json</c>.</summary>
    public const string Layout = "newheap.assistant.agent-package-files";

    /// <summary>The layout version this host reads and writes; a newer one is refused with
    /// <c>assistant-package-format-unsupported</c>.</summary>
    public const int LayoutVersion = 1;

    /// <summary>The path of the folder's manifest.</summary>
    public const string ManifestPath = "package.json";

    /// <summary>The property of a reference to a file: <c>{ "$file": "path" }</c>, relative to the folder of the
    /// file that names it.</summary>
    public const string FileReference = "$file";

    /// <summary>The largest ZIP of a folder in bytes: 4 MiB.</summary>
    public const int MaxZipBytes = 4_194_304;

    /// <summary>The most files of a folder, or entries of its ZIP.</summary>
    public const int MaxFiles = 5_000;

    /// <summary>The largest content of all files of a folder together, in UTF-8 bytes: 2 MiB.</summary>
    public const int MaxTotalBytes = 2_097_152;

    /// <summary>The longest path of a file in the folder.</summary>
    public const int MaxPathLength = 260;

    private const string LayoutProperty = "layout";
    private const string LayoutVersionProperty = "layoutVersion";
    private const string AgentsProperty = "agents";
    private const string HashesProperty = "hashes";
    private const int MaxNameLength = 64;
    private const char ByteOrderMark = (char)0xFEFF;

    /// <summary>The time of every entry of a ZIP the layout writes, so its entries do not depend on the clock.</summary>
    private static readonly DateTimeOffset EntryTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = true,
        NewLine = "\n"
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 64
    };

    /// <summary>Property names whose string value names an item of a list this layout does not know.</summary>
    private static readonly string[] GenericKeys = ["id", "name", "key", "subjectType", "type"];

    private static readonly string[] ReservedNames =
    [
        "con", "prn", "aux", "nul",
        "com0", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt0", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9"
    ];

    /// <summary>
    /// The folder of <paramref name="package"/>: <c>package.json</c> and the files of its parts, ordered by
    /// path. A package without hashes gets them in <c>package.json</c>; a package with hashes keeps them as
    /// given, so reading reports a part whose given hash is stale.
    /// </summary>
    /// <exception cref="ArgumentException">The package is not one the format writes
    /// (<see cref="NhAssistantAgentPackageFormat.Check"/>).</exception>
    public static IReadOnlyList<NhAssistantAgentPackageFile> ToFiles(NhAssistantAgentPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!NhAssistantAgentPackageFormat.Check(package).Success)
        {
            throw new ArgumentException("The agent package is not one the format writes.", nameof(package));
        }

        var json = JsonSerializer.SerializeToNode(package, NhAssistantAgentPackageFormatJsonSerializerContext.Default.NhAssistantAgentPackage)!.AsObject();
        return WriteFolder(json, PartTypes.Format, index =>
        {
            var hashes = new JsonObject();
            foreach (var (part, hash) in NhAssistantAgentPackageService.HashesOf(package.Agents[index]))
            {
                hashes[part] = hash;
            }

            return hashes;
        });
    }

    /// <summary>
    /// The folder of a package's JSON, with the parts the records of <paramref name="types"/> describe:
    /// the layer below <see cref="ToFiles"/>, which a test drives with records the format does not have yet.
    /// </summary>
    /// <param name="hashes">The hashes of the agent at an index, for an agent the JSON gives none.</param>
    internal static IReadOnlyList<NhAssistantAgentPackageFile> WriteFolder(JsonObject package, PartTypes types, Func<int, JsonObject> hashes)
    {
        var writer = new FolderWriter(types);
        var manifestPath = writer.Reserve(ManifestPath);
        var manifest = new JsonObject
        {
            [LayoutProperty] = Layout,
            [LayoutVersionProperty] = LayoutVersion
        };
        foreach (var (name, value) in package)
        {
            if (name == AgentsProperty && value is JsonArray agents)
            {
                var entries = new JsonArray();
                for (var index = 0; index < agents.Count; index++)
                {
                    var position = index;
                    entries.Add(agents[index] is JsonObject agent
                        ? writer.WriteAgent(agent, () => hashes(position))
                        : agents[index]?.DeepClone());
                }

                manifest[name] = entries;
                continue;
            }

            manifest[name] = value?.DeepClone();
        }

        writer.Write(manifestPath, JsonText(manifest));
        return writer.Files();
    }

    /// <summary>
    /// Reads a folder back into its package: the package <c>package.json</c> describes, with the content of
    /// every file it and its parts name, read as <see cref="NhAssistantAgentPackageFormat.Read(ReadOnlySpan{byte})"/>
    /// reads a package, and every part's hash computed from the files. A part whose hash differs from the
    /// one <c>package.json</c> records, or that has none there, or a recorded part the folder no longer
    /// has, is reported in <see cref="NhAssistantAgentPackageFromFiles.EditedParts"/>; an agent without
    /// recorded hashes reports none. A text file's line endings read as <c>\n</c> and its final newline is
    /// not part of the text; a byte order mark is left out.
    /// <para>
    /// Fails with <c>assistant-package-files-invalid</c> for a folder this layout cannot read (the
    /// message names the file), <c>assistant-package-too-large</c> above <see cref="MaxFiles"/> files or
    /// <see cref="MaxTotalBytes"/>, <c>assistant-package-format-unsupported</c> for a newer layout version
    /// and as reading the package fails.
    /// </para>
    /// </summary>
    /// <param name="files">The files with their paths relative to the folder, <c>/</c> or <c>\</c> between
    /// folders.</param>
    public static TaskResult<NhAssistantAgentPackageFromFiles> FromFiles(IEnumerable<NhAssistantAgentPackageFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var folder = ReadFolder(files, PartTypes.Format);
        if (!folder.Success)
        {
            return TaskResult<NhAssistantAgentPackageFromFiles>.Failed(folder);
        }

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            folder.Data!.WriteTo(writer);
        }

        var read = NhAssistantAgentPackageFormat.Read(buffer.WrittenSpan);
        if (!read.Success)
        {
            return TaskResult<NhAssistantAgentPackageFromFiles>.Failed(read);
        }

        // The hashes come from the files; a part whose hash package.json records otherwise was edited.
        var package = read.Data!;
        var agents = new List<NhAssistantPackageAgent>(package.Agents.Count);
        var edited = new List<NhAssistantPackageEditedPart>();
        foreach (var agent in package.Agents)
        {
            var computed = NhAssistantAgentPackageService.HashesOf(agent);
            if (agent.Hashes is { } recorded)
            {
                edited.AddRange(EditsOf(agent.Id, recorded, computed));
            }

            agents.Add(agent with { Hashes = computed });
        }

        return TaskResult<NhAssistantAgentPackageFromFiles>.Succeeded(
            new NhAssistantAgentPackageFromFiles(package with { Agents = agents }, edited));
    }

    /// <summary>
    /// The ZIP of the folder of <paramref name="package"/>, its files at the root, as the export downloads
    /// it (<see cref="ToFiles"/>).
    /// </summary>
    public static byte[] ToZip(NhAssistantAgentPackage package)
    {
        return ToZip(ToFiles(package));
    }

    /// <summary>
    /// A ZIP of <paramref name="files"/>, for example of a package folder an application keeps in its
    /// repository: the entries ordered by path, compressed, with a fixed time, so the same files give the
    /// same ZIP on one platform.
    /// </summary>
    /// <exception cref="ArgumentException">A path is not a relative path inside the folder, or a path is
    /// named twice.</exception>
    public static byte[] ToZip(IEnumerable<NhAssistantAgentPackageFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            ArgumentNullException.ThrowIfNull(file);
            if (!TryNormalizePath(file.Path, out var path) || file.Content is null)
            {
                throw new ArgumentException("A file of the folder has no relative path inside the folder or no content.", nameof(files));
            }
            if (!paths.Add(path))
            {
                throw new ArgumentException("A path of the folder is named twice.", nameof(files));
            }

            entries[path] = file.Content;
        }

        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                entry.LastWriteTime = EntryTime;
                using var stream = entry.Open();
                stream.Write(Utf8.GetBytes(content));
            }
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// The files of a ZIP of a package folder: its files at the root, or in one folder that holds
    /// <c>package.json</c> (as a person zips a folder). Fails with <c>assistant-package-too-large</c> for a
    /// ZIP above <see cref="MaxZipBytes"/>, more than <see cref="MaxFiles"/> entries or files above
    /// <see cref="MaxTotalBytes"/> together, and with <c>assistant-package-files-invalid</c> for no ZIP or a
    /// damaged or encrypted one, an entry whose path leaves the folder or that a folder cannot hold (an
    /// absolute path, <c>..</c>, a drive) and a file that is no UTF-8 text. Nothing is written anywhere.
    /// </summary>
    public static TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>> ReadZip(byte[] zip)
    {
        ArgumentNullException.ThrowIfNull(zip);
        if (zip.Length > MaxZipBytes)
        {
            return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(TooLarge());
        }

        var files = new List<NhAssistantAgentPackageFile>();
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip, writable: false), ZipArchiveMode.Read);
            if (archive.Entries.Count > MaxFiles)
            {
                return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(TooLarge());
            }

            long total = 0;
            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                var directory = name.EndsWith('/');
                if (!TryNormalizePath(directory ? name.TrimEnd('/') : name, out var path))
                {
                    return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(Invalid(
                        "The ZIP holds an entry whose path leaves the folder or that a folder cannot hold: " + Describe(entry.FullName) + "."));
                }
                if (directory)
                {
                    continue;
                }

                var left = MaxTotalBytes - total;
                var bytes = entry.Length > left ? null : ReadEntry(entry, left);
                if (bytes is null)
                {
                    return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(TooLarge());
                }

                total += bytes.Length;
                if (!TryDecode(bytes, out var content))
                {
                    return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(Invalid("The file " + path + " is no UTF-8 text."));
                }

                files.Add(new NhAssistantAgentPackageFile(path, content));
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or NotSupportedException or IOException)
        {
            return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Failed(Invalid("The file is no ZIP of a package folder, or a damaged or encrypted one."));
        }

        return TaskResult<IReadOnlyList<NhAssistantAgentPackageFile>>.Succeeded(WithoutTopFolder(files));
    }

    /// <summary>
    /// Reads the package of a ZIP of its folder: <see cref="ReadZip"/>, then <see cref="FromFiles"/>.
    /// </summary>
    public static TaskResult<NhAssistantAgentPackageFromFiles> FromZip(byte[] zip)
    {
        var files = ReadZip(zip);
        return files.Success
            ? FromFiles(files.Data!)
            : TaskResult<NhAssistantAgentPackageFromFiles>.Failed(files);
    }

    /// <summary>
    /// The package JSON a folder describes, with every part and text in place of its reference, checked as
    /// <see cref="FromFiles"/> checks a folder but not yet read as a package: the layer below it, which a test
    /// drives with records the format does not have yet.
    /// </summary>
    internal static TaskResult<JsonObject> ReadFolder(IEnumerable<NhAssistantAgentPackageFile> files, PartTypes types)
    {
        try
        {
            var folder = new Dictionary<string, string>(StringComparer.Ordinal);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var count = 0;
            long total = 0;
            foreach (var file in files)
            {
                if (file?.Path is null || file.Content is null)
                {
                    throw new FolderException("A file of the folder has no path or no content.");
                }

                count++;
                total += Encoding.UTF8.GetByteCount(file.Content);
                if (count > MaxFiles || total > MaxTotalBytes)
                {
                    return TaskResult<JsonObject>.Failed(TooLarge());
                }
                if (!TryNormalizePath(file.Path, out var path))
                {
                    throw new FolderException("The path " + Describe(file.Path) + " leaves the folder or is one a folder cannot hold.");
                }
                if (!paths.Add(path))
                {
                    throw new FolderException("The folder names the file " + path + " twice.");
                }
                if (IsIgnored(path))
                {
                    continue;
                }

                folder[path] = file.Content.StartsWith(ByteOrderMark) ? file.Content[1..] : file.Content;
            }

            if (!folder.TryGetValue(ManifestPath, out var manifestText))
            {
                throw new FolderException("The folder has no package.json.");
            }
            if (ParseJson(ManifestPath, manifestText) is not JsonObject manifest
                || !manifest.TryGetPropertyValue(LayoutProperty, out var layout)
                || layout is not JsonValue layoutValue
                || !layoutValue.TryGetValue<string>(out var layoutName)
                || !string.Equals(layoutName, Layout, StringComparison.Ordinal)
                || !manifest.TryGetPropertyValue(LayoutVersionProperty, out var version)
                || version is not JsonValue versionValue
                || !versionValue.TryGetValue<int>(out var layoutVersion)
                || layoutVersion < 1)
            {
                throw new FolderException("package.json is not the manifest of a package folder (layout " + Layout + ").");
            }
            if (layoutVersion > LayoutVersion)
            {
                return TaskResult<JsonObject>.Failed(
                    NhAssistantErrorCodes.PackageFormatUnsupported,
                    "The folder has a newer layout version than this host reads.");
            }

            var reader = new FolderReader(folder, types);
            var package = reader.ReadPackage(manifest);
            if (reader.Unused() is { } unused)
            {
                throw new FolderException("The file " + unused + " is named by neither package.json nor a part.");
            }

            return TaskResult<JsonObject>.Succeeded(package);
        }
        catch (FolderException exception)
        {
            return TaskResult<JsonObject>.Failed(NhAssistantErrorCodes.PackageFilesInvalid, exception.Message);
        }
    }

    /// <summary>
    /// The parts of one agent whose files no longer have the hash <c>package.json</c> records, ordered by
    /// part key.
    /// </summary>
    private static IEnumerable<NhAssistantPackageEditedPart> EditsOf(
        string agentId,
        IReadOnlyDictionary<string, string> recorded,
        IReadOnlyDictionary<string, string> computed)
    {
        var parts = recorded.Keys.Concat(computed.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        foreach (var part in parts)
        {
            var known = recorded.TryGetValue(part, out var before);
            var present = computed.TryGetValue(part, out var after);
            if (!present)
            {
                yield return new NhAssistantPackageEditedPart(agentId, part, NhAssistantPackageEditedPartChanges.Removed);
            }
            else if (!known)
            {
                yield return new NhAssistantPackageEditedPart(agentId, part, NhAssistantPackageEditedPartChanges.Added);
            }
            else if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                yield return new NhAssistantPackageEditedPart(agentId, part, NhAssistantPackageEditedPartChanges.Changed);
            }
        }
    }

    /// <summary>
    /// A path relative to the folder with <c>/</c> between folders: not empty, no longer than
    /// <see cref="MaxPathLength"/>, not absolute, without a drive, control characters, empty, <c>.</c> or
    /// <c>..</c> segments or a segment that ends with a dot or a space, which a folder cannot hold as named.
    /// </summary>
    internal static bool TryNormalizePath(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrEmpty(path) || path.Length > MaxPathLength)
        {
            return false;
        }

        var value = path.Replace('\\', '/');
        if (value.StartsWith('/') || value.Contains(':', StringComparison.Ordinal) || value.Any(char.IsControl))
        {
            return false;
        }

        var segments = value.Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".." || segment.EndsWith('.') || segment.EndsWith(' ')))
        {
            return false;
        }

        normalized = string.Join('/', segments);
        return true;
    }

    /// <summary>
    /// A file reading leaves out: a hidden file or folder (a segment that starts with a dot, such as
    /// <c>.gitkeep</c>) and the <c>__MACOSX</c> folder of a ZIP made on macOS.
    /// </summary>
    private static bool IsIgnored(string path)
    {
        return path.StartsWith("__MACOSX/", StringComparison.Ordinal)
               || path.Split('/').Any(segment => segment.StartsWith('.'));
    }

    /// <summary>
    /// The files of a ZIP without the one folder that holds them all and <c>package.json</c>, as a person
    /// zips a folder; the files as they are otherwise.
    /// </summary>
    private static IReadOnlyList<NhAssistantAgentPackageFile> WithoutTopFolder(IReadOnlyList<NhAssistantAgentPackageFile> files)
    {
        var relevant = files.Where(file => !IsIgnored(file.Path)).ToArray();
        if (relevant.Length == 0 || relevant.Any(file => file.Path == ManifestPath))
        {
            return files;
        }

        var tops = relevant.Select(file => file.Path.Split('/')[0]).Distinct(StringComparer.Ordinal).ToArray();
        if (tops.Length != 1 || relevant.All(file => file.Path != tops[0] + "/" + ManifestPath))
        {
            return files;
        }

        var prefix = tops[0] + "/";
        return files
            .Where(file => file.Path.StartsWith(prefix, StringComparison.Ordinal))
            .Select(file => file with { Path = file.Path[prefix.Length..] })
            .ToArray();
    }

    private static byte[]? ReadEntry(ZipArchiveEntry entry, long limit)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static bool TryDecode(byte[] bytes, out string text)
    {
        try
        {
            text = Utf8.GetString(bytes);
            return true;
        }
        catch (ArgumentException)
        {
            text = string.Empty;
            return false;
        }
    }

    /// <summary>A path from a ZIP or a caller for a message: at most 200 characters, without control characters.</summary>
    private static string Describe(string? path)
    {
        var value = new string((path ?? string.Empty).Select(character => char.IsControl(character) ? '?' : character).ToArray());
        return value.Length > 200 ? value[..200] + "..." : value;
    }

    private static JsonNode? ParseJson(string path, string content)
    {
        try
        {
            return JsonNode.Parse(content, documentOptions: DocumentOptions);
        }
        catch (JsonException)
        {
            throw new FolderException("The file " + path + " is no JSON.");
        }
    }

    /// <summary>
    /// The JSON of a file of the layout: two spaces of indentation, <c>\n</c> line endings, characters
    /// escaped only where JSON requires it, and a final newline.
    /// </summary>
    private static string JsonText(JsonNode? node)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            if (node is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                node.WriteTo(writer);
            }
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }

    /// <summary>
    /// Whether a text survives a text file as it is: without a carriage return, which a checkout may
    /// change, without a byte order mark at its start, and without a lone surrogate, which UTF-8 cannot hold.
    /// </summary>
    private static bool IsTextFile(string text)
    {
        if (text.Contains('\r', StringComparison.Ordinal) || text.StartsWith(ByteOrderMark))
        {
            return false;
        }

        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                index++;
            }
            else if (char.IsSurrogate(text[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The text of a text file: <c>\n</c> line endings, without the final newline the layout writes.</summary>
    private static string TextOf(string content)
    {
        var text = content.Replace("\r\n", "\n", StringComparison.Ordinal);
        return text.EndsWith('\n') ? text[..^1] : text;
    }

    private static JsonObject Reference(string path)
    {
        return new JsonObject { [FileReference] = path };
    }

    /// <summary>The path a value refers to when it is a reference to a file, <c>{ "$file": "path" }</c>.</summary>
    private static string? ReferenceOf(JsonNode? value)
    {
        return value is JsonObject { Count: 1 } reference
               && reference.TryGetPropertyValue(FileReference, out var path)
               && path is JsonValue pathValue
               && pathValue.TryGetValue<string>(out var text)
            ? text
            : null;
    }

    private static bool IsTextProperty(JsonTypeInfo? part, string name)
    {
        return part?.Kind == JsonTypeInfoKind.Object
               && part.Properties.Any(property => string.Equals(property.Name, name, StringComparison.Ordinal)
                                                  && (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(string));
    }

    /// <summary>
    /// The file name of a text of a part, or <see langword="null"/> for a text that stays in the part's
    /// JSON: <c>instructions</c> as Markdown, <c>script</c> as JavaScript named after the part's file, and a
    /// property whose name ends with <c>Schema</c> as JSON. A part that shares its folder with parts of its
    /// kind prefixes its own name.
    /// </summary>
    private static string? TextFileName(string name, string stem, bool ownsFolder)
    {
        if (name == "script")
        {
            return stem + ".js";
        }

        var file = name switch
        {
            "instructions" => "instructions.md",
            _ when name.Length > "Schema".Length && name.EndsWith("Schema", StringComparison.Ordinal) => Kebab(name) + ".json",
            _ => null
        };
        if (file is null)
        {
            return null;
        }

        return ownsFolder ? file : stem + "." + file;
    }

    /// <summary>A part key, id or name as a file or folder name that every file system holds.</summary>
    private static string SafeName(string? value)
    {
        var builder = new StringBuilder();
        foreach (var character in value ?? string.Empty)
        {
            builder.Append(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '-');
        }

        var name = builder.ToString().Trim('.');
        if (name.Length > MaxNameLength)
        {
            name = name[..MaxNameLength].TrimEnd('.');
        }
        if (name.Length == 0)
        {
            name = "part";
        }

        var stem = name.Split('.')[0];
        return ReservedNames.Contains(stem, StringComparer.OrdinalIgnoreCase) ? "_" + name : name;
    }

    /// <summary>A camelCase property name in dash-case, such as <c>hand-offs</c> for <c>handOffs</c>.</summary>
    private static string Kebab(string name)
    {
        var builder = new StringBuilder();
        foreach (var character in name)
        {
            if (char.IsUpper(character))
            {
                if (builder.Length > 0)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(character));
            }
            else
            {
                builder.Append(character);
            }
        }

        return SafeName(builder.ToString());
    }

    private static string DirectoryOf(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? string.Empty : path[..slash];
    }

    private static string FileNameOf(string path)
    {
        return path[(path.LastIndexOf('/') + 1)..];
    }

    private static string StemOf(string path)
    {
        var name = FileNameOf(path);
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? name : name[..dot];
    }

    private static TaskResult TooLarge()
    {
        return TaskResult.Failed(
            NhAssistantErrorCodes.PackageTooLarge,
            "The package folder holds more than " + MaxFiles.ToString(CultureInfo.InvariantCulture)
            + " files or more than 2 MiB, or its ZIP is larger than 4 MiB.");
    }

    private static TaskResult Invalid(string message)
    {
        return TaskResult.Failed(NhAssistantErrorCodes.PackageFilesInvalid, message);
    }

    /// <summary>How a property of an agent travels: in <c>package.json</c>, or as one file, a file per item of a list or per entry of a map.</summary>
    internal enum PartShape
    {
        Inline,
        Single,
        List,
        Map
    }

    /// <summary>
    /// The records a folder follows: which property of an agent is a part, a list or a map of parts, and
    /// which properties of a part are texts. The format's records by default (<see cref="Format"/>); a test
    /// gives records with parts the format does not have yet.
    /// </summary>
    internal sealed class PartTypes(JsonSerializerContext context, Type agentType)
    {
        /// <summary>The records of the agent package format.</summary>
        internal static PartTypes Format { get; } = new(NhAssistantAgentPackageFormatJsonSerializerContext.Default, typeof(NhAssistantPackageAgent));

        private readonly JsonTypeInfo agent = context.GetTypeInfo(agentType)
                                              ?? throw new ArgumentException("The context does not describe the agent's record.", nameof(agentType));

        /// <summary>How the agent's property <paramref name="name"/> travels, with the record of its part.</summary>
        internal (PartShape Shape, JsonTypeInfo? Element) ShapeOf(string name)
        {
            var property = agent.Properties.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.Ordinal));
            if (property is null)
            {
                return (PartShape.Inline, null);
            }
            if (IsPart(property.PropertyType, out var part))
            {
                return (PartShape.Single, part);
            }

            var info = context.GetTypeInfo(property.PropertyType);
            if (info is { Kind: JsonTypeInfoKind.Enumerable, ElementType: { } item } && IsPart(item, out var listed))
            {
                return (PartShape.List, listed);
            }
            if (info is { Kind: JsonTypeInfoKind.Dictionary, ElementType: { } value } && IsPart(value, out var mapped))
            {
                return (PartShape.Map, mapped);
            }

            return (PartShape.Inline, null);
        }

        /// <summary>
        /// Whether a value of <paramref name="type"/> is a part of its own: an object of the format, or any
        /// JSON value (<see cref="JsonElement"/>), such as a metadata value.
        /// </summary>
        private bool IsPart(Type type, out JsonTypeInfo? info)
        {
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            info = underlying == typeof(JsonElement) ? null : context.GetTypeInfo(underlying);
            return underlying == typeof(JsonElement) || info?.Kind == JsonTypeInfoKind.Object;
        }
    }

    /// <summary>The failure of a folder this layout cannot read, with the file it names.</summary>
    private sealed class FolderException(string message) : Exception(message);

    /// <summary>Writes the files of one package, each path once, also where a file system ignores case.</summary>
    private sealed class FolderWriter(PartTypes types)
    {
        private readonly SortedDictionary<string, string> files = new(StringComparer.Ordinal);
        private readonly HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);

        internal IReadOnlyList<NhAssistantAgentPackageFile> Files()
        {
            return files.Select(file => new NhAssistantAgentPackageFile(file.Key, file.Value)).ToArray();
        }

        internal void Write(string path, string content)
        {
            files[path] = content;
        }

        /// <summary>The path, or the first of <c>name-2.ext</c>, <c>name-3.ext</c>, ... that is free.</summary>
        internal string Reserve(string path)
        {
            var candidate = path;
            for (var number = 2; !taken.Add(candidate); number++)
            {
                var folder = DirectoryOf(path);
                var name = FileNameOf(path);
                var dot = name.LastIndexOf('.');
                var numbered = dot <= 0
                    ? name + "-" + number.ToString(CultureInfo.InvariantCulture)
                    : name[..dot] + "-" + number.ToString(CultureInfo.InvariantCulture) + name[dot..];
                candidate = folder.Length == 0 ? numbered : folder + "/" + numbered;
            }

            return candidate;
        }

        /// <summary>
        /// The manifest entry of one agent: its parts replaced by references to their files under
        /// <c>agents/{agentId}/</c>, and every part's hash, computed when the package has none.
        /// </summary>
        internal JsonObject WriteAgent(JsonObject json, Func<JsonObject> hashes)
        {
            var id = json.TryGetPropertyValue("id", out var idValue) && idValue is JsonValue text && text.TryGetValue<string>(out var agentId)
                ? agentId
                : null;
            var folder = Reserve("agents/" + SafeName(id));
            var skills = new Dictionary<string, string>(StringComparer.Ordinal);
            var entry = new JsonObject();
            foreach (var (name, value) in json)
            {
                var (shape, element) = types.ShapeOf(name);
                switch (shape)
                {
                    case PartShape.Single:
                        entry[name] = Reference(WritePart(PartFile(folder, name, null, skills), value, element));
                        break;
                    case PartShape.List when value is JsonArray items:
                        var listed = new JsonArray();
                        for (var index = 0; index < items.Count; index++)
                        {
                            var key = KeyOf(name, items[index], index);
                            listed.Add(Reference(WritePart(PartFile(folder, name, key, skills), items[index], element)));
                        }

                        entry[name] = listed;
                        break;
                    case PartShape.Map when value is JsonObject map:
                        var named = new JsonObject();
                        foreach (var (key, item) in map)
                        {
                            named[key] = Reference(WritePart(PartFile(folder, name, key, skills), item, element));
                        }

                        entry[name] = named;
                        break;
                    default:
                        entry[name] = value?.DeepClone();
                        break;
                }
            }

            if (!entry.ContainsKey(HashesProperty))
            {
                entry[HashesProperty] = hashes();
            }

            return entry;
        }

        /// <summary>
        /// The file of a part: the names of the parts the layout knows, and for another part a JSON file
        /// named after its property, in a folder named after it for a list or map. A part that owns its
        /// folder names its texts plainly.
        /// </summary>
        private (string Path, bool OwnsFolder) PartFile(string folder, string property, string? key, Dictionary<string, string> skills)
        {
            string SkillFolder(string skillId)
            {
                if (!skills.TryGetValue(skillId, out var path))
                {
                    path = Reserve(folder + "/skills/" + SafeName(skillId));
                    skills[skillId] = path;
                }

                return path;
            }

            return property switch
            {
                "definition" => (Reserve(folder + "/agent.json"), true),
                "runSettings" => (Reserve(folder + "/run-settings.json"), true),
                "skills" => (Reserve(SkillFolder(key ?? string.Empty) + "/skill.json"), true),
                "ruleScripts" => (Reserve((key is null ? folder : SkillFolder(key)) + "/rules.json"), false),
                "consultations" => (Reserve(Reserve(folder + "/consultations/" + SafeName(key)) + "/consultation.json"), true),
                "triggers" => (Reserve(folder + "/triggers/" + SafeName(key) + ".json"), false),
                "handOffs" => (Reserve(folder + "/hand-offs/" + SafeName(key) + ".json"), false),
                "metadata" => (Reserve(folder + "/metadata/" + SafeName(key) + ".json"), false),
                _ when key is null => (Reserve(folder + "/" + Kebab(property) + ".json"), false),
                _ => (Reserve(folder + "/" + Kebab(property) + "/" + SafeName(key) + ".json"), false)
            };
        }

        /// <summary>
        /// The key that names an item of a list: the id of a skill or trigger, the subject type of a
        /// consultation or hand-off, the skill of a rule script (<see langword="null"/> for the agent's own
        /// rules); for a list the layout does not know its id, name, key, subject type or type, otherwise
        /// its position.
        /// </summary>
        private static string? KeyOf(string property, JsonNode? item, int index)
        {
            string? Text(string name)
            {
                return item is JsonObject value
                       && value.TryGetPropertyValue(name, out var text)
                       && text is JsonValue textValue
                       && textValue.TryGetValue<string>(out var result)
                       && result.Length > 0
                    ? result
                    : null;
            }

            var position = (index + 1).ToString(CultureInfo.InvariantCulture);
            return property switch
            {
                "skills" or "triggers" => Text("id") ?? position,
                "consultations" or "handOffs" => Text("subjectType") ?? position,
                "ruleScripts" => Text("skill"),
                _ => GenericKeys.Select(Text).FirstOrDefault(key => key is not null) ?? position
            };
        }

        /// <summary>
        /// Writes one part: its texts as files of their own where they survive a text file, then the part
        /// as JSON. Answers the part's path.
        /// </summary>
        private string WritePart((string Path, bool OwnsFolder) file, JsonNode? value, JsonTypeInfo? element)
        {
            var folder = DirectoryOf(file.Path);
            var stem = StemOf(file.Path);
            var content = value?.DeepClone();
            if (content is JsonObject part && element?.Kind == JsonTypeInfoKind.Object)
            {
                var written = new JsonObject();
                foreach (var (name, child) in part)
                {
                    if (IsTextProperty(element, name)
                        && TextFileName(name, stem, file.OwnsFolder) is { } fileName
                        && child is JsonValue textValue
                        && textValue.TryGetValue<string>(out var text)
                        && IsTextFile(text))
                    {
                        var path = Reserve(folder + "/" + fileName);
                        Write(path, text + "\n");
                        written[name] = Reference(FileNameOf(path));
                        continue;
                    }

                    written[name] = child?.DeepClone();
                }

                content = written;
            }

            Write(file.Path, JsonText(content));
            return file.Path;
        }
    }

    /// <summary>Reads the parts and texts <c>package.json</c> names, and remembers which files it read.</summary>
    private sealed class FolderReader(IReadOnlyDictionary<string, string> files, PartTypes types)
    {
        private readonly HashSet<string> used = new(StringComparer.Ordinal) { ManifestPath };

        /// <summary>The package <c>package.json</c> describes, with every part in place of its reference.</summary>
        internal JsonObject ReadPackage(JsonObject manifest)
        {
            var package = new JsonObject();
            foreach (var (name, value) in manifest)
            {
                if (name is LayoutProperty or LayoutVersionProperty)
                {
                    continue;
                }
                if (name == AgentsProperty && value is JsonArray agents)
                {
                    var resolved = new JsonArray();
                    foreach (var agent in agents)
                    {
                        resolved.Add(agent is JsonObject entry ? ReadAgent(entry) : agent?.DeepClone());
                    }

                    package[name] = resolved;
                    continue;
                }

                package[name] = value?.DeepClone();
            }

            return package;
        }

        /// <summary>The first file, by path, that neither <c>package.json</c> nor a part named.</summary>
        internal string? Unused()
        {
            return files.Keys.Where(path => !used.Contains(path)).Order(StringComparer.Ordinal).FirstOrDefault();
        }

        private JsonObject ReadAgent(JsonObject entry)
        {
            var agent = new JsonObject();
            foreach (var (name, value) in entry)
            {
                var (shape, element) = types.ShapeOf(name);
                agent[name] = shape switch
                {
                    PartShape.Single => ReadPart(value, string.Empty, element),
                    PartShape.List when value is JsonArray items => new JsonArray(items.Select(item => ReadPart(item, string.Empty, element)).ToArray()),
                    PartShape.Map when value is JsonObject map => ReadMap(map, element),
                    _ => value?.DeepClone()
                };
            }

            return agent;
        }

        private JsonObject ReadMap(JsonObject map, JsonTypeInfo? element)
        {
            var read = new JsonObject();
            foreach (var (key, value) in map)
            {
                read[key] = ReadPart(value, string.Empty, element);
            }

            return read;
        }

        /// <summary>
        /// A part: the JSON of the file it refers to, or the value itself when it is written in place, with
        /// every text it refers to read from its file.
        /// </summary>
        private JsonNode? ReadPart(JsonNode? value, string folder, JsonTypeInfo? element)
        {
            var content = value?.DeepClone();
            var partFolder = folder;
            if (ReferenceOf(value) is { } reference)
            {
                var path = Locate(folder, reference);
                content = ParseJson(path, Take(path));
                partFolder = DirectoryOf(path);
            }

            if (content is JsonObject part && element?.Kind == JsonTypeInfoKind.Object)
            {
                foreach (var name in part.Select(property => property.Key).ToArray())
                {
                    if (IsTextProperty(element, name) && ReferenceOf(part[name]) is { } textReference)
                    {
                        part[name] = JsonValue.Create(TextOf(Take(Locate(partFolder, textReference))));
                    }
                }
            }

            return content;
        }

        private static string Locate(string folder, string reference)
        {
            if (!TryNormalizePath(folder.Length == 0 ? reference : folder + "/" + reference, out var path))
            {
                throw new FolderException("A reference names " + Describe(reference) + ", which leaves the folder or is one a folder cannot hold.");
            }

            return path;
        }

        private string Take(string path)
        {
            if (!files.TryGetValue(path, out var content))
            {
                throw new FolderException("A part names the file " + path + ", which the folder does not have.");
            }

            used.Add(path);
            return content;
        }
    }
}

/// <summary>
/// A file of a package folder (<see cref="NhAssistantAgentPackageFiles"/>).
/// </summary>
/// <param name="Path">The path relative to the folder, <c>/</c> between folders, such as
/// <c>agents/project-intake/instructions.md</c>.</param>
/// <param name="Content">The file's text, UTF-8 on disk.</param>
public sealed record NhAssistantAgentPackageFile(string Path, string Content);

/// <summary>
/// A package read from its folder (<see cref="NhAssistantAgentPackageFiles.FromFiles"/>).
/// </summary>
/// <param name="Package">The package, with every part's hash computed from the files; import it as a
/// package read from JSON.</param>
/// <param name="EditedParts">The parts whose files no longer have the hash <c>package.json</c> records, per
/// agent ordered by part key: changed by hand, added without a recorded hash, or recorded and no longer
/// there. Empty when the files are as they were written.</param>
public sealed record NhAssistantAgentPackageFromFiles(
    NhAssistantAgentPackage Package,
    IReadOnlyList<NhAssistantPackageEditedPart> EditedParts);

/// <summary>
/// A part of a package folder that differs from the hash <c>package.json</c> records.
/// </summary>
/// <param name="AgentId">The agent.</param>
/// <param name="Part">The part key, such as <c>agent</c> or <c>skill:triage</c>.</param>
/// <param name="Change">What differs, one of <see cref="NhAssistantPackageEditedPartChanges"/>.</param>
public sealed record NhAssistantPackageEditedPart(string AgentId, string Part, string Change);

/// <summary>
/// The values of <see cref="NhAssistantPackageEditedPart.Change"/>.
/// </summary>
public static class NhAssistantPackageEditedPartChanges
{
    /// <summary>The part's files have another hash than <c>package.json</c> records.</summary>
    public const string Changed = "changed";

    /// <summary>The part has no hash in <c>package.json</c>.</summary>
    public const string Added = "added";

    /// <summary><c>package.json</c> records a hash of a part the folder no longer has.</summary>
    public const string Removed = "removed";
}
