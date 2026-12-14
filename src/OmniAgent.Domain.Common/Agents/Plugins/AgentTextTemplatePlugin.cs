using System;
using System.Collections.Generic;
using HandlebarsDotNet;
using HandlebarsDotNet.Helpers;
using HandlebarsDotNet.Helpers.Utils;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.PromptTemplates.Handlebars;
using OmniAgent.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentTextTemplatePlugin : BaseAgentPlugin, IAgentTextTemplatePlugin
{
    private readonly Lazy<IHandlebars> _handlebars = new(
        () =>
        {
            var handlebars = Handlebars.Create();
            var kernelTemplateOptions = new HandlebarsPromptTemplateOptions
            {
                EnableHtmlDecoder = false,
                UseCategoryPrefix = false
            };
            HandlebarsHelpers.Register(
                handlebars,
                options =>
                {
                    options.PrefixSeparator = kernelTemplateOptions.PrefixSeparator;
                    options.Categories = kernelTemplateOptions.Categories;
                    options.UseCategoryPrefix = kernelTemplateOptions.UseCategoryPrefix;
                    options.CustomHelperPaths = kernelTemplateOptions.CustomHelperPaths;
                }
            );
            KernelHandlebarsHelpers.Register(handlebars);
            return handlebars;
        }
    );

    private IHandlebars HandlebarsInstance => _handlebars.Value;

    public string RenderTemplate(string template, Dictionary<string, object?>? data = null)
    {
        var compiled = HandlebarsInstance.Compile(template)(data).Trim();

        return HtmlUtils.HtmlDecode(compiled);
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(RenderTemplate, "RenderTemplate", "Renders a template using Handlebars with data dictionary")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}