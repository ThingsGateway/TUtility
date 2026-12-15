using Xunit;

namespace TUtility.Test.CommonTest
{
    [Collection("Process execution")]
    public class ProcessHelperTests
    {
        [Fact]
        public void GetProcessId_ShouldReturnCurrentProcessId()
        {
            // Arrange
            var expected = Environment.ProcessId;

            // Act
            var result = ProcessHelper.GetProcessId();

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void GetProcessId_ShouldCacheValue()
        {
            // Arrange
            var id1 = ProcessHelper.GetProcessId();

            // Act
            var id2 = ProcessHelper.GetProcessId();

            // Assert
            Assert.Equal(id1, id2);
        }

        [Fact]
        public void Execute_EchoCommand_ReturnsExpectedOutput()
        {
            // Arrange
            var cmd = GetEchoCommand();
            var args = GetEchoArguments("HelloWorld");

            // Act
            var output = ProcessHelper.Execute(cmd, args, 2000);

            // Assert
            Assert.NotNull(output);
            Assert.Contains("HelloWorld", output);
        }

        [Fact]
        public void Execute_InvalidCommand_ReturnsNull()
        {
            // Arrange
            var result = ProcessHelper.Execute("this_command_does_not_exist", msWait: 1000);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public void Execute_CommandWithEncoding_Works()
        {
            // Arrange
            var cmd = GetEchoCommand();
            var args = GetEchoArguments("你好，世界！");

            // Act
            var output = ProcessHelper.Execute(cmd, args, 2000);

            // Assert
            Assert.NotNull(output);
            Assert.Contains("你好", output);
        }

        /// <summary>输出为空时保留重定向的错误文本，等待进程退出后才读取结果。</summary>
        [Fact]
        public void Execute_ReturnError_ShouldReadStandardError()
        {
            var output = ProcessHelper.Execute(
                OperatingSystem.IsWindows() ? "cmd" : "/bin/sh",
                OperatingSystem.IsWindows() ? "/c echo expected-error 1>&2" : "-c \"echo expected-error >&2\"",
                2000,
                returnError: true);

            Assert.NotNull(output);
            Assert.Contains("expected-error", output);
        }

        /// <summary>构建工具失败时须保留退出码和两个独立的诊断流，零预算不能启动命令。</summary>
        [Fact]
        public void ExecuteRedirected_NonZeroExit_PreservesBothStreams()
        {
            var windows = OperatingSystem.IsWindows();
            var startInfo = new System.Diagnostics.ProcessStartInfo("not-a-real-build-tool")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            var token = TestContext.Current.CancellationToken;
            Assert.Null(ProcessHelper.ExecuteRedirected(startInfo, 0, token));

            startInfo.FileName = windows ? "powershell.exe" : "/bin/sh";
            if (windows)
            {
                startInfo.ArgumentList.Add("-NoProfile");
                startInfo.ArgumentList.Add("-NonInteractive");
            }
            startInfo.ArgumentList.Add(windows ? "-Command" : "-c");
            startInfo.ArgumentList.Add(windows
                ? "[Console]::Out.Write('build output'); [Console]::Error.Write('build error'); exit 7"
                : "printf 'build output'; printf 'build error' >&2; exit 7");
            var result = ProcessHelper.ExecuteRedirected(startInfo, 5_000, token);
            Assert.True(result.HasValue);
            Assert.Equal(7, result.Value.ExitCode);
            Assert.Equal("build output", result.Value.Output);
            Assert.Equal("build error", result.Value.Error);
        }

        /// <summary>两个管道各写入超过 160 KB，标准输出必须逐字读完且不混入标准错误。</summary>
        [Fact]
        public void Execute_LargeOutput_ShouldNotDeadlock()
        {
            const int lineCount = 100;
            var line = string.Concat(Enumerable.Repeat("012345678901234567890123456789", 54));
            var output = ProcessHelper.Execute(
                OperatingSystem.IsWindows() ? "cmd" : "/bin/sh",
                OperatingSystem.IsWindows()
                    ? $"/d /c for /L %i in (1,1,{lineCount}) do @(echo {line}&echo error-{line} 1>&2)"
                    : $"-c \"i=0; while [ $i -lt {lineCount} ]; do echo {line}; echo error-{line} >&2; i=$((i+1)); done\"",
                5000, returnError: true);

            Assert.Equal(string.Concat(Enumerable.Repeat(line + Environment.NewLine, lineCount)), output);
        }

        /// <summary>超时返回空引用，主动取消则向上层传播取消。两种情况都应在命令正常结束之前收尾。</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Execute_InterruptedCommand_StopsBeforeNormalExit(bool cancel)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var command = OperatingSystem.IsWindows() ? "powershell.exe" : "/bin/sh";
            var arguments = OperatingSystem.IsWindows()
                ? "-NoLogo -NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 15; Write-Output late\""
                : "-c \"sleep 15; echo late\"";
            var started = System.Diagnostics.Stopwatch.StartNew();
            if (cancel)
            {
                cancellation.CancelAfter(1000);
                var exception = Assert.ThrowsAny<OperationCanceledException>(() =>
                    ProcessHelper.Execute(command, arguments, 0, false, null, cancellation.Token));
                Assert.Equal(cancellation.Token, exception.CancellationToken);
            }
            else
            {
                Assert.Null(ProcessHelper.Execute(command, arguments, 1000));
            }
            Assert.InRange(started.ElapsedMilliseconds, 800, 5000);
        }

        /// <summary>命令已退出但短命子进程仍持有输出管道时，调用方仍可取消不限时的同步等待。</summary>
        [Fact]
        public void Execute_InheritedOutputPipes_ObserveCancellationAfterParentExit()
        {
            var windows = OperatingSystem.IsWindows();
            var command = windows ? "cmd.exe" : "/bin/sh";
            var arguments = windows
                ? "/d /c start /b powershell.exe -NoProfile -NonInteractive -Command Start-Sleep -Seconds 3"
                : "-c \"sleep 3 &\"";
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            stop.CancelAfter(500);
            var error = Assert.ThrowsAny<OperationCanceledException>(() =>
                ProcessHelper.Execute(command, arguments, 0, false, null, stop.Token));
            Assert.Equal(stop.Token, error.CancellationToken);
            Assert.InRange(elapsed.ElapsedMilliseconds, 400, 2_000);
        }

        /// <summary>健康命令非零退出时保留未换行的原文，任一管道超限时拒绝整份结果。</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public async Task HealthCommand_ShouldRejectOversizedStreams(bool standardError, bool asynchronous)
        {
            var windows = OperatingSystem.IsWindows();
            var command = windows ? "powershell.exe" : "/bin/sh";
            string[] arguments = windows
                ? ["-NoProfile", "-NonInteractive", "-Command", "[Console]::Out.Write('health'); exit 1"]
                : ["-c", "printf health; exit 1"];
            var token = TestContext.Current.CancellationToken;
            var result = asynchronous ? await MachineInfo.ReadHealthCommandAsync(command, arguments, token)
                : MachineInfo.ReadHealthCommand(command, arguments, token);
            Assert.Equal(HealthReadStatus.Failed, result.Status);
            Assert.Equal("health", result.Output);

            arguments[^1] = windows
                ? $"[Console]::{(standardError ? "Error" : "Out")}.Write('x' * 1048577)"
                : "head -c 1048577 /dev/zero" + (standardError ? " >&2" : "");
            var oversized = asynchronous ? await MachineInfo.ReadHealthCommandAsync(command, arguments, token)
                : MachineInfo.ReadHealthCommand(command, arguments, token);
            Assert.Equal(HealthReadStatus.Failed, oversized.Status);
            Assert.Null(oversized.Output);
        }

        /// <summary>异步健康命令在等待首个输出字符时取消，应立即结束本次采样并拒绝迟到输出。</summary>
        [Fact]
        public async Task HealthCommand_CancellationInterruptsBlockedReaders()
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var windows = OperatingSystem.IsWindows();
            var pending = MachineInfo.ReadHealthCommandAsync(windows ? "powershell.exe" : "/bin/sh",
                windows ? ["-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 15; Write-Output late"]
                    : ["-c", "sleep 15; echo late"], stop.Token);
            Assert.False(pending.IsCompleted);
            await stop.CancelAsync();
            var result = await pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(HealthReadStatus.Failed, result.Status);
            Assert.Null(result.Output);
        }

        /// <summary>
        /// 获取跨平台 echo 命令
        /// </summary>
        private static string GetEchoCommand()
        {
            return OperatingSystem.IsWindows() ? "cmd" : "/bin/echo";
        }

        private static string GetEchoArguments(string message)
        {
            return OperatingSystem.IsWindows() ? $"/c echo {message}" : message;
        }

    }
}
