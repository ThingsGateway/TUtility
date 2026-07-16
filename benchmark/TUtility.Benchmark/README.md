# UltraMpscQueue 基准测试

该项目使用 BenchmarkDotNet 对比以下两个版本：

- `LegacyUltraMpscQueue<T>`：冻结本次优化前的实现，保留 `int[] Sequence`、全局入队/出队计数、消费者 CAS 和逐段对象分配。
- `UltraMpscQueue<T>`：直接引用 `TUtility` 生产项目中的当前实现。

## 测试场景

| 分类 | 目的 |
| --- | --- |
| `Backlog` | 只入队不消费，观察积压状态下 `byte[]` 与 `int[]` 发布标记造成的时间及保留内存差异。 |
| `RoundTrip` | 单线程完成全量入队和出队，比较基础操作成本。 |
| `SegmentReuse` | 在同一个队列中反复入队和排空，比较分段对象分配和底层 `ArrayPool` 复用成本。 |
| `Mpsc` | 八个生产者并发竞争写入，全部完成后由单消费者排空，稳定比较生产者热点、分配和锁竞争。 |

每次调用处理 `65,536` 个整数。`MemoryDiagnoser` 输出的 `Allocated` 是调用期间的托管分配量，不等同于进程工作集；`Backlog` 场景最适合观察发布标记数组的常驻容量差异。

## 运行

```powershell
dotnet run -c Release --project TUtility/benchmark/TUtility.Benchmark/TUtility.Benchmark.csproj -- --filter "*UltraMpscQueueBenchmarks*"
```

只运行单个场景时可使用类别筛选：

```powershell
dotnet run -c Release --project TUtility/benchmark/TUtility.Benchmark/TUtility.Benchmark.csproj -- --filter "*Mpsc*"
```

结果会写入当前工作目录下的 `BenchmarkDotNet.Artifacts/results`，其中 Markdown 报告适合直接用于代码评审。

## 本机实测结果

以下结果采集于 2026-07-16，环境为 Intel Core Ultra 9 285H、Windows 11、.NET 10.0.9。数值是每次处理 65,536 个整数的平均耗时与托管分配。

| 场景 | 旧版耗时 | 当前版耗时 | 当前版耗时变化 | 旧版分配 | 当前版分配 | 当前版分配变化 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 积压队列 | 918.4 us | 468.3 us | -49% | 536.23 KB | 344.22 KB | -36% |
| 八生产者竞争写入 | 6,347.7 us | 4,997.6 us | -21% | 15.97 KB | 15.21 KB | -5% |
| 单线程往返 | 1,840.3 us | 647.9 us | -65% | 14.28 KB | 13.52 KB | -5% |
| 多批次分段复用 | 1,657.8 us | 608.2 us | -63% | 14.28 KB | 13.52 KB | -5% |

结果表明 `byte[] Sequence` 对积压内存有效：发布标记本身由每槽 4 字节降至 1 字节，而包含 `int` 数据缓冲区后的总托管分配下降约 36%。删除全局计数、消费者 CAS 和生产者生命周期租约后，八生产者耗时下降约 21%，单线程往返耗时下降约 65%。

当前实现不再复用 `Segment` 对象外壳，只复用 `Buffer` 和 `Sequence` 底层数组。分段外壳继续产生少量托管分配，因此多批次场景的分配为 `13.52 KB`，但换来了更简单的回收模型，并彻底移除了生产者热路径上的生命周期原子操作。

作为对照，中间的安全对象池版本在同一台机器上曾测得 MPSC 比例约为 `1.85`，即比旧版慢约 85%；移除逐元素生命周期租约后，比例降至 `0.79`，即比旧版快约 21%。这说明为复用很小的分段外壳而在每次入队上增加原子操作，得不偿失。

本机后台负载仍会让绝对耗时出现一定波动。评估发布版本时应在空闲机器上重新运行，并优先观察同一场景内的比例、误差和标准差；本次 MPSC、单线程往返和内存方向均与实现成本变化一致。
