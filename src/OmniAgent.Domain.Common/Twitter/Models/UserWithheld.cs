using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class UserWithheld
{
    public List<string> CountryCodes { get; set; } = [];

    public string Scope { get; set; } = "user";
}