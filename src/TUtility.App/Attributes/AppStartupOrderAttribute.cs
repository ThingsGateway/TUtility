//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility;

/// <summary>
/// 指定 <see cref="AppStartup"/> 子类的执行顺序特性。
/// <para>
/// 当 <see cref="AppStartup"/> 子类定义在引用的程序集中时，
/// 源生成器无法解析其 <c>Order</c> 属性的表达式体，因此需要使用此特性来标注执行顺序。
/// </para>
/// <para>
/// 对于当前项目中定义的 <see cref="AppStartup"/> 子类，可以使用此特性或直接重写 <c>Order</c> 属性。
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
