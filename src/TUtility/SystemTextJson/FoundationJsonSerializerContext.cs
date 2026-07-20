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

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

/// <summary>
/// 基础 JSON 序列化上下文。
/// <para>提供常用类型的 JSON 序列化支持，包括基本类型、数组、列表、集合和字典等。</para>
/// </summary>
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(ushort))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(ulong))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(DateTime))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(TimeSpan))]
[JsonSerializable(typeof(Guid))]

/* Array */
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(bool[]))]
[JsonSerializable(typeof(byte[]))]
[JsonSerializable(typeof(short[]))]
[JsonSerializable(typeof(ushort[]))]
[JsonSerializable(typeof(int[]))]
[JsonSerializable(typeof(uint[]))]
[JsonSerializable(typeof(long[]))]
[JsonSerializable(typeof(ulong[]))]
[JsonSerializable(typeof(float[]))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(decimal[]))]
[JsonSerializable(typeof(DateTime[]))]
[JsonSerializable(typeof(DateTimeOffset[]))]
[JsonSerializable(typeof(TimeSpan[]))]
[JsonSerializable(typeof(Guid[]))]

/* List */
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(List<bool>))]
[JsonSerializable(typeof(List<byte>))]
[JsonSerializable(typeof(List<short>))]
[JsonSerializable(typeof(List<ushort>))]
[JsonSerializable(typeof(List<int>))]
[JsonSerializable(typeof(List<uint>))]
[JsonSerializable(typeof(List<long>))]
[JsonSerializable(typeof(List<ulong>))]
[JsonSerializable(typeof(List<float>))]
[JsonSerializable(typeof(List<double>))]
[JsonSerializable(typeof(List<decimal>))]
[JsonSerializable(typeof(List<DateTime>))]
[JsonSerializable(typeof(List<DateTimeOffset>))]
[JsonSerializable(typeof(List<TimeSpan>))]
[JsonSerializable(typeof(List<Guid>))]

/* HashSet */
[JsonSerializable(typeof(HashSet<string>))]
[JsonSerializable(typeof(HashSet<bool>))]
[JsonSerializable(typeof(HashSet<byte>))]
[JsonSerializable(typeof(HashSet<short>))]
[JsonSerializable(typeof(HashSet<ushort>))]
[JsonSerializable(typeof(HashSet<int>))]
[JsonSerializable(typeof(HashSet<uint>))]
[JsonSerializable(typeof(HashSet<long>))]
[JsonSerializable(typeof(HashSet<ulong>))]
[JsonSerializable(typeof(HashSet<float>))]
[JsonSerializable(typeof(HashSet<double>))]
[JsonSerializable(typeof(HashSet<decimal>))]
[JsonSerializable(typeof(HashSet<DateTime>))]
[JsonSerializable(typeof(HashSet<DateTimeOffset>))]
[JsonSerializable(typeof(HashSet<TimeSpan>))]
[JsonSerializable(typeof(HashSet<Guid>))]

/* 常见字典 */
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, int>))]
[JsonSerializable(typeof(Dictionary<string, long>))]
[JsonSerializable(typeof(Dictionary<string, double>))]
[JsonSerializable(typeof(Dictionary<string, object>))]


[JsonSerializable(typeof(sbyte))]
[JsonSerializable(typeof(sbyte[]))]
[JsonSerializable(typeof(List<sbyte>))]
[JsonSerializable(typeof(HashSet<sbyte>))]

[JsonSerializable(typeof(IPAddress))]
[JsonSerializable(typeof(IPAddress[]))]
[JsonSerializable(typeof(List<IPAddress>))]
[JsonSerializable(typeof(HashSet<IPAddress>))]

[JsonSerializable(typeof(IPEndPoint))]
[JsonSerializable(typeof(IPEndPoint[]))]
[JsonSerializable(typeof(List<IPEndPoint>))]
[JsonSerializable(typeof(HashSet<IPEndPoint>))]


[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonNode))]
public partial class FoundationJsonSerializerContext : JsonSerializerContext
{
}
