using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "place.fields")]
[JsonConverter(typeof(TwitterParameterConverter<PlaceFields>))]
public class PlaceFieldsParameter : TwitterParemeter<PlaceFields>;