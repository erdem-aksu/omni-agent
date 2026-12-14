using System;
using Shouldly;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace OmniAgent.Helpers;

public class DocumentProcessingHelperTests
{
    [Fact]
    public void Should_Extract_Text_From_All_Pdf_Pages_In_Order()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        var firstPage = builder.AddPage(PageSize.A4);
        firstPage.AddText("First line", 12, new PdfPoint(50, 700), font);
        firstPage.AddText("Second line", 12, new PdfPoint(50, 680), font);

        var secondPage = builder.AddPage(PageSize.A4);
        secondPage.AddText("Third line", 12, new PdfPoint(50, 700), font);

        var text = DocumentProcessingHelper.ExtractTextFromFile(builder.Build(), "application/pdf");

        text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .ShouldBe(["First line", "Second line", "Third line"]);
    }
}