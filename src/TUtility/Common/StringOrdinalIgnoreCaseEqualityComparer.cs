//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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
        return x?.Equals(y, StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// 获取字符串的哈希码。
    /// </summary>
    /// <param name="obj">字符串。</param>
    /// <returns>哈希码。</returns>
    public override int GetHashCode([DisallowNull] string obj)
    {
        return obj?.ToUpper().GetHashCode() ?? 0;
    }
}