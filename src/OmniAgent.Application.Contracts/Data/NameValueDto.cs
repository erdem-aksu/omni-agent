using System;

namespace OmniAgent.Data;

[Serializable]
public class NameValueDto : NameValueDto<string>
{
    public NameValueDto()
    {
    }

    public NameValueDto(string name, string value) : base(name, value)
    {
    }
}

[Serializable]
public class NameValueDto<T> : NameValueDto<string, T>
{
    public NameValueDto()
    {
    }

    public NameValueDto(string name, T value)
        : base(name, value)
    {
    }
}

[Serializable]
public class NameValueDto<T1, T2>
{
    public T1 Name { get; set; } = default!;

    public T2 Value { get; set; } = default!;

    public NameValueDto()
    {
    }

    public NameValueDto(T1 name, T2 value)
    {
        Name = name;
        Value = value;
    }
}