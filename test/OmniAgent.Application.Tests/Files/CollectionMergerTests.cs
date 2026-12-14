using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Data;
using Shouldly;
using Xunit;

namespace OmniAgent.Files;

public class CollectionMergerTests
{
    private sealed class ItemDto
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
    }

    private sealed class Item
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public void Should_Update_Matched_Items_In_Place_Add_New_And_Remove_Orphans()
    {
        var existingId = Guid.NewGuid();
        var orphanId = Guid.NewGuid();
        var matched = new Item { Id = existingId, Name = "old" };
        var existing = new List<Item>
        {
            matched,
            new Item { Id = orphanId, Name = "orphan" }
        };
        var incoming = new List<ItemDto>
        {
            new() { Id = existingId, Name = "updated" },
            new() { Id = Guid.Empty, Name = "brand-new" }
        };

        CollectionMerger.MergeByKey(
            existing,
            incoming,
            x => x.Id,
            x => x.Id,
            (source, destination) => destination.Name = source.Name,
            source => new Item { Id = source.Id, Name = source.Name }
        );

        existing.Count.ShouldBe(2);
        ReferenceEquals(existing[0], matched).ShouldBe(true);
        matched.Name.ShouldBe("updated");
        existing.ShouldNotContain(x => x.Id == orphanId);
        existing.Any(x => x.Name == "brand-new").ShouldBe(true);
    }

    [Fact]
    public void Should_Add_Multiple_Items_With_Empty_Keys()
    {
        var existing = new List<Item>();

        CollectionMerger.MergeByKey(
            existing,
            [new ItemDto { Name = "a" }, new ItemDto { Name = "b" }],
            x => x.Id,
            x => x.Id,
            (source, destination) => destination.Name = source.Name,
            source => new Item { Id = source.Id, Name = source.Name }
        );

        existing.Count.ShouldBe(2);
    }

    [Fact]
    public void Should_Leave_Existing_Untouched_When_Incoming_Is_Null()
    {
        var existing = new List<Item> { new() { Id = Guid.NewGuid(), Name = "keep" } };

        CollectionMerger.MergeByKey<ItemDto, Item>(
            existing,
            null,
            x => x.Id,
            x => x.Id,
            (source, destination) => destination.Name = source.Name,
            source => new Item { Id = source.Id, Name = source.Name }
        );

        existing.Count.ShouldBe(1);
        existing[0].Name.ShouldBe("keep");
    }
}