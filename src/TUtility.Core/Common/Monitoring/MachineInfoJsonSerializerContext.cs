using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>系统查询使用独立源生成契约，支持裁剪与本机编译且不依赖宿主序列化配置。</summary>
[JsonSerializable(typeof(SystemHealthSnapshot))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class MachineInfoJsonSerializerContext : JsonSerializerContext
{
}
