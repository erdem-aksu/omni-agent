using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class FullTextEntities
{
    public List<AnnotationEntity>? Annotations { get; set; }

    public List<CashtagEntity>? Cashtags { get; set; }

    public List<HashtagEntity>? Hashtags { get; set; }

    public List<MentionEntity>? Mentions { get; set; }

    public List<UrlEntity>? Urls { get; set; }
}