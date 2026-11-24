namespace TUtility;

/// <summary>Linux glibc 空闲页归还回执，工作集变化包含并发分配影响。</summary>
public sealed record NativeMemoryTrimResult(
    HealthReadStatus Status, bool? PagesReleased, long? BeforeWorkingSetBytes, long? AfterWorkingSetBytes,
    NativeAllocatorSnapshot BeforeAllocator, NativeAllocatorSnapshot AfterAllocator);
