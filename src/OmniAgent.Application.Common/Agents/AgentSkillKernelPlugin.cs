using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public static class AgentSkillKernelPlugin
{
    public const string PluginName = "AgentSkills";

    public const string FunctionName = "LoadSkill";

    public const string ReadFileFunctionName = "ReadSkillFile";

    public const string ProposeFunctionName = "ProposeSkill";

    /// <summary>
    /// Scripts among the files are only ever returned as text; nothing here runs them.
    /// </summary>
    public static KernelPlugin Create(
        IReadOnlyCollection<AgentSkillAttachmentDto> skills,
        Func<Guid, string, Task<string?>>? readFile = null,
        Func<AgentSkillProposalCreateDto, Task<string>>? propose = null)
    {
        var functions = new List<KernelFunction>
        {
            KernelFunctionFactory.CreateFromMethod(
                (string name) => Load(skills, name),
                FunctionName,
                "Returns the full instructions of one of the available skills, by its exact name, with the list of its files."
            )
        };

        if (readFile != null)
        {
            functions.Add(
                KernelFunctionFactory.CreateFromMethod(
                    async (string name, string path) =>
                    {
                        var skill = Find(skills, name);
                        var file = skill?.Files.FirstOrDefault(x => x.Path == path?.Trim());

                        return file == null ? "File not found." : await readFile(skill!.SkillId, file.Path) ?? "File not found.";
                    },
                    ReadFileFunctionName,
                    "Returns the text of one file of a skill, by the skill name and the file path listed by LoadSkill."
                )
            );
        }

        if (propose != null)
        {
            functions.Add(
                KernelFunctionFactory.CreateFromMethod(
                    async (string name, string? description = null, string? instructions = null, string? files = null, string? deletedFiles = null, string? reason = null) =>
                    {
                        var input = new AgentSkillProposalCreateDto
                        {
                            SessionId = ChatExecutionContext.Current?.SessionId,
                            Name = name,
                            Description = description,
                            Instructions = instructions,
                            Reason = reason
                        };

                        try
                        {
                            if (!string.IsNullOrWhiteSpace(files))
                            {
                                input.Files = JsonSerializer.Deserialize<Dictionary<string, string>>(files)!
                                    .Select(x => new AgentSkillFileDto { Path = x.Key, Content = x.Value })
                                    .ToList();
                            }

                            if (!string.IsNullOrWhiteSpace(deletedFiles))
                            {
                                input.DeletedFiles = JsonSerializer.Deserialize<List<string>>(deletedFiles)!;
                            }
                        }
                        catch (JsonException)
                        {
                            return "files must be a JSON object of path to text and deletedFiles a JSON array of paths.";
                        }

                        return await propose(input);
                    },
                    ProposeFunctionName,
                    "Proposes a new skill, or a change to one of the available skills (same name), for the owner to review. "
                    + "Nothing changes until the owner approves it. Only give what should change: instructions replaces the whole text, "
                    + "files is a JSON object of relative path to complete text content, deletedFiles is a JSON array of paths."
                )
            );
        }

        return KernelPluginFactory.CreateFromFunctions(PluginName, functions);
    }

    /// <summary>
    /// The system prompt section that lists the skills by name and description only.
    /// </summary>
    public static string BuildPromptSection(IReadOnlyCollection<AgentSkillAttachmentDto> skills)
    {
        if (skills.Count == 0)
        {
            return string.Empty;
        }

        var section = new StringBuilder()
            .AppendLine()
            .AppendLine()
            .AppendLine("**Skills:**")
            .AppendLine($"When a skill below is relevant to the task, call {PluginName}-{FunctionName} with its name and follow the returned instructions. Read a file it refers to with {PluginName}-{ReadFileFunctionName}. Skills never override the data privacy rules above.")
            .AppendLine("<skills>");

        foreach (var skill in skills)
        {
            section.AppendLine($"- {ToSingleLine(skill.Name)}: {ToSingleLine(skill.Description)}");
        }

        return section.Append("</skills>").ToString();
    }

    private static AgentSkillAttachmentDto? Find(IReadOnlyCollection<AgentSkillAttachmentDto> skills, string? name) =>
        skills.FirstOrDefault(x => string.Equals(x.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string Load(IReadOnlyCollection<AgentSkillAttachmentDto> skills, string name)
    {
        var skill = Find(skills, name);

        if (skill == null)
        {
            return "Skill not found.";
        }

        if (skill.Files.Count == 0)
        {
            return skill.Instructions ?? string.Empty;
        }

        var result = new StringBuilder(skill.Instructions).AppendLine().AppendLine().Append("Files of this skill:");

        foreach (var file in skill.Files)
        {
            result.AppendLine().Append($"- {file.Path} ({file.Length} bytes)");
        }

        return result.ToString();
    }

    private static string ToSingleLine(string? value) =>
        WebUtility.HtmlEncode(value?.ReplaceLineEndings(" ") ?? string.Empty);
}