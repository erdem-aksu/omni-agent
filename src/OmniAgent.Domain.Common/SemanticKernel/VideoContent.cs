using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel;

[Experimental("SKEXP0001")]
public class VideoContent : BinaryContent
{
    [JsonConstructor]
    public VideoContent()
    {
    }

    public VideoContent(Uri uri)
        : base(uri)
    {
    }

    public VideoContent(string dataUri)
        : base(dataUri)
    {
    }

    public VideoContent(ReadOnlyMemory<byte> data, string? mimeType)
        : base(data, mimeType)
    {
    }
}