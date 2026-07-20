//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace TUtility.Extension;

/// <summary>
/// 条件类型枚举。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ConditionalType>))]
public enum ConditionalType
{
    /// <summary>等于</summary>
    Equal = 0,
    /// <summary>模糊匹配</summary>
    Like = 1,
    /// <summary>大于</summary>
    GreaterThan = 2,
    /// <summary>大于等于</summary>
    GreaterThanOrEqual = 3,
    /// <summary>小于</summary>
    LessThan = 4,
    /// <summary>小于等于</summary>
    LessThanOrEqual = 5,
    /// <summary>包含</summary>
    In = 6,
    /// <summary>不包含</summary>
    NotIn = 7,
    /// <summary>左模糊</summary>
    LikeLeft = 8,
    /// <summary>右模糊</summary>
    LikeRight = 9,
    /// <summary>不等于</summary>
    NoEqual = 10,
    /// <summary>为空或空</summary>
    IsNullOrEmpty = 11,
    /// <summary>不为</summary>
    IsNot = 12,
    /// <summary>不模糊</summary>
    NoLike = 13,
    /// <summary>等于空</summary>
    EqualNull = 14,
    /// <summary>包含模糊</summary>
    InLike = 15,
    /// <summary>范围</summary>
    Range = 16,
    /// <summary>日期范围</summary>
    RangeDate = 17,
    /// <summary>自定义</summary>
    Custom = 255,
}