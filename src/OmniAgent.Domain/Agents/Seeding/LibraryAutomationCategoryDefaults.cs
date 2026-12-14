using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents.Seeding;

internal static class LibraryAutomationCategoryDefaults
{
    public const string AutomationSlug = "automation";

    public static IReadOnlyList<(Guid Id, string Slug, string Name, string Icon, string Color, int DisplayOrder)> Items =
    [
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000004"), "automation", "Automation", "smart_toy", "emerald", 0),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000005"), "analytics", "Analytics", "bar_chart", "sky", 1),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000006"), "marketing", "Marketing", "campaign", "amber", 2),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000003"), "content-creation", "Content Creation", "auto_awesome", "violet", 3),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000002"), "customer-support", "Customer Support", "support_agent", "rose", 4),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000001"), "social-media", "Social Media", "share", "cyan", 5),
        (Guid.Parse("ca7e0000-0000-4000-8000-000000000007"), "utility", "Utility", "build", "teal", 6)
    ];

    public static LibraryAutomationCategory Create(
        (Guid Id, string Slug, string Name, string Icon, string Color, int DisplayOrder) item) =>
        new(item.Id)
        {
            Slug = item.Slug,
            Name = item.Name,
            Icon = item.Icon,
            Color = item.Color,
            DisplayOrder = item.DisplayOrder,
            IsActive = true
        };

    public static LibraryAutomationCategory CreateAutomationCategory() =>
        Create(Items.First(x => x.Slug == AutomationSlug));
}