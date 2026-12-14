using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "expansions")]
[JsonConverter(typeof(TwitterParameterConverter<TweetExpansions>))]
public class TweetExpansionsParameter : TwitterParemeter<TweetExpansions>;