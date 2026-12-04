using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>进程超时用例独占测试执行阶段，避免其他并行负载挤占重定向管道的读取预算。</summary>
[CollectionDefinition("Process execution", DisableParallelization = true)]
public sealed class ProcessExecutionCollection;
