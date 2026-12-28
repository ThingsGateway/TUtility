<p align="center">
  <img src="logo.svg" width="112" height="112" alt="TUtility" />
</p>

<h1 align="center">TUtility - .NET 基础工具库</h1>

<div align="center">

[![License](https://img.shields.io/badge/license-Apache%202-4EB1BA.svg)](https://www.apache.org/licenses/LICENSE-2.0.html)
[![NuGet](https://img.shields.io/nuget/v/TUtility.svg)](https://www.nuget.org/packages/TUtility)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-blue.svg)](https://dotnet.microsoft.com/)

TGateway 生态的通用基础设施、应用启动约定和编译期工具。

[中文手册](https://common.thingsgateway.cn/docs/utility/) · [English](https://common.thingsgateway.cn/en/docs/utility/) · [快速开始](https://common.thingsgateway.cn/docs/utility/quickstart/) · [API 参考](https://common.thingsgateway.cn/docs/utility/reference/) · [更新日志](https://common.thingsgateway.cn/docs/utility/changelog/) · [Changelog](https://common.thingsgateway.cn/en/docs/utility/changelog/)

</div>

## 项目简介

TUtility 面向高并发、低分配和 AOT 场景。通用功能放在 `TUtility.Core`，`TUtility` 在其基础上提供日志、ByteBlock 集成与操作结果模型。应用宿主相关能力独立放在 `TUtility.App`，分析器和源生成器也以单独包发布。

## 选择 NuGet 包

TUtility 支持 .NET 10 / 11。基础工具集中在 `TUtility.Core` 中，TExcel 和 TORM 也通过这个包使用通用功能。按项目所需的能力选择包即可。

| 需要的功能 | 安装包 | 使用指南 |
| --- | --- | --- |
| 缓存、对象池、队列、异步锁、`TimerX`、CRC、JSON | [TUtility.Core](https://www.nuget.org/packages/TUtility.Core) | [集合与缓存](https://common.thingsgateway.cn/docs/utility/collections/) · [并发](https://common.thingsgateway.cn/docs/utility/threading/) · [调度](https://common.thingsgateway.cn/docs/utility/scheduling/) |
| 在 Core 基础上使用 `OperResult<T>`、日志或 TouchSocket 的 `ByteBlock` | [TUtility](https://www.nuget.org/packages/TUtility) | [操作结果](https://common.thingsgateway.cn/docs/utility/results/) · [日志](https://common.thingsgateway.cn/docs/utility/logging/) |
| 配置加载、依赖注入、托管服务与模块化启动 | [TUtility.App](https://www.nuget.org/packages/TUtility.App) | [应用宿主](https://common.thingsgateway.cn/docs/utility/hosting/) |
| 自动激活引用的内置模块，由各模块登记自己的 `AppStartup` | [TUtility.Generator](https://www.nuget.org/packages/TUtility.Generator) | [宿主注册示例](https://common.thingsgateway.cn/docs/utility/hosting/) |
| 在编译期检查代码质量和性能 | [TUtility.Analyzer](https://www.nuget.org/packages/TUtility.Analyzer) | [诊断规则](https://common.thingsgateway.cn/docs/utility/analyzers/) |

## 快速开始

下面的控制台程序缓存设备名称，并为一段 Modbus 报文计算 CRC16。只需引用 `TUtility.Core`。

```sh
dotnet new console -n UtilityDemo -f net10.0
cd UtilityDemo
dotnet add package TUtility.Core
```

将以下代码保存为 `Program.cs`。

```csharp
using TUtility;
using TUtility.Caching;

// 设备名称在缓存中保留 60 秒。
using var cache = new MemoryCache<string, string>();
cache.Set("device:P-001", "进水泵", expire: 60);
if (cache.TryGetValue("device:P-001", out var name))
{
    Console.WriteLine(name);
}

// 只计算校验字节，保持报文正文不变。
byte[] payload = [0x01, 0x03, 0x00, 0x00, 0x00, 0x02];
var crc = CrcHelper.Crc16Only(payload.AsSpan());
Console.WriteLine(Convert.ToHexString(crc));
```

执行 `dotnet run`，控制台先显示 `进水泵`，再显示 `C40B`。结果按 Modbus 的发送顺序排列，低字节 `C4` 在前。其他报文格式见[字节转换与校验](https://common.thingsgateway.cn/docs/utility/data/)。

## 接入已有应用

如果只需要结果模型、日志和缓冲区，可在项目目录安装 `TUtility`，它会同时引入 Core。

```sh
dotnet add package TUtility
```

在可执行宿主和每个声明 `AppStartup` 子类的项目中安装应用包及生成器。新增内置模块时，只要添加项目或包引用，模块就会自动登记。宿主通过 `TUtility.App` 的 `AppStartupRunner` 统一注册服务并初始化。具体入口见[模块注册与配置](https://common.thingsgateway.cn/docs/utility/hosting/)。

```sh
dotnet add package TUtility.App
dotnet add package TUtility.Generator
```

## 核心能力

- **集合与并发**。对象池、空闲对象池、过期字典、内存缓存、`UltraMpscQueue<T>`、异步读写锁、异步自动重置事件和并发限制器。
- **调度**。Cron、同步与异步计划任务、`TimerX` 和智能触发调度器。
- **数据处理**。字节、位、BCD、CRC、编码、路径、文件、LINQ 和表达式筛选。
- **安全与序列化**。JWT、RSA、对称加密、哈希、校验算法及基于 `System.Text.Json` 的[序列化服务和常用类型转换器](https://common.thingsgateway.cn/docs/utility/serialization/)。
- **结果与日志**。`OperResult`、`OperResult<T>`、分页输入和 `PagedList<T>`，控制台与文本日志、日志读取、机器信息和运行时信息。
- **应用启动**。由源生成器完成编译期注册，按顺序加载 `AppStartup`。

## 源码导航

[Core](src/TUtility.Core) · [日志与操作结果](src/TUtility) · [应用宿主](src/TUtility.App) · [源生成器](analyzer/TUtility.Generator) · [分析器](analyzer/TUtility.Analyzer) · [测试](test/TUtility.Test) · [性能基准](benchmark/TUtility.Benchmark)

## 构建与测试

完整多目标构建需要 .NET 11 SDK。使用 .NET 10 SDK 时，在本仓库根目录执行以下命令。

```bash
dotnet build TUtility.slnx -c Release -p:OtherTargetFrameworks=net10.0
dotnet test test/TUtility.Test/TUtility.Test.csproj -c Release -p:OtherTargetFrameworks=net10.0 -p:GeneratePackageOnBuild=false
```

Release 构建会生成 NuGet 包并输出到上级 `nupkgs` 目录。

## 致谢

- [PooledAwait](https://github.com/mgravell/PooledAwait)
- [NewLife.Core](https://gitee.com/NewLifeX/X)
- [YitIdHelper](https://github.com/yitter/IdGenerator)

## 相关资源

[Gitee 源码](https://gitee.com/ThingsGateway/TUtility) · [TGateway](https://github.com/kimdiego2098/ThingsGateway) · QQ 群 605534569

## 许可证

TUtility 采用 [Apache License 2.0](LICENSE)。
