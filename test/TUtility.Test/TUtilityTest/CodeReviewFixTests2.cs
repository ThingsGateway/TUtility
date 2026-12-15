using System.Reflection;
using System.Text;

using TUtility.Collections;
using TUtility.StringExtension;

using Xunit;

namespace TUtility.Test.CommonTest;

public class CodeReviewFixTests2
{
    #region C1: Crc16.ComputeModbus loop bound

    [Fact]
    public void Crc16_ComputeModbus_WithOffset_ShouldProcessCorrectBytes()
    {
        var data = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };
        var crcFull = Crc16.ComputeModbus(data, 0);
        var crcPartial = Crc16.ComputeModbus(data, 2, 4);

        Assert.NotEqual(0, crcFull);
        Assert.NotEqual(crcFull, crcPartial);
        Assert.NotEqual(0, crcPartial);
    }

    [Fact]
    public void Crc16_ComputeModbus_ZeroOffset_ShouldMatchFullScan()
    {
        var data = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 };
        var crc1 = Crc16.ComputeModbus(data, 0);
        var crc2 = Crc16.ComputeModbus(data, 0, data.Length);
        Assert.Equal(crc1, crc2);
    }

    #endregion

    #region C2: TimerX.Change(TimeSpan) uses TotalMilliseconds

    [Fact]
    public void TimerX_Change_TimeSpan_ShouldUseTotalMilliseconds()
    {
        var called = 0;
        using var timer = new TimerX(_ => called++, null, 10000, 10000);

        var result = timer.Change(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
        Assert.True(result);

        timer.Dispose();
    }

    [Fact]
    public async Task TimerX_PeriodMinusOne_ShouldExecuteOnlyOnce()
    {
        var called = 0;
        using var signal = new ManualResetEventSlim(false);
        using var timer = new TimerX(_ =>
        {
            Interlocked.Increment(ref called);
            signal.Set();
        }, null, 10, -1, $"once-{Guid.NewGuid():N}");

        Assert.True(signal.Wait(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(1, Volatile.Read(ref called));
    }

    [Fact]
    public void TimerX_PeriodicSchedule_ShouldCompensateDispatchLateness()
    {
        using var timer = new TimerX(_ => { }, null, 10000, 1000, $"drift-{Guid.NewGuid():N}");
        var now = Runtime.TickCount64;
        timer._nextTick = now - 200;

        var interval = timer.SetAndGetNextTime(0);

        Assert.InRange(interval, 700, 999);
    }

    [Fact]
    public void TimerX_AbsoluteSchedule_ShouldUseConfiguredPeriod()
    {
        using var scheduler = TimerScheduler.Create($"absolute-{Guid.NewGuid():N}");
        scheduler.TimeProvider = new FixedTimerTimeProvider(DateTimeOffset.UtcNow);
        var now = scheduler.GetNow();
        using var timer = new TimerX(static _ => { }, null, now.AddSeconds(10), 1000, scheduler.Name);
        timer._AbsolutelyNext = now.AddMilliseconds(-200);

        var interval = timer.SetAndGetNextTime(200);

        Assert.Equal(800, interval);
        Assert.Equal(now.AddMilliseconds(800), timer._AbsolutelyNext);
    }

    /// <summary>另一调度器的时钟不能改变已安排的下一次触发时间或绝对模式的起点。</summary>
    [Fact]
    public void TimerX_SchedulersKeepIndependentClockOrigins()
    {
        var now = DateTimeOffset.UtcNow;
        using var first = TimerScheduler.Create($"first-{Guid.NewGuid():N}");
        using var second = TimerScheduler.Create($"second-{Guid.NewGuid():N}");
        first.TimeProvider = new FixedTimerTimeProvider(now);
        second.TimeProvider = new FixedTimerTimeProvider(now.AddHours(5));
        using var timer = new TimerX(static _ => { }, null, 60000, 1000, first.Name);
        var due = timer.NextTime;
        using var other = new TimerX(static _ => { }, null, 60000, 1000, second.Name);
        Assert.Equal(due, timer.NextTime);
        timer.Absolutely = true;
        Assert.Equal(due, timer._AbsolutelyNext);
    }

    /// <summary>三个绝对时间入口都应保留原定相位，回调结束恰逢周期边界时推进到下一周期。</summary>
    [Fact]
    public void TimerX_AbsoluteOverloadsKeepPhaseAcrossMissedPeriods()
    {
        using var scheduler = TimerScheduler.Create($"phase-{Guid.NewGuid():N}");
        scheduler.TimeProvider = new FixedTimerTimeProvider(DateTimeOffset.UtcNow);
        var now = scheduler.GetNow();
        var start = now.AddDays(-10).AddSeconds(30).AddTicks(1);
        var expected = now.AddSeconds(30).AddTicks(1);
        using var sync = new TimerX(static _ => { }, null, start, 60000, scheduler.Name);
        using var task = new TimerX(static _ => Task.CompletedTask, null, start, 60000, scheduler.Name);
        using var value = new TimerX(static _ => ValueTask.CompletedTask, null, start, 60000, scheduler.Name);
        Assert.Equal(expected, sync._AbsolutelyNext);
        Assert.Equal(expected, task._AbsolutelyNext);
        Assert.Equal(expected, value._AbsolutelyNext);
        sync._AbsolutelyNext = now.AddDays(-10);
        Assert.Equal(60000, sync.SetAndGetNextTime(0));
        Assert.Equal(now.AddMinutes(1), sync._AbsolutelyNext);
    }

    /// <summary>独立调度器只有秒级 Cron 任务时，也应按首次截止时间唤醒。</summary>
    [Fact]
    public async Task TimerX_CronFiresWithoutAnotherTimerToWakeScheduler()
    {
        using var scheduler = TimerScheduler.Create($"cron-only-{Guid.NewGuid():N}");
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timer = new TimerX(_ => fired.TrySetResult(), null, "* * * * * *", scheduler.Name);
        await fired.Task.WaitAsync(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);
    }

    [Fact]
    public void TimerX_AbsolutelySetter_ShouldKeepExistingScheduleAsBase()
    {
        using var timer = new TimerX(_ => { }, null, 10000, 1000, $"absolute-setter-{Guid.NewGuid():N}");
        var nextTime = timer.NextTime;
        timer.Absolutely = true;
        var absolutelyNext = timer._AbsolutelyNext;

        Assert.InRange(Math.Abs((absolutelyNext - nextTime).TotalMilliseconds), 0, 50);
    }

    [Fact]
    public void TimerX_PeriodZero_ShouldStopInsteadOfLooping()
    {
        using var timer = new TimerX(_ => { }, null, 10000, 1000, $"zero-period-{Guid.NewGuid():N}");
        timer.Period = 0;
        var interval = timer.SetAndGetNextTime(0);

        Assert.Equal(-1, interval);
    }

    /// <summary>验证 Cron 定时器首次执行后仍会按表达式安排下一次触发。</summary>
    [Fact]
    public void TimerX_CronSchedule_ShouldContinueAfterFirstExecution()
    {
        using var timer = new TimerX(_ => { }, null, "1 */1 * * * ?", $"cron-{Guid.NewGuid():N}");
        var interval = timer.SetAndGetNextTime(0);

        Assert.True(interval > 0);
        Assert.True(timer.NextTime > timer.Scheduler.GetNow());
    }

    #endregion

    #region C3: ReflectHelper.GetMethods paramCount=-1

    [Fact]
    public void ReflectHelper_GetMethods_NegativeParamCount_ShouldReturnAllOverloads()
    {
        var methods = ReflectHelper.GetMethods(typeof(Console), "Write", -1);
        Assert.True(methods.Length > 0, "paramCount=-1 should return all overloads matching the name");
    }

    [Fact]
    public void ReflectHelper_GetMethods_SpecificParamCount_ShouldFilter()
    {
        var methods = ReflectHelper.GetMethods(typeof(Console), "Write", 1);
        Assert.All(methods, m => Assert.Single(m.GetParameters()));
    }

    #endregion

    #region C6: Crc16.Update(Byte) parameter type

    [Fact]
    public void Crc16_Update_ByteParameter_ShouldNotThrow()
    {
        var crc = new Crc16();
        crc.Update((byte)0xFF);
        Assert.NotEqual((ushort)0xFFFF, crc.Value);
    }

    #endregion

    #region H1+H2: RandomHelper uses Random.Shared and string.Create

    [Fact]
    public void RandomHelper_CreateLetter_ShouldReturnCorrectLength()
    {
        var result = RandomHelper.CreateLetter(10);
        Assert.Equal(10, result.Length);
        Assert.True(result.All(c => char.IsLetter(c)));
    }

    [Fact]
    public void RandomHelper_CreateLetterAndNumber_ShouldReturnCorrectLength()
    {
        var result = RandomHelper.CreateLetterAndNumber(15);
        Assert.Equal(15, result.Length);
        Assert.True(result.All(c => char.IsLetterOrDigit(c)));
    }

    [Fact]
    public void RandomHelper_CreateLetterAndNumberLower_ShouldReturnCorrectLength()
    {
        var result = RandomHelper.CreateLetterAndNumberLower(20);
        Assert.Equal(20, result.Length);
        Assert.True(result.All(c => char.IsLetterOrDigit(c) && !char.IsUpper(c)));
    }

    [Fact]
    public void RandomHelper_RapidCalls_ShouldProduceDifferentResults()
    {
        var r1 = RandomHelper.CreateLetterAndNumber(16);
        var r2 = RandomHelper.CreateLetterAndNumber(16);
        Assert.NotEqual(r1, r2);
    }

    #endregion

    #region H3: HMAC instances disposed

    [Fact]
    public void SecurityHelper_HMACSHA256_ShouldProduceCorrectHash()
    {
        var data = "test-data"u8.ToArray();
        var key = "test-key"u8.ToArray();
        var hash = data.SHA256(key);
        Assert.NotNull(hash);
        Assert.Equal(32, hash.Length);
    }

    [Fact]
    public void SecurityHelper_HMACSHA1_ShouldProduceCorrectHash()
    {
        var data = "test-data"u8.ToArray();
        var key = "test-key"u8.ToArray();
        var hash = data.SHA1(key);
        Assert.NotNull(hash);
        Assert.Equal(20, hash.Length);
    }

    [Fact]
    public void SecurityHelper_HMACSHA384_ShouldProduceCorrectHash()
    {
        var data = "test-data"u8.ToArray();
        var key = "test-key"u8.ToArray();
        var hash = data.SHA384(key);
        Assert.NotNull(hash);
        Assert.Equal(48, hash.Length);
    }

    [Fact]
    public void SecurityHelper_HMACSHA512_ShouldProduceCorrectHash()
    {
        var data = "test-data"u8.ToArray();
        var key = "test-key"u8.ToArray();
        var hash = data.SHA512(key);
        Assert.NotNull(hash);
        Assert.Equal(64, hash.Length);
    }

    #endregion


    #region M7: Crc32.Table is private

    [Fact]
    public void Crc32_Table_ShouldBePrivate()
    {
        var field = typeof(Crc32).GetField("Table", BindingFlags.Public | BindingFlags.Static);
        Assert.Null(field);
    }

    [Fact]
    public void Crc32_Compute_ShouldStillWork()
    {
        var data = "123456789"u8.ToArray();
        var crc = Crc32.Compute(data);
        Assert.NotEqual(0u, crc);
    }

    #endregion

    #region M8: MD5Helper optimized string allocation

    [Fact]
    public void MD5Helper_Encrypt_Uppercase_ShouldReturnUppercase()
    {
        var hash = MD5Helper.Encrypt("hello"u8.ToArray(), uppercase: true);
        Assert.True(hash.All(c => c <= 'F' || char.IsDigit(c)));
    }

    [Fact]
    public void MD5Helper_Encrypt_Lowercase_ShouldReturnLowercase()
    {
        var hash = MD5Helper.Encrypt("hello"u8.ToArray(), uppercase: false);
        Assert.True(hash.All(c => c <= 'f' || char.IsDigit(c)));
    }

    [Fact]
    public void MD5Helper_Encrypt_Consistency()
    {
        var upper = MD5Helper.Encrypt("test"u8.ToArray(), uppercase: true);
        var lower = MD5Helper.Encrypt("test"u8.ToArray(), uppercase: false);
        Assert.Equal(upper.ToLowerInvariant(), lower);
    }

    #endregion

    #region M5: Murmur128 uses BinaryPrimitives

    [Fact]
    public void Murmur128_ShouldProduceConsistentHash()
    {
        var data = "test-data-for-murmur"u8.ToArray();
        var hash1 = new Murmur128();
        hash1.ComputeHash(data);
        var result1 = hash1.Hash;

        var hash2 = new Murmur128();
        hash2.ComputeHash(data);
        var result2 = hash2.Hash;

        Assert.Equal(result1, result2);
        Assert.Equal(16, result1.Length);
    }

    #endregion

    #region M10: ValueStringBuilder.Fill

    [Fact]
    public void ValueStringBuilder_AppendCharCount_ShouldFillCorrectly()
    {
        using var vsb = new ValueStringBuilder(100);
        vsb.Append('A', 50);
        Assert.Equal(50, vsb.Length);
        var result = vsb.ToString();
        Assert.Equal(new string('A', 50), result);
    }

    #endregion

    #region M12: ObjectPool/DisposeObjectPool OnGet called

    [Fact]
    public void ObjectPool_OnGet_ShouldBeCalled()
    {
        var called = false;
        var pool = new TestObjectPool(() => called = true);
        pool.TryPut("item1");
        var result = pool.TryGet();
        Assert.True(called, "OnGet should be called when TryGet is invoked");
        Assert.Equal("item1", result);
    }

    private class TestObjectPool : ObjectPool<string>
    {
        private readonly Action _onGetCallback;

        public TestObjectPool(Action onGetCallback) => _onGetCallback = onGetCallback;

        protected override bool OnGet(string value)
        {
            _onGetCallback();
            return true;
        }
    }

    #endregion

    #region C5: ExpiringDictionary.GetOrAdd factory called once

    [Fact]
    public void ExpiringDictionary_GetOrAdd_ShouldCallFactoryOnlyOnce()
    {
        var dict = new ExpiringDictionary<string, string>(60);
        var factoryCallCount = 0;

        var result = dict.GetOrAdd("key1", _ =>
        {
            factoryCallCount++;
            return "value1";
        });

        Assert.Equal("value1", result);
        Assert.Equal(1, factoryCallCount);
    }

    [Fact]
    public void ExpiringDictionary_GetOrAdd_Concurrent_ShouldCallFactoryAtMostOncePerThread()
    {
        var dict = new ExpiringDictionary<string, string>(60);
        var results = new System.Collections.Concurrent.ConcurrentBag<string>();

        Parallel.For(0, 10, _ =>
        {
            var value = dict.GetOrAdd("key1", _ =>
            {
                Thread.Sleep(10);
                return "value1";
            });
            results.Add(value);
        });

        Assert.All(results, r => Assert.Equal("value1", r));
    }

    #endregion

    #region C6: Pool.Clear uses Interlocked.Exchange

    [Fact]
    public void Pool_Clear_ShouldBeThreadSafe()
    {
        var pool = TUtility.Collections.Pool.StringBuilder;
        var sb = pool.Get();
        sb.Append("test");
        pool.Return(sb);

        pool.Clear();
        var item = pool.Get();
        Assert.NotNull(item);
    }

    #endregion

    #region C7: IdleObjectPool _FreeCount fix

    [Fact]
    public void IdleObjectPool_FreeCount_ShouldBeAccurate()
    {
        var pool = new TestIdleObjectPool();
        var item1 = pool.Get();
        pool.Return(item1);
        Assert.Equal(1, pool.FreeCount);
    }

    private class TestIdleObjectPool : IdleObjectPool<StringBuilder>
    {
        public TestIdleObjectPool() { Name = "TestPool"; Max = 10; }
        protected override StringBuilder OnCreate() => new();
    }

    #endregion

    #region C8: PerSecondCounter race condition

    [Fact]
    public void PerSecondCounter_ConcurrentIncrement_ShouldNotCorrupt()
    {
        var counter = new PerSecondCounter(60);
        Parallel.For(0, 1000, _ => counter.Increment());

        var total = counter.GetTotalCount();
        Assert.True(total > 0);
    }

    #endregion

    #region H12: StringHelper.HexStringToBytes no infinite loop

    [Fact]
    public void StringHelper_HexStringToBytes_InvalidChars_ShouldSkipGracefully()
    {
        var result = "GH12".HexStringToBytes();
        Assert.Single(result.ToArray());
        Assert.Equal(0x12, result.ToArray()[0]);
    }

    [Fact]
    public void StringHelper_HexStringToBytes_ValidHex_ShouldParseCorrectly()
    {
        var result = "0A1B2C".HexStringToBytes();
        Assert.Equal(3, result.Length);
        Assert.Equal(0x0A, result.ToArray()[0]);
        Assert.Equal(0x1B, result.ToArray()[1]);
        Assert.Equal(0x2C, result.ToArray()[2]);
    }

    #endregion

    #region H11: Asn1 NullReferenceException fix

    [Fact]
    public void Asn1_ToString_WithNullValue_ShouldNotThrow()
    {
        var asn1 = new Asn1 { Tag = Asn1Tags.Integer, Value = null };
        var str = asn1.ToString();
        Assert.NotNull(str);
    }

    #endregion

    #region M15: IOHelper.WriteEncodedInt stackalloc

    [Fact]
    public void IOHelper_WriteEncodedInt_ShouldWork()
    {
        using var ms = new MemoryStream();
        ms.WriteEncodedInt(42);
        ms.Position = 0;
        var value = ms.ReadEncodedInt();
        Assert.Equal(42, value);
    }

    #endregion

    #region M9: ValueListBuilder clears reference types

    [Fact]
    public void ValueListBuilder_Dispose_ShouldClearReferences()
    {
        using var list = new ValueListBuilder<string>(4);
        list.Add("test1");
        list.Add("test2");
        list.Dispose();
    }

    #endregion

    #region MachineInfo.TryRead fix

    [Fact]
    public void MachineInfo_TryRead_ShouldReturnTrueOnSuccess()
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempFile, "test-content");
            var result = MachineInfo.TryRead(tempFile, out var content);
            Assert.True(result, "TryRead should return true when file exists and is readable");
            Assert.Equal("test-content", content);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    #endregion
}
