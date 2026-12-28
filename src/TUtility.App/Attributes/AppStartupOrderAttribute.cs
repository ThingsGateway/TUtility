

namespace TUtility;

/// <summary>
/// 指定 <see cref="AppStartup"/> 子类的执行顺序特性。
/// <para>
/// 特性值优先于实例的 <see cref="AppStartup.Order"/>，未标注时按实际属性值排序。
/// </para>
/// </summary>
/// <example>
/// <code>
/// [AppStartupOrder(100)]
/// public class MyStartup : AppStartup
/// {
///     public override int Order => 100;
///     public override void ConfigureServices(IServiceCollection services) { }
///     public override void Configure(IServiceProvider serviceProvider) { }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class AppStartupOrderAttribute : Attribute
{
    /// <summary>
    /// 获取执行顺序值。
    /// <para>值越大越先执行，默认为 0。</para>
    /// </summary>
    public int Order { get; }

    /// <summary>
    /// 初始化 <see cref="AppStartupOrderAttribute"/> 特性。
    /// </summary>
    /// <param name="order">执行顺序值，值越大越先执行。</param>
    public AppStartupOrderAttribute(int order)
    {
        Order = order;
    }
}
