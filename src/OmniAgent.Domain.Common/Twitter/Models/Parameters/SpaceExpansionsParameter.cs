using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "expansions")]
[JsonConverter(typeof(TwitterParameterConverter<SpaceExpansions>))]
public class SpaceExpansionsParameter : TwitterParemeter<SpaceExpansions>;