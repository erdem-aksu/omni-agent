using System.Runtime.Serialization;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter.Models.Parameters;

[DataContract(Name = "expansions")]
public class ListExpansionsParameter : TwitterParemeter<ListExpansions>;