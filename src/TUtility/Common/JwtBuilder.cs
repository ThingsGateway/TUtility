// ------------------------------------------------------------------------------
// 此代码版权（除特别声明或在XREF结尾的命名空间的代码）归作者本人若汝棋茗所有
// 源代码使用协议遵循本仓库的开源协议及附加协议，若本仓库没有设置，则按MIT开源协议授权
// CSDN博客：https://blog.csdn.net/qq_40374647
// 哔哩哔哩视频：https://space.bilibili.com/94253567
// Gitee源代码仓库：https://gitee.com/RRQM_Home
// Github源代码仓库：https://github.com/RRQM
// API首页：https://touchsocket.net/
// 交流QQ群：234762506
// 感谢您的下载和使用
// ------------------------------------------------------------------------------


using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

using TUtility.Json.Extension;
using TUtility.StringExtension;

namespace TUtility;

/// <summary>Jwt编码委托</summary>
/// <param name="data"></param>
/// <param name="secret"></param>
/// <returns></returns>
public delegate Byte[] JwtEncodeDelegate(Byte[] data, String secret);

/// <summary>Jwt解码委托</summary>
/// <param name="data"></param>
/// <param name="secret"></param>
/// <param name="signature"></param>
/// <returns></returns>
public delegate Boolean JwtDecodeDelegate(Byte[] data, String secret, Byte[] signature);

/// <summary>JSON Web Token</summary>
/// <remarks>
/// 主要问题：
/// 1，JWT默认不加密，但可以加密。生成原始令牌后，可以使用该令牌再次对其进行加密。
/// 2，当JWT未加密时，私密数据无法通过JWT传输。
/// 3，JWT不仅可用于认证，还可用于信息交换。善用JWT有助于减少服务器请求数据库的次数。
/// 4，JWT的最大缺点是服务器不保存会话状态，所以在使用期间不可能取消令牌或更改令牌的权限。也就是说，一旦JWT签发，在有效期内将会一直有效。
/// 5，JWT本身包含认证信息，因此一旦信息泄露，任何人都可以获得令牌的所有权限。为了减少盗用，JWT的有效期不宜设置太长。对于某些重要操作，用户在使用时应该每次都进行进行身份验证。
/// 6，为了减少盗用和窃取，JWT不建议使用HTTP协议来传输代码，而是使用加密的HTTPS协议进行传输。
/// </remarks>
public class JwtBuilder
{
    #region 属性
    /// <summary>颁发者</summary>
    public String? Issuer { get; set; }

    /// <summary>主体所有人。可以存放userid/roleid等，作为用户唯一标识</summary>
    public String? Subject { get; set; }

    /// <summary>受众</summary>
    public String? Audience { get; set; }

    /// <summary>有效期。默认2小时</summary>
    public DateTime Expire { get; set; } = Runtime.UtcNow.ToLocalTime().DateTime.AddHours(2);

    /// <summary>生效时间，在此之前是无效的</summary>
    public DateTime NotBefore { get; set; }

    /// <summary>颁发时间</summary>
    public DateTime IssuedAt { get; set; }

    /// <summary>标识</summary>
    public String? Id { get; set; }

    /// <summary>算法。默认HS256</summary>
    public String Algorithm { get; set; } = "HS256";

    /// <summary>令牌类型。默认JWT</summary>
    public String? Type { get; set; }

    /// <summary>密钥</summary>
    public String? Secret { get; set; }

    /// <summary>数据项</summary>
    public IDictionary<String, Object?> Items { get; private set; } = new Dictionary<String, Object?>(StringComparer.OrdinalIgnoreCase);

    /// <summary>设置 或 获取 数据项</summary>
    /// <param name="key"></param>
    /// <returns></returns>
    public Object? this[String key] { get => Items.TryGetValue(key, out var obj) ? obj : null; set => Items[key] = value; }
    #endregion

