

using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>
/// 通道类型
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ChannelTypeEnum>))]
public enum ChannelTypeEnum
{
    /// <summary>
    /// Tcp客户端
    /// </summary>
    TcpClient,

    /// <summary>
    /// Tcp服务器
    /// </summary>
    TcpService,

    /// <summary>
    /// 串口
    /// </summary>
    SerialPort,

    /// <summary>
    /// Udp
    /// </summary>
    UdpSession,

    /// <summary>
    /// 其他
    /// </summary>
    Other,
}
