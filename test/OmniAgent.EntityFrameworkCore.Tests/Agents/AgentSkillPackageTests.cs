using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentSkillPackageTests
{
    private const string SkillMarkdown = "---\nname: pdf-tools\ndescription: Works with PDF files.\nlicense: MIT\nmetadata:\n  version: \"1.0\"\n---\n\nSee references/a.md.";

    [Fact]
    public void Archive_Should_Read_Skills_And_Keep_Unknown_Frontmatter()
    {
        var packages = Read(("repo/pdf/SKILL.md", SkillMarkdown), ("repo/pdf/references/a.md", "text"), ("repo/README.md", "no"));

        var package = packages.ShouldHaveSingleItem();
        package.Error.ShouldBeNull();
        package.Name.ShouldBe("pdf-tools");
        package.ExtraFrontmatter.ShouldBe("license: MIT\nmetadata:\n  version: \"1.0\"");
        package.Instructions.ShouldBe("See references/a.md.");
        package.Files.ShouldHaveSingleItem().Path.ShouldBe("references/a.md");
    }

    [Fact]
    public void Exported_Archive_Should_Read_Back()
    {
        var zip = AgentSkillArchive.Write(
            new AgentSkillDto
            {
                Name = "My Skill",
                Description = "Says \"hi\": a test\nsecond line",
                ExtraFrontmatter = "license: MIT",
                Instructions = "Body",
                Files = [new AgentSkillFileDto { Path = "scripts/run.sh", Content = "echo" }]
            }
        );

        var package = AgentSkillArchive.Read(new MemoryStream(zip), new AgentSkillArchive.Options(10)).ShouldHaveSingleItem();

        package.Name.ShouldBe("my-skill");
        package.Description.ShouldBe("Says \"hi\": a test\nsecond line");
        package.ExtraFrontmatter.ShouldBe("license: MIT");
        package.Instructions.ShouldBe("Body");
        package.Files.ShouldHaveSingleItem().Content.ShouldBe("echo");
    }

    [Theory]
    [InlineData("../evil.md")]
    [InlineData("skill/../../evil.md")]
    [InlineData("/etc/evil.md")]
    [InlineData("C:/evil.md")]
    [InlineData("skill\\..\\evil.md")]
    public void Archive_With_Unsafe_Path_Should_Be_Rejected(string path) =>
        Should.Throw<AgentSkillArchiveException>(() => Read(("skill/SKILL.md", SkillMarkdown), (path, "x")));

    [Fact]
    public void Binary_And_Oversized_Files_Should_Be_Rejected()
    {
        Read(("SKILL.md", SkillMarkdown), ("a.bin", "a\0b")).ShouldHaveSingleItem().Error.ShouldBe("AgentSkillBinaryContent");

        // Compresses to almost nothing, so only the decompressed size can stop it.
        var bomb = new string('a', AgentSkillLimits.MaxFileLength + 1);
        var package = Read(("SKILL.md", SkillMarkdown), ("big.txt", bomb)).ShouldHaveSingleItem();

        package.Error.ShouldBe("AgentSkillTooLarge");
        package.Files.ShouldBeEmpty();
    }

    [Fact]
    public void Too_Many_Entries_Should_Be_Rejected() =>
        Should.Throw<AgentSkillArchiveException>(
            () => AgentSkillArchive.Read(
                Zip(("SKILL.md", SkillMarkdown), ("a", "x"), ("b", "x")),
                new AgentSkillArchive.Options(2)
            )
        );

    [Theory]
    [InlineData("name: a\ndescription: b\nx: &a [1]\ny: *a")]
    [InlineData("{name: a, description: b}")]
    [InlineData("name: a\ndescription: b\nx: [[[[[[[[[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]]]]]]]]]")]
    public void Hostile_Frontmatter_Should_Be_Rejected(string yaml) =>
        AgentSkillMarkdown.TryParseFrontmatter(yaml, out _).ShouldBeFalse();

    [Theory]
    [InlineData("http://github.com/a/b")]
    [InlineData("https://github.com.evil.test/a/b")]
    [InlineData("https://user@github.com/a/b")]
    [InlineData("https://github.com:8443/a/b")]
    [InlineData("https://127.0.0.1/a/b")]
    [InlineData("https://github.com/a")]
    [InlineData("https://github.com/a/b/tree/main/%2e%2e%2f")]
    public void Non_GitHub_Url_Should_Be_Rejected(string url) => AgentSkillGitHubSource.Parse(url).ShouldBeNull();

    [Fact]
    public void GitHub_Folder_Url_Should_Be_Parsed()
    {
        var location = AgentSkillGitHubSource.Parse("https://github.com/owner/repo/tree/main/skills/pdf")!;

        location.Folder.ShouldBe("skills/pdf");
        location.ArchiveUri.ToString().ShouldBe("https://codeload.github.com/owner/repo/zip/main");
    }

    [Theory]
    [InlineData("https://evil.test/x.zip")]
    [InlineData("http://codeload.github.com/x.zip")]
    [InlineData("https://169.254.169.254/latest")]
    public async Task Redirect_Away_From_GitHub_Should_Not_Be_Followed(string target)
    {
        var handler = new RedirectHandler(target);
        var source = new AgentSkillGitHubSource(new SingleClientFactory(handler));

        await Should.ThrowAsync<AgentSkillArchiveException>(
            () => source.DownloadAsync(AgentSkillGitHubSource.Parse("https://github.com/owner/repo")!)
        );

        handler.Requests.ShouldHaveSingleItem().Host.ShouldBe("codeload.github.com");
    }

    private static List<AgentSkillPackageDto> Read(params (string Path, string Content)[] entries) =>
        AgentSkillArchive.Read(Zip(entries), new AgentSkillArchive.Options(AgentSkillLimits.MaxZipEntries));

    private static MemoryStream Zip(params (string Path, string Content)[] entries)
    {
        var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (path, content) in entries)
            {
                using var writer = archive.CreateEntry(path).Open();
                writer.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        stream.Position = 0;

        return stream;
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    private sealed class RedirectHandler(string target) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);

            var response = new HttpResponseMessage(HttpStatusCode.Found);
            response.Headers.Location = new Uri(target);

            return Task.FromResult(response);
        }
    }
}