using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace OmniAgent.Helpers;

public static class DocumentProcessingHelper
{
    public static string ExtractTextFromFile(byte[] fileContent, string fileType)
    {
        return fileType.ToLower(System.Globalization.CultureInfo.InvariantCulture) switch
        {
            "application/pdf" => ExtractTextFromPdf(fileContent),
            "text/plain" => Encoding.UTF8.GetString(fileContent),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ExtractTextFromDocx(fileContent),
            _ => throw new ArgumentException($"Unsupported file type: {fileType}")
        };
    }

    private static string ExtractTextFromPdf(byte[] pdfBytes)
    {
        using var pdfDocument = PdfDocument.Open(pdfBytes);

        var text = new StringBuilder();

        foreach (var page in pdfDocument.GetPages())
        {
            text.AppendLine(ContentOrderTextExtractor.GetText(page));
        }

        return text.ToString();
    }

    private static string ExtractTextFromDocx(byte[] docxBytes)
    {
        using var memoryStream = new MemoryStream(docxBytes);
        using var wordDocument = WordprocessingDocument.Open(memoryStream, false);

        var body = wordDocument.MainDocumentPart?.Document.Body;
        if (body == null)
        {
            return string.Empty;
        }

        var text = new StringBuilder();
        foreach (var paragraph in body.Descendants<Paragraph>())
        {
            text.AppendLine(paragraph.InnerText);
        }

        return text.ToString();
    }

    public static List<string> ChunkText(string text, int targetChunkSize = 500, int maxChunkSize = 1000)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var paragraphs = text.Split(["\r\n\r\n", "\n\n", "\r\r"], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        var chunks = new List<string>();
        var currentChunk = new StringBuilder();
        var currentSize = 0;

        for (int i = 0; i < paragraphs.Count; i++)
        {
            var paragraph = paragraphs[i];
            var paragraphSize = paragraph.Length;

            if (paragraphSize > maxChunkSize)
            {
                if (currentSize > 0)
                {
                    chunks.Add(currentChunk.ToString().Trim());
                    currentChunk.Clear();
                    currentSize = 0;
                }

                var sentences = paragraph.Split([". ", "! ", "? "], StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim() + (s.EndsWith('.') || s.EndsWith('!') || s.EndsWith('?') ? "" : "."))
                    .ToList();

                var sentenceChunk = new StringBuilder();
                var sentenceSize = 0;

                foreach (var sentence in sentences)
                {
                    var sentenceLength = sentence.Length;

                    if (sentenceSize + sentenceLength > maxChunkSize && sentenceSize > 0)
                    {
                        chunks.Add(sentenceChunk.ToString().Trim());
                        sentenceChunk.Clear();
                        sentenceSize = 0;
                    }

                    sentenceChunk.Append(sentence).Append(' ');
                    sentenceSize += sentenceLength + 1;
                }

                if (sentenceChunk.Length > 0)
                {
                    chunks.Add(sentenceChunk.ToString().Trim());
                }

                continue;
            }

            if (currentSize + paragraphSize > maxChunkSize && currentSize > 0)
            {
                chunks.Add(currentChunk.ToString().Trim());
                currentChunk.Clear();
                currentSize = 0;
            }

            currentChunk.AppendLine(paragraph);
            currentChunk.AppendLine();
            currentSize += paragraphSize + 2;

            var isLastParagraph = i == paragraphs.Count - 1;
            var nextParagraphWouldExceedMax = !isLastParagraph && currentSize + paragraphs[i + 1].Length > maxChunkSize;

            if (currentSize >= targetChunkSize && (isLastParagraph || nextParagraphWouldExceedMax))
            {
                chunks.Add(currentChunk.ToString().Trim());
                currentChunk.Clear();
                currentSize = 0;
            }
        }

        if (currentChunk.Length > 0)
        {
            chunks.Add(currentChunk.ToString().Trim());
        }

        return chunks;
    }
}