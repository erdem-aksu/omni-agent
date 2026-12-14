using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "poll.fields")]
[JsonConverter(typeof(TwitterParameterConverter<PollFields>))]
public class PollFieldsParameter : TwitterParemeter<PollFields>;