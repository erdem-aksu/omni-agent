using System.Linq;
using Shouldly;
using Xunit;

namespace OmniAgent.SemanticKernel;

public class ThinkTagStreamFilterTests
{
    private static string Run(params string[] chunks)
    {
        var filter = new ThinkTagStreamFilter();

        return string.Concat(chunks.Select(filter.Push)) + filter.Flush();
    }

    [Fact]
    public void Plain_text_passes_through() =>
        Run("Hello ", "world").ShouldBe("Hello world");

    [Fact]
    public void Removes_block_in_one_chunk() =>
        Run("a<think>secret</think>b").ShouldBe("ab");

    [Fact]
    public void Removes_block_split_across_chunks() =>
        Run("a<thi", "nk>sec", "ret</th", "ink>b").ShouldBe("ab");

    [Fact]
    public void Keeps_unrelated_angle_brackets() =>
        Run("1 < 2 and <b>bold</b>").ShouldBe("1 < 2 and <b>bold</b>");

    [Fact]
    public void Drops_unterminated_block() =>
        Run("a<reasoning>never ends").ShouldBe("a");

    [Fact]
    public void Flushes_trailing_partial_tag_as_text() =>
        Run("a <thi").ShouldBe("a <thi");
}