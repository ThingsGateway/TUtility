using Xunit;

namespace TUtility.Test.CommonTest;

public class FileHelperTests : IDisposable
{
    private readonly string _testDir;

    public FileHelperTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"FileHelperTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, true);
    }

    #region ReadFile

    [Fact]
    public void ReadFile_ExistingFile_ShouldReturnContent()
    {
        var path = Path.Combine(_testDir, "test.txt");
        File.WriteAllText(path, "Hello World");

        var content = FileHelper.ReadFile(path);

        Assert.Equal("Hello World", content);
    }

    [Fact]
    public void ReadFile_NonExistentFile_ShouldReturnNull()
    {
        var content = FileHelper.ReadFile(Path.Combine(_testDir, "nonexistent.txt"));
        Assert.Null(content);
    }

    [Fact]
    public void ReadFile_WithEncoding_ShouldReadCorrectly()
    {
        var path = Path.Combine(_testDir, "utf8.txt");
        File.WriteAllText(path, "测试内容", System.Text.Encoding.UTF8);

        var content = FileHelper.ReadFile(path, System.Text.Encoding.UTF8);

        Assert.Equal("测试内容", content);
    }

    #endregion

    #region WriteFile

    [Fact]
    public void WriteFile_ShouldCreateFile()
    {
        var path = Path.Combine(_testDir, "write.txt");
        FileHelper.WriteFile(path, "Written Content");

        Assert.True(File.Exists(path));
        Assert.Equal("Written Content", File.ReadAllText(path));
    }

    [Fact]
    public void WriteFile_OverwriteExisting_ShouldReplace()
    {
        var path = Path.Combine(_testDir, "overwrite.txt");
        FileHelper.WriteFile(path, "First");
        FileHelper.WriteFile(path, "Second");

        Assert.Equal("Second", File.ReadAllText(path));
    }

    #endregion

    #region DeleteFile

    [Fact]
    public void DeleteFile_ExistingFile_ShouldDelete()
    {
        var path = Path.Combine(_testDir, "delete.txt");
        File.WriteAllText(path, "Delete me");

        FileHelper.DeleteFile(path);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void DeleteFile_NonExistentFile_ShouldNotThrow()
    {
        FileHelper.DeleteFile(Path.Combine(_testDir, "nothere.txt"));
    }

    #endregion

    #region ReadFile + WriteFile Roundtrip

    [Fact]
    public void WriteAndRead_ShouldRoundtrip()
    {
        var path = Path.Combine(_testDir, "roundtrip.txt");
        var original = "Test data for roundtrip: 测试数据 123 !@#";

        FileHelper.WriteFile(path, original);
        var read = FileHelper.ReadFile(path);

        Assert.Equal(original, read);
    }

    #endregion
}
