

namespace TUtility;

/// <summary>
/// 字符串忽略大小写的相等比较器。
/// </summary>
public sealed class StringOrdinalIgnoreCaseEqualityComparer : EqualityComparer<string>
{
    /// <summary>默认实例</summary>
    public new static StringOrdinalIgnoreCaseEqualityComparer Default = new StringOrdinalIgnoreCaseEqualityComparer();

    /// <summary>
    /// 判断两个字符串是否相等（忽略大小写）。
    /// </summary>
    /// <param name="x">第一个字符串。</param>
    /// <param name="y">第二个字符串。</param>
    /// <returns>如果相等则为 true；否则为 false。</returns>
    public override bool Equals(string? x, string? y)
    {
        return StringComparer.OrdinalIgnoreCase.Equals(x, y);
    }

    /// <summary>
    /// 获取字符串的哈希码。
    /// </summary>
    /// <param name="obj">字符串。</param>
    /// <returns>哈希码。</returns>
    public override int GetHashCode([DisallowNull] string obj)
    {
        return obj == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
