using Microsoft.Extensions.Configuration;

using TouchSocket.Core;

using TUtility;
using TUtility.Log;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>为独立宿主组合有界文件日志与 Microsoft 系统日志输出。</summary>
public static class TextFileLogServiceCollectionExtensions
{
    /// <summary>业务日志同时分发到共享文件和宿主日志管道，文件与系统输出分别控制等级。</summary>
    public static IServiceCollection AddTextFileLog(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection("LoggerOptions").Get<LoggerOptions>() ?? new LoggerOptions();
        if (options.LogFileMaxMegabytes <= 0 || options.LogFileBackups <= 0)
            throw new ArgumentException("LoggerOptions requires positive LogFileMaxMegabytes and LogFileBackups.", nameof(configuration));
        if (options.LogQueueCapacity <= 0)
            throw new ArgumentException("LoggerOptions requires positive LogQueueCapacity.", nameof(configuration));
        if (string.IsNullOrWhiteSpace(options.LogPath) || string.IsNullOrWhiteSpace(options.LogFileFormat))
            throw new ArgumentException("LoggerOptions requires LogPath and LogFileFormat.", nameof(configuration));

        var directory = Path.GetFullPath(options.LogPath, AppDataPaths.RootDirectory);
        services.AddSingleton(_ =>
        {
            var log = TextFileLog.Create(directory, options.LogFileFormat);
            log.MaxMegabytes = options.LogFileMaxMegabytes;
            log.Backups = options.LogFileBackups;
            log.QueueCapacity = options.LogQueueCapacity;
            log.MaxEntryBytes = 96 * 1024;
            log.LogLevel = options.LogLevel;
            log.DateTimeFormat = "O";
            return log;
        });
        services.AddLogging();
        services.AddSingleton<MicrosoftLog>();
        services.AddSingleton<ILog>(provider => new LoggerGroup(
            provider.GetRequiredService<TextFileLog>(),
            provider.GetRequiredService<MicrosoftLog>())
        { LogLevel = TouchSocket.Core.LogLevel.Trace });
        return services;
    }
}
