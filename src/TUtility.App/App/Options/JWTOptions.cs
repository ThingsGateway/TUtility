namespace TUtility;

/// <summary>
/// JWT 配置选项。
/// </summary>
public class JWTOptions
{

    /// <summary>颁发者</summary>
    public String? Issuer { get; set; }

    /// <summary>
    /// 过期时间，15天，单位分钟
    /// </summary>
    public int ExpiredTime { get; set; } = 1440 * 15;

    /// <summary>算法。默认HS256</summary>
    public String Algorithm { get; set; } = "HS256";

    /// <summary>令牌类型。默认JWT</summary>
    public String? Type { get; set; }

    /// <summary>密钥</summary>
    public String? Secret { get; set; }


}
