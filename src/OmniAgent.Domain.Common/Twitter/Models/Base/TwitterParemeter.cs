using System;
using System.Collections.Generic;

namespace OmniAgent.Twitter.Models.Base;

public abstract class TwitterParemeter<TEnum> : List<TEnum> where TEnum : Enum;