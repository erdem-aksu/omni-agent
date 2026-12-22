using OmniAgent.Localization;
using Volo.Abp.Localization;
using Volo.Abp.TextTemplating;
using Volo.Abp.TextTemplating.Razor;

namespace OmniAgent.Emailing;

public class OmniAgentTemplateDefinitionProvider : TemplateDefinitionProvider
{
    public override void Define(ITemplateDefinitionContext context)
    {
        context.Add(
            new TemplateDefinition(
                    OmniAgentEmailTemplates.Layout,
                    isLayout: true
                )
                .WithVirtualFilePath("/Emailing/Templates/Layout.cshtml", true)
                .WithRazorEngine()
        );

        context.Add(
            new TemplateDefinition(
                    OmniAgentEmailTemplates.Account.PasswordReset,
                    displayName: LocalizableString.Create<OmniAgentResource>($"TextTemplate:{OmniAgentEmailTemplates.Account.PasswordReset}"),
                    layout: OmniAgentEmailTemplates.Layout,
                    localizationResource: typeof(OmniAgentResource)
                )
                .WithVirtualFilePath("/Emailing/Templates/Account/PasswordReset.cshtml", true)
                .WithRazorEngine()
        );

        context.Add(
            new TemplateDefinition(
                    OmniAgentEmailTemplates.Account.EmailConfirmation,
                    displayName: LocalizableString.Create<OmniAgentResource>($"TextTemplate:{OmniAgentEmailTemplates.Account.EmailConfirmation}"),
                    layout: OmniAgentEmailTemplates.Layout,
                    localizationResource: typeof(OmniAgentResource)
                )
                .WithVirtualFilePath("/Emailing/Templates/Account/EmailConfirmation.cshtml", true)
                .WithRazorEngine()
        );

        context.Add(
            new TemplateDefinition(
                    OmniAgentEmailTemplates.Nodes.Offline,
                    displayName: LocalizableString.Create<OmniAgentResource>($"TextTemplate:{OmniAgentEmailTemplates.Nodes.Offline}"),
                    layout: OmniAgentEmailTemplates.Layout,
                    localizationResource: typeof(OmniAgentResource)
                )
                .WithVirtualFilePath("/Emailing/Templates/Nodes/Offline.cshtml", true)
                .WithRazorEngine()
        );

        context.Add(
            new TemplateDefinition(
                    OmniAgentEmailTemplates.Automations.Paused,
                    displayName: LocalizableString.Create<OmniAgentResource>($"TextTemplate:{OmniAgentEmailTemplates.Automations.Paused}"),
                    layout: OmniAgentEmailTemplates.Layout,
                    localizationResource: typeof(OmniAgentResource)
                )
                .WithVirtualFilePath("/Emailing/Templates/Automations/Paused.cshtml", true)
                .WithRazorEngine()
        );
    }
}