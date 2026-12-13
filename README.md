<p align="center">
  <img src="logo.svg" width="400" height="200" alt="TUtility Logo" />
</p>

<h1 align="center">TUtility - .NET 基础工具库</h1>

<div align="center">

[![License](https://img.shields.io/badge/license-Apache%202-4EB1BA.svg)](https://www.apache.org/licenses/LICENSE-2.0.html)
[![NuGet](https://img.shields.io/nuget/v/TUtility.svg)](https://www.nuget.org/packages/TUtility)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-blue.svg)](https://dotnet.microsoft.com/)

TGateway 生态的通用基础设施、应用启动约定和编译期工具。

</div>

开发手册：[中文](https://common.thingsgateway.cn/docs/utility/) · [English](https://common.thingsgateway.cn/en/docs/utility/) · [快速开始](https://common.thingsgateway.cn/docs/utility/quickstart/) · [API 参考](https://common.thingsgateway.cn/docs/utility/reference/) · [更新日志](https://common.thingsgateway.cn/docs/utility/changelog/) · [Changelog](https://common.thingsgateway.cn/en/docs/utility/changelog/)。

## 项目简介

TUtility 面向高并发、低分配和 AOT 场景。通用功能放在 `TUtility.Core`；`TUtility` 引用 Core，提供日志、ByteBlock 集成与操作结果模型。应用宿主相关能力独立放在 `TUtility.App`，分析器和源生成器也以单独包发布。

## 核心能力

- 结果模型：`OperResult`、`OperResult<T>`、分页输入和 `PagedList<T>`。
- 高性能集合：对象池、空闲对象池、过期字典、内存缓存和 `UltraMpscQueue<T>`。
- 并发工具：异步读写锁、异步自动重置事件、并发限制器和等待锁。
- 调度能力：Cron、同步/异步计划任务、`TimerX` 和智能触发调度器。
- 数据处理：字节、位、BCD、CRC、编码、路径、文件、LINQ 和表达式筛选辅助工具。
- 安全能力：JWT、RSA、对称加密、哈希和校验算法。
- 序列化：基于 `System.Text.Json` 的统一服务、上下文和常用类型转换器。
- 日志与运行信息：控制台/文本日志、日志读取、机器信息和运行时环境辅助。
- 应用启动：按顺序加载 `AppStartup`，由源生成器完成编译期注册。

## 安装

当前源码目标为 .NET 10 / 11。按需要选择包，无需为了通用工具引入应用宿主：

只使用核心工具：

```bash
dotnet add package TUtility.Core
```

需要日志、ByteBlock 或操作结果模型：

```bash
dotnet add package TUtility
```

`TExcel` 和 `TORM` 的工具库依赖为 `TUtility.Core`。通用工具的命名空间为 `TUtility`；`Runtime.TickCount64`、缓存、对象池和定时调度均可独立使用。

需要模块化应用启动和配置能力：

```bash
dotnet add package TUtility.App
dotnet add package TUtility.Generator
```

需要编译期诊断：

```bash
dotnet add package TUtility.Analyzer
```

## 项目组成

| 模块 | 路径 | 说明 |
| --- | --- | --- |
| `TUtility.Core` | `src/TUtility.Core` | 通用类型、集合、缓存、异步原语、调度、机器信息和 JSON |
| `TUtility` | `src/TUtility` | 引用 Core，提供日志、ByteBlock 集成、`IOperResult` 和操作结果实现 |
| `TUtility.App` | `src/TUtility.App` | 模块化启动、配置加载、托管服务与应用选项 |
| `TUtility.Analyzer` | `analyzer/TUtility.Analyzer` | 编译期代码质量和性能诊断 |
| `TUtility.Generator` | `analyzer/TUtility.Generator` | `AppStartup` 编译期发现与启动代码生成 |
| 自动化测试 | `test/TUtility.Test` | 核心集合、并发、安全、转换和调度测试 |
| 性能测试 | `benchmark/TUtility.Benchmark` | BenchmarkDotNet 基准项目 |

## 项目结构

```text
TUtility/
|-- analyzer/
|   |-- TUtility.Analyzer/
|   `-- TUtility.Generator/
|-- src/
|   |-- TUtility.Core/
|   |-- TUtility/
|   `-- TUtility.App/
|-- test/TUtility.Test/
|-- benchmark/TUtility.Benchmark/
|-- Directory.Build.props
`-- TUtility.slnx
```

## 构建与测试

在本仓库根目录执行。完整多目标构建需要 .NET 11 SDK；以下命令将目标限定为 .NET 10，可使用 .NET 10 SDK：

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

- 官方文档：https://common.thingsgateway.cn/docs/utility/
- Gitee：https://gitee.com/ThingsGateway/TUtility
- GitHub：https://github.com/kimdiego2098/ThingsGateway
- QQ 群：605534569

## 许可证

本项目使用 [Apache-2.0](LICENSE) 协议。
