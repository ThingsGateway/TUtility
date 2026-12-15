using Microsoft.Extensions.Logging;

namespace TUtility.Log;

/// <summary>支持按业务来源选择宿主分类的日志器，固定调用方可以在初始化时绑定分类。</summary>
public interface ICategoryLogger : ILogger
{
    /// <summary>绑定宿主分类，后续事件名称仍可独立传递。</summary>
    ILogger ForCategory(string category);

    /// <summary>在消息尚未构造时判断动态来源是否有可用的输出。</summary>
    bool IsEnabled(LogLevel level, string? source);

    /// <summary>写入带业务来源的原文。转发其他组件的输出时，显式来源优先于调用方绑定的分类。</summary>
    void WriteSource(LogLevel level, string? source, string message, Exception? exception);
}
