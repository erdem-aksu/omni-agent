using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OmniAgent.Settings;
using OmniAgent.Validation;
using FluentValidation;
using FluentValidation.Results;
using Humanizer;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;
using Volo.Abp.Threading;

namespace OmniAgent.Files;

public class ImageSaveDtoValidator : FluentValidatorBase<ImageSaveDto>
{
    public ImageSaveDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Name)
            .NotEmpty()
            .Must(
                (_, v, context) =>
                {
                    var extension = Path.GetExtension(v);

                    if (string.IsNullOrEmpty(extension))
                    {
                        return false;
                    }

                    var imageSettings = (Dictionary<string, string>) context.RootContextData["ImageSettings"];
                    var allowedExtensions = imageSettings[OmniAgentSettings.File.ImageAllowedExtensions].Split(';');

                    return allowedExtensions.Any(x => x.EnsureStartsWith('.').Equals(extension, StringComparison.OrdinalIgnoreCase));
                }
            )
            .WithName(L["Image"])
            .WithMessage(L["Validation:InvalidFileExtension"]);

        RuleFor(x => x.Content)
            .NotEmpty()
            .Custom(
                (v, context) =>
                {
                    var imageSettings = (Dictionary<string, string>) context.RootContextData["ImageSettings"];

                    var maxFileSize = int.Parse(imageSettings[OmniAgentSettings.File.ImageMaxFileSize]) * 1024 * 1024;

                    if (v.Length > maxFileSize)
                    {
                        context.AddFailure(L["FileLengthExceeded", maxFileSize.Bytes().Humanize()]);
                        return;
                    }

                    var allowedExtensions = imageSettings[OmniAgentSettings.File.ImageAllowedExtensions].Split(';');
                    var maxImageWidth = int.Parse(imageSettings[OmniAgentSettings.File.ImageMaxWidth]);
                    var maxImageHeight = int.Parse(imageSettings[OmniAgentSettings.File.ImageMaxHeight]);

                    try
                    {
                        if (!ImageHeaderParser.TryGetImageInfo(v, out var extensions, out var imageWidth, out var imageHeight))
                        {
                            context.AddFailure(L["Validation:InvalidImage"]);
                            return;
                        }

                        if (!extensions.Any(x => allowedExtensions.Any(y => y.RemovePreFix(".").Equals(x, StringComparison.OrdinalIgnoreCase))))
                        {
                            context.AddFailure(L["Validation:InvalidFileExtension"]);
                            return;
                        }

                        if (imageWidth > maxImageWidth || imageHeight > maxImageHeight)
                        {
                            context.AddFailure(L["Validation:ImageInvalidDimension", maxImageWidth, maxImageHeight]);
                        }
                    }
                    catch
                    {
                        context.AddFailure(L["Validation:InvalidImage"]);
                    }
                }
            );
    }

    protected override bool PreValidate(ValidationContext<ImageSaveDto> context, ValidationResult result)
    {
        var settingProvider = LazyServiceProvider.LazyGetRequiredService<ISettingProvider>();
        var imageSettings = AsyncHelper.RunSync(
                () => settingProvider.GetAllAsync(
                    [
                        OmniAgentSettings.File.ImageMaxFileSize,
                        OmniAgentSettings.File.ImageMaxWidth,
                        OmniAgentSettings.File.ImageMaxHeight,
                        OmniAgentSettings.File.ImageAllowedExtensions
                    ]
                )
            )
            .ToDictionary(x => x.Name, x => x.Value);

        context.RootContextData["ImageSettings"] = imageSettings;

        return base.PreValidate(context, result);
    }
}