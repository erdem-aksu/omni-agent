using System.Diagnostics.CodeAnalysis;
using HtmlAgilityPack;
using OmniAgent.BlobStoring;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Helpers;

public class HtmlHelper : IScopedDependency
{
    private readonly IFileUrlProvider _fileUrlProvider;

    public HtmlHelper(IFileUrlProvider fileUrlProvider)
    {
        _fileUrlProvider = fileUrlProvider;
    }

    [return: NotNullIfNotNull("content")]
    public string? ModifyHtmlContentImages(string? content, bool isWrite = false)
    {
        if (string.IsNullOrEmpty(content))
        {
            return content;
        }

        var htmlDocument = new HtmlDocument
        {
            OptionEmptyCollection = true
        };
        htmlDocument.LoadHtml(content);

        var images = htmlDocument.DocumentNode.SelectNodes("//img");
        var fileUrl = _fileUrlProvider.GetPublicUrl();

        if (images == null)
        {
            return htmlDocument.DocumentNode.OuterHtml;
        }

        foreach (var image in images)
        {
            var src = image.GetAttributeValue("src", "");
            if (string.IsNullOrEmpty(src) || (!isWrite && src.StartsWith("http")) || (isWrite && (string.IsNullOrEmpty(fileUrl) || !src.StartsWith(fileUrl))))
            {
                continue;
            }

            image.SetAttributeValue("src", isWrite ? src.Replace(fileUrl ?? "", "") : _fileUrlProvider.GetFileUrl(src));
        }

        return htmlDocument.DocumentNode.OuterHtml;
    }
}