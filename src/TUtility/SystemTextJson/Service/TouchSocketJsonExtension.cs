using TouchSocket.Core;

namespace TUtility.Json.Extension;

/// <summary>使用基础 JSON 服务向 TouchSocket 池化字节块输出数据。</summary>
public static class TouchSocketJsonExtension
{
    /// <summary>创建并填充字节块，成功后由调用方负责释放。</summary>
    public static ByteBlock ToSystemTextJsonUtf8Bytes(this object item, bool indented = true, bool ignoreNull = true)
    {
        return SystemTextJsonService.Default.ToSystemTextJsonUtf8Bytes(item, indented, ignoreNull);
    }

    /// <summary>使用指定服务的选项输出字节块，失败时释放尚未交付的缓冲区。</summary>
    public static ByteBlock ToSystemTextJsonUtf8Bytes(this SystemTextJsonService service, object item, bool indented = true, bool ignoreNull = true)
    {
        var buffer = new ByteBlock(1024);
        try
        {
            service.WriteSystemTextJson(buffer, item, indented, ignoreNull);
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }
}
