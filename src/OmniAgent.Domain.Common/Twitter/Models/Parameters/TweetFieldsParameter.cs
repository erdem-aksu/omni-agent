using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "tweet.fields")]
[JsonConverter(typeof(TwitterParameterConverter<TweetFields>))]
public class TweetFieldsParameter : TwitterParemeter<TweetFields>;