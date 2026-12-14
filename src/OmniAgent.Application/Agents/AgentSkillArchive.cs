using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OmniAgent.Agents;

/// <summary>
/// Reads skill packages from untrusted zip files. Nothing is ever written to disk. Sizes are enforced
/// on the decompressed stream, as the sizes a zip declares cannot be trusted.
/// </summary>
public static class AgentSkillArchive
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public sealed record Options(int MaxEntries, bool StripTopFolder = false, string? Folder = null);

    public static List<AgentSkillPackageDto> Read(Stream zip, Options options)
    {
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);

        if (archive.Entries.Count > options.MaxEntries)
        {
            throw new AgentSkillArchiveException("AgentSkillTooLarge");
        }

        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        var folder = string.IsNullOrEmpty(options.Folder) ? string.Empty : $"{options.Folder}/";

        foreach (var entry in archive.Entries)
        {
            var path = entry.FullName.Replace('\\', '/');
            var segments = path.TrimEnd('/').Split('/');

            if (path.StartsWith('/') || path.Contains(':') || segments.Any(x => x is "" or "." or ".."))
            {
                throw new AgentSkillArchiveException("AgentSkillInvalidFilePath");
            }

            if (path.EndsWith('/') || segments.Any(x => x is "__MACOSX" or ".git" or ".DS_Store" or "Thumbs.db"))
            {
                continue;
            }

            if (options.StripTopFolder)
            {
                path = string.Join('/', segments[1..]);
            }

            if (path.Length > 0
                && path.StartsWith(folder, StringComparison.Ordinal)
                && !entries.TryAdd(path[folder.Length..], entry))
            {
                throw new AgentSkillArchiveException("AgentSkillInvalidFilePath");
            }
        }

        // Deepest first, so a skill nested in another one owns its own files.
        var roots = entries.Keys
            .Where(x => x.Split('/')[^1].Equals(AgentSkillContent.SkillFileName, StringComparison.OrdinalIgnoreCase))
            .Select(x => x[..^AgentSkillContent.SkillFileName.Length])
            .OrderByDescending(x => x.Length)
            .ToList();

        if (roots.Count == 0)
        {
            throw new AgentSkillArchiveException("AgentSkillNotFoundInArchive");
        }

        if (roots.Count > AgentSkillLimits.MaxPackagesPerImport)
        {
            throw new AgentSkillArchiveException("AgentSkillTooLarge");
        }

        var files = roots.ToDictionary(x => x, _ => new List<(string Path, ZipArchiveEntry Entry)>(), StringComparer.Ordinal);

        foreach (var (path, entry) in entries)
        {
            var root = roots.FirstOrDefault(x => path.StartsWith(x, StringComparison.Ordinal));

            if (root != null)
            {
                files[root].Add((path[root.Length..], entry));
            }
        }

        var budget = AgentSkillLimits.MaxImportLength;
        var packages = new List<AgentSkillPackageDto>();

        foreach (var root in roots.OrderBy(x => x, StringComparer.Ordinal))
        {
            var sourcePath = $"{folder}{root}".TrimEnd('/');
            packages.Add(ReadPackage(sourcePath.Length == 0 ? "." : sourcePath, files[root], ref budget));
        }

        return packages;
    }

    public static byte[] Write(AgentSkillDto skill)
    {
        using var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            var folder = AgentSkillMarkdown.ToSlug(skill.Name);

            Add(
                archive,
                $"{folder}/{AgentSkillContent.SkillFileName}",
                AgentSkillMarkdown.Format(skill.Name, skill.Description, skill.ExtraFrontmatter, skill.Instructions)
            );

            foreach (var file in skill.Files)
            {
                Add(archive, $"{folder}/{file.Path}", file.Content);
            }
        }

        return stream.ToArray();
    }

    public static bool TryReadLimited(Stream source, int limit, out byte[] bytes)
    {
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        int read;

        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (target.Length + read > limit)
            {
                bytes = [];
                return false;
            }

            target.Write(buffer, 0, read);
        }

        bytes = target.ToArray();

        return true;
    }

    private static void Add(ZipArchive archive, string path, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(path).Open(), StrictUtf8);
        writer.Write(content);
    }

    private static AgentSkillPackageDto ReadPackage(string sourcePath, List<(string Path, ZipArchiveEntry Entry)> entries, ref int budget)
    {
        var folderName = sourcePath.Split('/')[^1];
        var package = new AgentSkillPackageDto
        {
            SourcePath = sourcePath,
            Name = folderName == "." ? "skill" : folderName,
            Instructions = string.Empty
        };

        // SKILL.md is not counted as one of the files.
        if (entries.Count > AgentSkillLimits.MaxFiles + 1)
        {
            package.Error = "AgentSkillTooLarge";
            return package;
        }

        var total = 0;
        var hasSkillFile = false;

        foreach (var (path, entry) in entries.OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase))
        {
            var isSkillFile = path.Equals(AgentSkillContent.SkillFileName, StringComparison.OrdinalIgnoreCase);
            var limit = isSkillFile ? AgentSkillLimits.MaxSkillMarkdownLength : AgentSkillLimits.MaxFileLength;

            if ((!isSkillFile && !AgentSkillContent.IsValidPath(path)) || (isSkillFile && hasSkillFile))
            {
                return Fail(package, "AgentSkillInvalidFilePath", path);
            }

            if (!TryReadEntry(entry, Math.Min(limit, budget), out var bytes))
            {
                return Fail(package, "AgentSkillTooLarge", path);
            }

            budget -= bytes.Length;

            if (!TryDecode(bytes, out var content))
            {
                return Fail(package, "AgentSkillBinaryContent", path);
            }

            if (isSkillFile)
            {
                hasSkillFile = true;

                if (!AgentSkillMarkdown.TryParse(content, out var frontmatter, out var body)
                    || string.IsNullOrWhiteSpace(frontmatter.Name)
                    || string.IsNullOrWhiteSpace(frontmatter.Description))
                {
                    return Fail(package, "AgentSkillInvalidSkillFile", path);
                }

                package.Name = frontmatter.Name.Trim();
                package.Description = frontmatter.Description.Trim();
                package.ExtraFrontmatter = frontmatter.Extra;
                package.Instructions = body;
            }
            else
            {
                total += bytes.Length;

                if (total > AgentSkillLimits.MaxTotalFileLength)
                {
                    return Fail(package, "AgentSkillTooLarge", path);
                }

                package.Files.Add(new AgentSkillFileDto { Path = path, Content = content });
            }
        }

        return package;
    }

    private static AgentSkillPackageDto Fail(AgentSkillPackageDto package, string error, string path)
    {
        package.Error = error;
        package.SourcePath = $"{package.SourcePath} ({path})";
        package.Files.Clear();
        package.Instructions = string.Empty;

        return package;
    }

    private static bool TryReadEntry(ZipArchiveEntry entry, int limit, out byte[] bytes)
    {
        bytes = [];

        try
        {
            using var source = entry.Open();

            return TryReadLimited(source, limit, out bytes);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool TryDecode(byte[] bytes, out string content)
    {
        try
        {
            content = StrictUtf8.GetString(bytes).TrimStart('\uFEFF');

            return AgentSkillContent.IsText(content);
        }
        catch (DecoderFallbackException)
        {
            content = string.Empty;
            return false;
        }
    }
}