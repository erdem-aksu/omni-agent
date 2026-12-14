using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "trend.fields")]
[JsonConverter(typeof(TwitterParameterConverter<TrendFields>))]
public class TrendFieldsParameter : TwitterParemeter<TrendFields>;