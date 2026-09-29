

using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>
/// Bcd格式化值
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BcdFormatEnum>))]
public enum BcdFormatEnum
{
    /// <inheritdoc/>
    C8421 = 1,

    /// <inheritdoc/>
    C5421 = 2,

    /// <inheritdoc/>
    C2421 = 3,

    /// <inheritdoc/>
    C3 = 4,

    /// <inheritdoc/>
    Gray = 5,
}
