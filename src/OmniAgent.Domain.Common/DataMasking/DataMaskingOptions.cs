using System.Collections.Generic;

namespace OmniAgent.DataMasking;

public class DataMaskingOptions
{
    public const string SectionName = "DataMasking";

    public bool Enabled { get; set; }

    // Empty means the default categories. Email is opt-in because automations often need the address.
    public List<string> Categories { get; set; } = [];
}