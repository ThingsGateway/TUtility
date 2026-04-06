using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace TUtility.Test.CommonTest;

public class Murmur128Tests
{
    #region Basic Hash

    [Fact]
    public void Hash_EmptyData_ShouldReturnConsistentHash()
    {
        using var murmur = new Murmur128();
        var result = murmur.ComputeHash(Array.Empty<byte>());
        Assert.Equal(16, result.Length);
    }

    [Fact]
    public void Hash_SimpleData_ShouldReturnConsistentHash()
    {
        using var murmur = new Murmur128();
        var data = Encoding.UTF8.GetBytes("hello world");
        var result1 = murmur.ComputeHash(data);
        
        murmur.Initialize();
        var result2 = murmur.ComputeHash(data);
        
        Assert.Equal(result1, result2);
    }

    [Fact]
    public void Hash_DifferentData_ShouldReturnDifferentHash()
    {
        using var murmur = new Murmur128();
        var result1 = murmur.ComputeHash(Encoding.UTF8.GetBytes("hello"));
        
        murmur.Initialize();
        var result2 = murmur.ComputeHash(Encoding.UTF8.GetBytes("world"));
        
        Assert.NotEqual(result1, result2);
    }

    [Fact]
    public void Hash_SameDataDifferentSeed_ShouldReturnDifferentHash()
    {
        using var murmur1 = new Murmur128(0);
        using var murmur2 = new Murmur128(12345);
        
        var data = Encoding.UTF8.GetBytes("test data");
        var result1 = murmur1.ComputeHash(data);
        var result2 = murmur2.ComputeHash(data);
        
        Assert.NotEqual(result1, result2);
    }

    #endregion

    #region Properties

    [Fact]
    public void HashSize_ShouldBe128()
    {
        using var murmur = new Murmur128();
        Assert.Equal(128, murmur.HashSize);
    }

    [Fact]
    public void Seed_DefaultShouldBeZero()
    {
        using var murmur = new Murmur128();
        Assert.Equal(0u, murmur.Seed);
    }

    [Fact]
    public void Seed_CustomSeed_ShouldMatch()
    {
        using var murmur = new Murmur128(42);
        Assert.Equal(42u, murmur.Seed);
    }

    #endregion

    #region Initialize

    [Fact]
    public void Initialize_ShouldResetState()
    {
        using var murmur = new Murmur128();
        var data = Encoding.UTF8.GetBytes("test");
        var result1 = murmur.ComputeHash(data);
        
        murmur.Initialize();
        var result2 = murmur.ComputeHash(data);
        
        Assert.Equal(result1, result2);
    }

    #endregion

    #region Determinism

    [Fact]
    public void Hash_ShouldBeDeterministic()
    {
        var data = Encoding.UTF8.GetBytes("deterministic test");
        
        using var murmur1 = new Murmur128(100);
        using var murmur2 = new Murmur128(100);
        
        var result1 = murmur1.ComputeHash(data);
        var result2 = murmur2.ComputeHash(data);
        
        Assert.Equal(result1, result2);
    }

    #endregion
}
