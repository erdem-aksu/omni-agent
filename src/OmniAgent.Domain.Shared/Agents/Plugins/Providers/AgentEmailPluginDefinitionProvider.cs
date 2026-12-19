using System.Net.Mail;
using FluentValidation;
using OmniAgent.Localization;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentEmailPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Email",
                DisplayName = LS("Plugin.Email"),
                Description = LS("Plugin.EmailDescription"),
                Icon = "mail",
                DisplayOrder = 5,
                PluginType = typeof(IAgentEmailPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ImapHost",
                        DisplayName = LS("Plugin.Email.ImapHost"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        Description = LS("Plugin.Email.ImapHostDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "ImapPort",
                        DisplayName = LS("Plugin.Email.ImapPort"),
                        ValueType = typeof(int),
                        DefaultValue = 993,
                        Description = LS("Plugin.Email.ImapPortDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(1, 65535)
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "SmtpHost",
                        DisplayName = LS("Plugin.Email.SmtpHost"),
                        ValueType = typeof(string),
                        Description = LS("Plugin.Email.SmtpHostDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "SmtpPort",
                        DisplayName = LS("Plugin.Email.SmtpPort"),
                        ValueType = typeof(int),
                        DefaultValue = 587,
                        Description = LS("Plugin.Email.SmtpPortDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(1, 65535)
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "Username",
                        DisplayName = LS("Plugin.Email.Username"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        Description = LS("Plugin.Email.UsernameDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "Password",
                        DisplayName = LS("Password"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Email.PasswordDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "FromAddress",
                        DisplayName = LS("Plugin.Email.FromAddress"),
                        ValueType = typeof(string),
                        Description = LS("Plugin.Email.FromAddressDescription")
                    }.SetValidation<string>(
                        (_, rule, l) => rule.Must(value => string.IsNullOrWhiteSpace(value) || MailAddress.TryCreate(value, out MailAddress? _))
                            .WithMessage(LS("Validation:InvalidValue").Localize(l, LS("Plugin.Email.FromAddress").Localize(l)))
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "Folder",
                        DisplayName = LS("Plugin.Email.Folder"),
                        ValueType = typeof(string),
                        DefaultValue = "INBOX",
                        Description = LS("Plugin.Email.FolderDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "UnreadOnly",
                        DisplayName = LS("Plugin.Email.UnreadOnly"),
                        ValueType = typeof(bool),
                        DefaultValue = true,
                        Description = LS("Plugin.Email.UnreadOnlyDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "PollIntervalSeconds",
                        DisplayName = LS("Plugin.Email.PollIntervalSeconds"),
                        ValueType = typeof(int),
                        DefaultValue = 60,
                        Description = LS("Plugin.Email.PollIntervalSecondsDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(30, 3600)
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "MaxBodyLength",
                        DisplayName = LS("MaxLength"),
                        ValueType = typeof(int),
                        DefaultValue = 4000,
                        Description = LS("Plugin.Email.MaxBodyLengthDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(500, 50000)
                    )
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "EmailReceived",
                        DisplayName = LS("Plugin.Email.EmailReceived"),
                        Description = LS("Plugin.Email.EmailReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.Uid",
                            "EventData.Folder",
                            "EventData.MessageId",
                            "EventData.FromAddress",
                            "EventData.FromName",
                            "EventData.To",
                            "EventData.Subject",
                            "EventData.Date",
                            "EventData.BodyText",
                            "EventData.InReplyTo",
                            "EventData.AttachmentCount",
                            "EventData.AttachmentNames"
                        ]
                    }
                ]
            }
        );
    }
}