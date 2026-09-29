

using System.ComponentModel.DataAnnotations;

namespace TUtility;

/// <summary>
/// 最小值校验
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class MinValueAttribute : ValidationAttribute
{
    /// <summary>
    /// 最小值
    /// </summary>
    /// <param name="value"></param>
    public MinValueAttribute(UInt64 value)
    {
        MinValue = value;
    }
    /// <summary>
    /// 最小值
    /// </summary>
    public UInt64 MinValue { get; }

    /// <summary>
    /// 最小值校验
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return false;
        }

        var input = value.ToDecimal();
        return input >= MinValue;
    }
}
