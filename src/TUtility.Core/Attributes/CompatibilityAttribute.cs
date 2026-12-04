namespace TUtility;

/// <summary>声明类型或成员兼容的目标及使用条件，供宿主展示和文档读取，不执行能力检测。</summary>
[AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
public sealed class CompatibilityAttribute : Attribute
{
    /// <summary>以中英文静态文本声明一组兼容对象和使用条件，多组资料可重复标注。</summary>
    public CompatibilityAttribute(string targets, string targetsEn, string requirements, string requirementsEn)
    {
        Targets = targets;
        TargetsEn = targetsEn;
        Requirements = requirements;
        RequirementsEn = requirementsEn;
    }

    /// <summary>中文兼容对象，例如设备型号、软件版本或实现系列。</summary>
    public string Targets { get; }

    /// <summary>英文兼容对象。</summary>
    public string TargetsEn { get; }

    /// <summary>中文使用条件或接入限制。</summary>
    public string Requirements { get; }

    /// <summary>英文使用条件或接入限制。</summary>
    public string RequirementsEn { get; }
}
