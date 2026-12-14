using System;

namespace OmniAgent;

[Serializable]
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Method)]
public class RemoteServiceAttribute : Volo.Abp.RemoteServiceAttribute
{
    private string[] _allowedNames = [];

    public new string Name
    {
        get => base.Name;
        set
        {
            base.Name = value;
            AllowedNames = [value];
        }
    }

    public string[] AllowedNames
    {
        get => _allowedNames;
        set
        {
            _allowedNames = value;
            base.Name = value.Length > 0 ? value[0] : null!;
        }
    }
}