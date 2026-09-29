

using System.Reflection;
using System.Text;

namespace TUtility.Extension;

/// <summary>
/// 文件帮助类。
/// </summary>
public static class FileHelper
{

    /// <summary>
    /// 获取嵌入资源流内容。
    /// </summary>
    /// <param name="assembly">程序集。</param>
    /// <param name="path">资源路径。</param>
    /// <returns>资源内容。</returns>
    public static string? GetManifestResourceStream(Assembly assembly, string path)
    {
        var name = $"{assembly.GetName().Name}.{path}";
        using var readStream = assembly.GetManifestResourceStream(name);
        return readStream?.ToStr();
    }

    /// <summary>
    /// 读取文件
    /// </summary>
    public static string? ReadFile(string path, Encoding? encoding = default)
    {
        encoding ??= Encoding.UTF8;
        if (!File.Exists(path))
        {
            return null;
        }

        using var streamReader = new StreamReader(path, encoding);
        return streamReader.ReadToEnd();
    }

    /// <summary>
    /// 删除文件。
    /// </summary>
    /// <param name="file">文件路径。</param>
    public static void DeleteFile(string file)
    {
        if (File.Exists(file))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }
    }

    /// <summary>
    /// 写入文件。
    /// </summary>
    /// <param name="path">文件路径。</param>
    /// <param name="data">数据。</param>
    public static void WriteFile(string path, string data)
    {
        File.WriteAllText(path, data);
    }
}
