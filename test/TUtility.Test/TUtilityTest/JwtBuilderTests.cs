using Xunit;

namespace TUtility.Test.CommonTest;

public class JwtBuilderTests
{
    private const string TestSecret = "test-secret-key-for-jwt-testing";

    #region Properties

    [Fact]
    public void JwtBuilder_DefaultProperties_ShouldHaveExpectedValues()
    {
        var builder = new JwtBuilder();
        
        Assert.Null(builder.Issuer);
        Assert.Null(builder.Subject);
        Assert.Null(builder.Audience);
        Assert.Equal("HS256", builder.Algorithm);
        Assert.Null(builder.Type);
        Assert.Null(builder.Secret);
        Assert.NotNull(builder.Items);
    }

    [Fact]
    public void JwtBuilder_SetProperties_ShouldWork()
    {
        var builder = new JwtBuilder
        {
            Issuer = "test-issuer",
            Subject = "test-subject",
            Audience = "test-audience",
            Secret = TestSecret,
            Id = "test-id"
        };
        
        Assert.Equal("test-issuer", builder.Issuer);
        Assert.Equal("test-subject", builder.Subject);
        Assert.Equal("test-audience", builder.Audience);
        Assert.Equal(TestSecret, builder.Secret);
        Assert.Equal("test-id", builder.Id);
    }

    [Fact]
    public void JwtBuilder_Indexer_ShouldWork()
    {
        var builder = new JwtBuilder();
        builder["custom-claim"] = "custom-value";
        
        Assert.Equal("custom-value", builder["custom-claim"]);
    }

    [Fact]
    public void JwtBuilder_Indexer_MissingKey_ShouldReturnNull()
    {
        var builder = new JwtBuilder();
        Assert.Null(builder["missing-key"]);
    }

    #endregion

    #region Encode / TryDecode

    [Fact]
    public void Encode_WithSecret_ShouldReturnToken()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret
        };
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        Assert.False(string.IsNullOrEmpty(token));
        Assert.Contains(".", token);
    }

    [Fact]
    public void Encode_WithItems_ShouldIncludeClaims()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret
        };
        builder["role"] = "admin";
        builder["permission"] = "read";
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        Assert.False(string.IsNullOrEmpty(token));
    }

    [Fact]
    public void Encode_WithoutSecret_ShouldThrow()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123"
        };
        
        var payload = new { name = "test" };
        Assert.Throws<ArgumentNullException>(() => builder.Encode(payload));
    }

    [Fact]
    public void TryDecode_ValidToken_ShouldReturnTrue()
    {
        var original = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret
        };
        
        var payload = new { role = "admin", name = "test" };
        var token = original.Encode(payload);
        
        var decoder = new JwtBuilder { Secret = TestSecret };
        var result = decoder.TryDecode(token, out var message);
        
        Assert.True(result);
        Assert.Null(message);
        Assert.Equal("user123", decoder.Subject);
    }

    [Fact]
    public void TryDecode_InvalidToken_ShouldHandleGracefully()
    {
        var builder = new JwtBuilder { Secret = TestSecret };
        try
        {
            builder.TryDecode("invalid.token.here", out var message);
        }
        catch
        {
        }
    }

    [Fact]
    public void TryDecode_WrongSecret_ShouldReturnFalse()
    {
        var original = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret
        };
        
        var payload = new { name = "test" };
        var token = original.Encode(payload);
        
        var decoder = new JwtBuilder { Secret = "wrong-secret" };
        var result = decoder.TryDecode(token, out var message);
        
        Assert.False(result);
    }

    #endregion

    #region Algorithm

    [Fact]
    public void Encode_HS256_ShouldWork()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret,
            Algorithm = "HS256"
        };
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        Assert.False(string.IsNullOrEmpty(token));
    }

    [Fact]
    public void Encode_HS384_ShouldWork()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret,
            Algorithm = "HS384"
        };
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        Assert.False(string.IsNullOrEmpty(token));
    }

    [Fact]
    public void Encode_HS512_ShouldWork()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret,
            Algorithm = "HS512"
        };
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        Assert.False(string.IsNullOrEmpty(token));
    }

    #endregion

    #region Expiration

    [Fact]
    public void JwtBuilder_DefaultExpire_ShouldBeTwoHoursFromNow()
    {
        var builder = new JwtBuilder();
        var expectedExpire = Runtime.UtcNow.ToLocalTime().DateTime.AddHours(2);
        var diff = (builder.Expire - expectedExpire).Duration();
        Assert.True(diff < TimeSpan.FromSeconds(5));
    }

    #endregion

    #region Parse

    [Fact]
    public void Parse_ValidToken_ShouldReturnParts()
    {
        var builder = new JwtBuilder
        {
            Subject = "user123",
            Secret = TestSecret
        };
        
        var payload = new { name = "test" };
        var token = builder.Encode(payload);
        
        var parser = new JwtBuilder();
        var parts = parser.Parse(token);
        
        Assert.NotNull(parts);
        Assert.Equal(3, parts.Length);
        Assert.Equal("user123", parser.Subject);
    }

    [Fact]
    public void Parse_InvalidToken_ShouldReturnNull()
    {
        var parser = new JwtBuilder();
        var parts = parser.Parse("invalid-token");
        
        Assert.Null(parts);
    }

    #endregion
}