    #region 构造
    static JwtBuilder()
    {
        RegisterAlgorithm("HS256", (d, s) => d.SHA256(s.GetBytes()), null);
        RegisterAlgorithm("HS384", (d, s) => d.SHA384(s.GetBytes()), null);
        RegisterAlgorithm("HS512", (d, s) => d.SHA512(s.GetBytes()), null);

        RegisterAlgorithm("RS256", RSAHelper.SignSha256, RSAHelper.VerifySha256);
        RegisterAlgorithm("RS384", RSAHelper.SignSha384, RSAHelper.VerifySha384);
        RegisterAlgorithm("RS512", RSAHelper.SignSha512, RSAHelper.VerifySha512);
    }
    #endregion

    #region JWT方法
    /// <summary>编码目标对象，生成令牌</summary>
    /// <param name="payload"></param>
    /// <returns></returns>
    public String Encode(Object payload)
    {
        if (Secret.IsNullOrEmpty()) throw new ArgumentNullException(nameof(Secret));

        var now = Runtime.UtcNow.ToLocalTime().DateTime;

        var dic = payload.ToDictionary();
        foreach (var item in Items)
        {
            if (!dic.ContainsKey(item.Key)) dic[item.Key] = item.Value;
        }
        if (!dic.ContainsKey("iss") && !Issuer.IsNullOrEmpty()) dic["iss"] = Issuer;
        if (!dic.ContainsKey("sub") && !Subject.IsNullOrEmpty()) dic["sub"] = Subject;
        if (!dic.ContainsKey("aud") && !Audience.IsNullOrEmpty()) dic["aud"] = Audience;
        if (!dic.ContainsKey("exp") && Expire.Year > 2000) dic["exp"] = Expire.ToUniversalTime().ToInt();
        if (!dic.ContainsKey("nbf") && NotBefore.Year > 2000) dic["nbf"] = NotBefore.ToUniversalTime().ToInt();
        if (!dic.ContainsKey("iat")) dic["iat"] = (IssuedAt.Year > 2000 ? IssuedAt : now).ToUniversalTime().ToInt();
        if (!dic.ContainsKey("jti") && !Id.IsNullOrEmpty()) dic["jti"] = Id;

        // 头部
        var alg = Algorithm ?? "HS256";
        var hs = new Dictionary<String, Object>
        {
            ["alg"] = alg
        };
        if (!hs.ContainsKey("typ") && !Type.IsNullOrEmpty()) hs["typ"] = Type;
        var header = hs.ToSystemTextJsonString().GetBytes().ToUrlBase64();

        // 主题
        var body = dic.ToSystemTextJsonString().GetBytes().ToUrlBase64();

        // 签名
        var data = $"{header}.{body}".GetBytes();
        //var sign = alg switch
        //{
        //    "HS256" => data.SHA256(Secret.GetBytes()),
        //    "HS384" => data.SHA384(Secret.GetBytes()),
        //    "HS512" => data.SHA512(Secret.GetBytes()),
        //    "RS256" => RSAHelper.SignSha256(data, Secret),
        //    "RS384" => RSAHelper.SignSha384(data, Secret),
        //    "RS512" => RSAHelper.SignSha512(data, Secret),
        //    "ES256" => ECDsaHelper.SignSha256(data, Secret),
        //    "ES384" => ECDsaHelper.SignSha384(data, Secret),
        //    "ES512" => ECDsaHelper.SignSha512(data, Secret),
        //    _ => throw new InvalidOperationException($"Unsupported algorithm [{alg}]"),
        //};

        if (_encodes.TryGetValue(alg, out var enc) && enc != null)
        {
            var sign = enc(data, Secret);

            return $"{header}.{body}.{sign.ToUrlBase64()}";
        }

        throw new InvalidOperationException($"Unsupported algorithm [{alg}]");
    }

    /// <summary>分析令牌</summary>
    /// <param name="token"></param>
    /// <returns></returns>
    public String[]? Parse(String token)
    {
        if (!TryParseToken(token, out var ts, out var header, out var body)) return null;

        ApplyParsedToken(header, body);
        return ts;
    }

