using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

using TUtility.StringExtension;
//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility.Extension;

/// <summary>
/// 排序顺序。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SortOrder>))]
public enum SortOrder
{
    /// <summary>未设置</summary>
    Unset,
    /// <summary>升序</summary>
    Asc,
    /// <summary>降序</summary>
    Desc
}
static class SortHelper<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>
{
    // 缓存委托，Key = (Type, 属性名)
    private static readonly ExpiringDictionary<(Type, string), Func<TItem, object>> _propertyCache = new(60 * 60);

    /// <summary>
    /// 高性能多字段、多级属性排序
    /// </summary>
    public static IEnumerable<TItem> Sort(IEnumerable<TItem> items, List<string> sortList)
    {
        IOrderedEnumerable<TItem>? ordered = null;

        for (int i = 0; i < sortList.Count; i++)
        {
            string text = sortList[i];
            string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            SortOrder sortOrder = SortOrder.Asc;
            string propertyName = text;

            if (array.Length == 2)
            {
                propertyName = array[0];
                if (array[1].Equals("desc", StringComparison.OrdinalIgnoreCase))
                    sortOrder = SortOrder.Desc;
            }

            var keySelector = SortHelper<TItem>.GetPropertyFunc(propertyName);

            if (i == 0)
            {
                ordered = (sortOrder == SortOrder.Desc)
                    ? items.OrderByDescending(keySelector)
                    : items.OrderBy(keySelector);
            }
            else
            {
                ordered = (sortOrder == SortOrder.Desc)
                    ? ordered!.ThenByDescending(keySelector)
                    : ordered!.ThenBy(keySelector);
            }
        }

        return ordered ?? items;
    }

    /// <summary>
    /// 获取属性委托，支持多级属性，如 Address.City
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "属性链通过反射获取，运行时可用")]
    private static Func<TItem, object> GetPropertyFunc(string propertyName)
    {
        var key = (typeof(TItem), propertyName);
        if (_propertyCache.TryGetValue(key, out var del))
            return del;

        var properties = new List<PropertyInfo>();
        Type currentType = typeof(TItem);
        foreach (var name in propertyName.Split('.'))
        {
            var propInfo = currentType.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)
                           ?? throw new NotSupportedException($"Property {name} not found on {currentType.Name}");
            properties.Add(propInfo);
            currentType = propInfo.PropertyType;
        }

        Func<TItem, object> lambda;

        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            lambda = CreateLambdaByExpression(properties);
        }
        else
        {
            lambda = item =>
            {
                object? current = item;
                for (int i = 0; i < properties.Count; i++)
                {
                    var prop = properties[i];
                    current = prop.GetValueFast(current);
                    if (i == properties.Count - 1)
                    {
                        if (prop.PropertyType == typeof(object))
                        {
                            current = current.ToString();
                        }
                    }
                }
                return current!;
            };
        }

        _propertyCache.AddOrUpdate(key, lambda, (a, b) => lambda);
        return lambda;
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "elementType来自表达式树中已知的静态类型")]
    private static Func<TItem, object> CreateLambdaByExpression(List<PropertyInfo> properties)
    {
        ParameterExpression param = Expression.Parameter(typeof(TItem), "x");
        Expression body = param;

        foreach (var prop in properties)
        {
            body = Expression.Property(body, prop);
        }

        // 如果最终属性声明类型是 object
        if (body.Type == typeof(object))
        {
            body = Expression.Call(
                typeof(Convert),
                nameof(Convert.ToString),
                Type.EmptyTypes,
                body);
        }

        return Expression
            .Lambda<Func<TItem, object>>(
                Expression.Convert(body, typeof(object)),
                param)
            .Compile();
    }



}
public static partial class LambdaExtensions
{

    /// <summary>
    /// 高性能多字段、多级属性排序
    /// </summary>
    public static IEnumerable<TItem> Sort<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this IEnumerable<TItem> items, List<string> sortList)
    {
        return SortHelper<TItem>.Sort(items, sortList);
    }



    /// <summary>
    /// 根据名称获取属性信息。
    /// </summary>
    /// <param name="type">类型。</param>
    /// <param name="propertyName">属性名。</param>
    /// <returns>属性信息。</returns>
    public static PropertyInfo? GetPropertyByName([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] this Type type, string propertyName)
    {
        return type.GetRuntimeProperties().FirstOrDefault((PropertyInfo p) => p.Name.EqualIgnoreCase(propertyName));
    }

    private static Expression<Func<TItem, TKey>> GetPropertyLambda<TItem, TKey>(PropertyInfo pi)
    {
        ParameterExpression parameterExpression = Expression.Parameter(typeof(TItem));
        return Expression.Lambda<Func<TItem, TKey>>(Expression.Property(parameterExpression, pi), new ParameterExpression[1] { parameterExpression });
    }

}