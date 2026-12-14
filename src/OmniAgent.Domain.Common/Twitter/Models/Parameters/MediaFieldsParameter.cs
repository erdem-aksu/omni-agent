using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "media.fields")]
[JsonConverter(typeof(TwitterParameterConverter<MediaFields>))]
public class MediaFieldsParameter : TwitterParemeter<MediaFields>;