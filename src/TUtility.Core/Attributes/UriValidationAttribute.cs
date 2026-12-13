

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
namespace TUtility;

/// <summary>
/// 校验网络端点，支持端口、域名、IPv4、方括号 IPv6 及可选的协议前缀。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed partial class UriValidationAttribute : ValidationAttribute
{
    /// <summary>本地绑定可使用零端口，请求操作系统动态分配；远端地址默认禁止。</summary>
    public bool AllowZeroPort { get; set; }

    /// <summary>本地绑定写明主机时要求显式端口，避免传输层把缺省端口解释为负一。</summary>
    public bool RequirePort { get; set; }

    /// <summary>
    /// 可选字段允许空值；以“://”分隔的前缀不限制内容，仅校验其后的地址，不触发域名解析或网络连接。
    /// </summary>
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        => ValidateEndpoint(value?.ToString(), AllowZeroPort, RequirePort);

    /// <summary>直接校验端点文本并返回原始诊断，供不依赖属性扫描的配置入口复用。</summary>
    /// <param name="uriString">可选的端口、主机端点或含协议前缀的端点文本。</param>
    /// <returns>合法时为空，否则保留具体端口或地址格式错误。</returns>
    public static ValidationResult? ValidateEndpoint(string? uriString)
        => ValidateEndpoint(uriString, false, false);

    /// <summary>复用同一端点解析规则，仅由具体字段决定动态端口和显式端口约束。</summary>
    private static ValidationResult? ValidateEndpoint(string? uriString, bool allowZeroPort, bool requirePort)
    {
        if (string.IsNullOrWhiteSpace(uriString)) return ValidationResult.Success;

        if (DigitsRegex().IsMatch(uriString))
        {
            return IsValidPort(uriString, allowZeroPort) ? ValidationResult.Success : InvalidPort(allowZeroPort);
        }

        var prefixSeparator = uriString.IndexOf("://", StringComparison.Ordinal);
        if (prefixSeparator == 0)
            return new ValidationResult("The format of the input URI string does not meet the requirements");

        var endpoint = prefixSeparator > 0 ? uriString[(prefixSeparator + 3)..] : uriString;
        var match = EndpointRegex().Match(endpoint);
        if (!match.Success || !IsValidHost(match.Groups["host"].Value))
            return new ValidationResult("The format of the input URI string does not meet the requirements");

        var portGroup = match.Groups["port"];
        if (requirePort && !portGroup.Success)
            return new ValidationResult("The local binding endpoint must include an explicit port number.");
        if (portGroup.Success && !IsValidPort(portGroup.Value, allowZeroPort))
            return InvalidPort(allowZeroPort);

        return ValidationResult.Success;
    }

    /// <summary>
    /// 独立端口与端点中的显式端口使用相同范围，只有本地绑定可选择零端口。
    /// </summary>
    private static bool IsValidPort(string value, bool allowZeroPort) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port >= (allowZeroPort ? 0 : 1) && port <= 65535;

    /// <summary>仅在校验失败时构造与当前字段端口范围一致的诊断。</summary>
    private static ValidationResult InvalidPort(bool allowZeroPort) => new(allowZeroPort
        ? "The port number must be an integer between 0 and 65535"
        : "The port number must be an integer between 1 and 65535");

    /// <summary>
    /// 区分数字地址与域名，防止无效或缩写 IPv4 被当作域名接受；国际化域名按编码后的标签校验。
    /// </summary>
    private static bool IsValidHost(string host)
    {
        if (host.StartsWith('['))
            return IPAddress.TryParse(host[1..^1], out var address) && address.AddressFamily == AddressFamily.InterNetworkV6;

        if (NumericHostRegex().IsMatch(host))
        {
            var segments = host.Split('.');
            return segments.Length == 4 && segments.All(segment => segment.Length is >= 1 and <= 3
                && byte.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out _));
        }

        try
        {
            var domain = new IdnMapping().GetAscii(host);
            if (domain.EndsWith('.')) domain = domain[..^1];
            return domain.Length <= 253 && domain.Split('.').All(label => DnsLabelRegex().IsMatch(label));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>仅将十进制数字识别为独立端口。</summary>
    [GeneratedRegex(@"\A[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex DigitsRegex();

    /// <summary>端点不包含用户信息、路径、查询或片段；允许地址末尾的根斜杠。</summary>
    [GeneratedRegex(@"\A(?<host>\[[0-9a-fA-F:.]+\]|[^:/?#\\@\s%\[\]]+)(?::(?<port>[0-9]+))?/?\z", RegexOptions.CultureInvariant)]
    private static partial Regex EndpointRegex();

    /// <summary>纯数字和点组成的主机必须按完整 IPv4 校验。</summary>
    [GeneratedRegex(@"\A[0-9.]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex NumericHostRegex();

    /// <summary>域名标签限长六十三字符，且不得以连字符开头或结尾。</summary>
    [GeneratedRegex(@"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex DnsLabelRegex();
}