    /// <summary>解码令牌，得到目标对象</summary>
    /// <param name="token"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    public Boolean TryDecode(String token, [NotNullWhen(false)] out String? message)
    {
        message = "JWT格式不正确";

        if (!TryParseToken(token, out var ts, out var header, out var body)) return false;

        var algorithm = header.TryGetValue("alg", out var alg) && alg != null ? alg + "" : Algorithm;
        var expire = Expire;
        var notBefore = NotBefore;
        if (body.TryGetValue("exp", out var value)) expire = value.ToDateTime().ToLocalTime();
        if (body.TryGetValue("nbf", out value)) notBefore = value.ToDateTime().ToLocalTime();

        if (Secret.IsNullOrEmpty())
        {
            message = "未设置密钥";
            return false;
        }

        // 验证签名
        var data = $"{ts[0]}.{ts[1]}".GetBytes();

        if (_decodes.TryGetValue(algorithm, out var dec))
        {
            Boolean verified;
            if (dec != null)
            {
                verified = dec(data, Secret, ts[2].ToBase64());
            }
            else if (_encodes.TryGetValue(algorithm, out var enc) && enc != null)
            {
                var expected = enc(data, Secret).ToUrlBase64();
                var actual = ts[2];
                if (expected.Length != actual.Length) { message = "Signature length mismatch"; return false; }
                verified = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
            }
            else
            {
                throw new InvalidOperationException($"Unsupported algorithm [{algorithm}]");
            }

            if (!verified)
            {
                message = "Signature mismatch";
                return false;
            }
        }
        else
        {
            throw new InvalidOperationException($"Unsupported algorithm [{algorithm}]");
        }

        var now = Runtime.UtcNow.ToLocalTime().DateTime;
        if (expire.Year > 2000 && expire < now)
        {
            message = "令牌已过期";
            return false;
        }
        if (notBefore.Year > 2000 && now < notBefore)
        {
            message = "令牌未生效";
            return false;
        }

        ApplyParsedToken(header, body);
        message = null;
        return true;
    }

    private static Boolean TryParseToken(String token, [NotNullWhen(true)] out String[]? parts, [NotNullWhen(true)] out IDictionary<string, object?>? header, [NotNullWhen(true)] out IDictionary<string, object?>? body)
    {
        parts = null;
        header = null;
        body = null;

        try
        {
            var ts = token.Split('.');
            if (ts.Length != 3) return false;

            var parsedHeader = ts[0].ToBase64().ToStr().DecodeJson();
            var parsedBody = ts[1].ToBase64().ToStr().DecodeJson();
            if (parsedHeader == null || parsedBody == null) return false;

            parts = ts;
            header = parsedHeader;
            body = parsedBody;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ApplyParsedToken(IDictionary<string, object?> header, IDictionary<string, object?> body)
    {
        if (header.TryGetValue("alg", out var alg) && alg != null) Algorithm = alg + "";
        if (header.TryGetValue("typ", out var typ)) Type = typ + "";

        Items = body;

        if (body.TryGetValue("iss", out var value)) Issuer = value + "";
        if (body.TryGetValue("sub", out value)) Subject = value + "";
        if (body.TryGetValue("aud", out value)) Audience = value + "";
        if (body.TryGetValue("exp", out value)) Expire = value.ToDateTime().ToLocalTime();
        if (body.TryGetValue("nbf", out value)) NotBefore = value.ToDateTime().ToLocalTime();
        if (body.TryGetValue("iat", out value)) IssuedAt = value.ToDateTime().ToLocalTime();
        if (body.TryGetValue("jti", out value)) Id = value + "";
    }
    #endregion

    #region 算法管理
    private static readonly ConcurrentDictionary<String, JwtEncodeDelegate> _encodes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<String, JwtDecodeDelegate?> _decodes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>注册算法的编解码实现</summary>
    /// <param name="algorithm"></param>
    /// <param name="encode"></param>
    /// <param name="decode"></param>
    public static void RegisterAlgorithm(String algorithm, JwtEncodeDelegate encode, JwtDecodeDelegate? decode)
    {
        _encodes[algorithm] = encode;
        _decodes[algorithm] = decode;
    }
    #endregion
}
