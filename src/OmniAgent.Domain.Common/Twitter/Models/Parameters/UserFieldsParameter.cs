using System.Runtime.Serialization;
using Newtonsoft.Json;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "user.fields")]
[JsonConverter(typeof(TwitterParameterConverter<UserFields>))]
public class UserFieldsParameter : TwitterParemeter<UserFields>;