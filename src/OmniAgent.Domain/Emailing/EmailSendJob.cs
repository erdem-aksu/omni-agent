using System.Globalization;
using System.IO;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Newtonsoft.Json.Linq;
using OmniAgent.Helpers;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.Localization;
using Volo.Abp.Settings;
using Volo.Abp.TextTemplating;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace OmniAgent.Emailing;

public class EmailSendJob : IEmailSendJob, ITransientDependency
{
    private readonly ICancellationTokenProvider _cancellationTokenProvider;
    private readonly IEmailSender _emailSender;
    private readonly ITemplateDefinitionManager _templateDefinitionManager;
    private readonly ITemplateRenderer _templateRenderer;
    private readonly HtmlHelper _htmlHelper;
    private readonly ISettingProvider _settingProvider;
    private readonly IStringLocalizerFactory _stringLocalizerFactory;

    public EmailSendJob(
        ICancellationTokenProvider cancellationTokenProvider,
        IEmailSender emailSender,
        ITemplateDefinitionManager templateDefinitionManager,
        ITemplateRenderer templateRenderer,
        HtmlHelper htmlHelper,
        ISettingProvider settingProvider,
        IStringLocalizerFactory stringLocalizerFactory)
    {
        _cancellationTokenProvider = cancellationTokenProvider;
        _emailSender = emailSender;
        _templateDefinitionManager = templateDefinitionManager;
        _templateRenderer = templateRenderer;
        _htmlHelper = htmlHelper;
        _settingProvider = settingProvider;
        _stringLocalizerFactory = stringLocalizerFactory;
    }

    [UnitOfWork]
    public async Task ExecuteAsync(EmailSendJobArgs args)
    {
        _cancellationTokenProvider.Token.ThrowIfCancellationRequested();

        var culture = args.Culture ?? await _settingProvider.GetOrNullAsync(OmniAgentSettings.Localization.DefaultLanguage);
        using var cultureChange = CultureHelper.Use(culture ?? CultureInfo.CurrentCulture.Name);

        var templateDefinition = await _templateDefinitionManager.GetAsync(args.TemplateName);

        var model = args is { Model: JToken jToken, ModelType: not null } ? jToken.ToObject(args.ModelType) : args.Model;
        var body = await _templateRenderer.RenderAsync(templateDefinition.Name, model, culture);

        body = _htmlHelper.ModifyHtmlContentImages(body);

        var mailMessage = new MailMessage
        {
            Subject = args.Subject ?? templateDefinition.GetLocalizedDisplayName(_stringLocalizerFactory, "TextTemplate:"),
            Body = body,
            IsBodyHtml = true,
            To = { new MailAddress(args.ToAddress, args.ToName) }
        };

        if (args.FromAddress != null)
        {
            mailMessage.From = new MailAddress(args.FromAddress, args.FromName);
        }

        if (args.ReplyToAddress != null)
        {
            mailMessage.ReplyToList.Add(new MailAddress(args.ReplyToAddress, args.ReplyToName));
        }

        if (args.Bcc != null)
        {
            foreach (var bcc in args.Bcc)
            {
                if (!string.IsNullOrWhiteSpace(bcc))
                {
                    mailMessage.Bcc.Add(bcc.Trim());
                }
            }
        }

        if (args.Cc != null)
        {
            foreach (var cc in args.Cc)
            {
                if (!string.IsNullOrWhiteSpace(cc))
                {
                    mailMessage.CC.Add(cc.Trim());
                }
            }
        }

        if (args.Attachments != null)
        {
            foreach (var (fileName, file) in args.Attachments)
            {
                var attachmentStream = new MemoryStream(file);
                attachmentStream.Seek(0L, SeekOrigin.Begin);
                mailMessage.Attachments.Add(new Attachment(attachmentStream, fileName));
            }
        }

        if (args.Headers != null)
        {
            foreach (var header in args.Headers)
            {
                mailMessage.Headers.Add(header.Key, header.Value);
            }
        }

        await _emailSender.SendAsync(mailMessage);
    }
}