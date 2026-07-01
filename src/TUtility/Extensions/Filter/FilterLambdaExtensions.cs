using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using TUtility.Json.Extension;
//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility.Extension;


/// <summary>
/// Lambda 表达式扩展类。
/// </summary>
public static partial class LambdaExtensions
{
    /// <summary>
    /// <para lang="zh">Expression 统一 node 变量</para>
    /// <para lang="en">Expression unified node variable</para>
    /// </summary>
    /// <param name="parameter"></param>
    private class ComboExpressionVisitor(ParameterExpression parameter) : ExpressionVisitor
    {
        /// <summary>
        /// <inheritdoc/>
        /// <para lang="en"><inheritdoc/></para>
        /// </summary>
        /// <param name="p"></param>
        /// <returns></returns>
        protected override Expression VisitParameter(ParameterExpression p) => parameter;
    }
    /// <summary>
    /// <para lang="zh">指定 ConditionalModel 获取委托</para>
    /// <para lang="en">Specify ConditionalModel to get delegate</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="filter"></param>
    public static Func<TItem, bool> GetFilterFunc<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this ConditionalModel filter) => filter.GetFilterFunc<TItem>(null);

    /// <summary>
    /// <para lang="zh">指定 ConditionalModel 获取委托</para>
    /// <para lang="en">Specify ConditionalModel to get delegate</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="filter"></param>
    /// <param name="comparison">
    /// <para lang="zh"><see cref="StringComparison"/> 实例，此方法不支持 EFCore Where 查询</para>
    /// <para lang="en"><see cref="StringComparison"/> instance, this method does not support EFCore Where query</para>
    /// </param>
    public static Func<TItem, bool> GetFilterFunc<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this ConditionalModel filter, StringComparison? comparison = null) => filter?.GetFilterLambda<TItem>(comparison).Compile();

    /// <summary>
    /// <para lang="zh">指定 ConditionalModel 获取 Lambda 表达式</para>
    /// <para lang="en">Specify ConditionalModel to get Lambda expression</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="filter"></param>
    public static Expression<Func<TItem, bool>> GetFilterLambda<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this ConditionalModel filter) => filter.GetFilterLambda<TItem>(null);

    /// <summary>
    /// <para lang="zh">指定 ConditionalModel 获取 Lambda 表达式</para>
    /// <para lang="en">Specify ConditionalModel to get Lambda expression</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="filter"></param>
    /// <param name="comparison"><para lang="zh"><see cref="StringComparison"/> 实例，此方法不支持 EFCore Where 查询</para><para lang="en"><see cref="StringComparison"/> instance, this method does not support EFCore Where query</para></param>
    public static Expression<Func<TItem, bool>> GetFilterLambda<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this ConditionalModel filter, StringComparison? comparison = null)
    {
        if (filter == null) return null;
        var express = new List<Expression<Func<TItem, bool>>>();
        if (filter.ConditionalModels.Count > 0)
        {
            express.AddRange(filter.ConditionalModels.Select(f => f.ConditionalModels.Count > 0
                ? f.ConditionalModels.GetFilterLambda<TItem>(f.WhereType, comparison)
                : f.GetInnerFilterLambda<TItem>(comparison)));
        }
        else
        {
            express.Add(filter.GetInnerFilterLambda<TItem>(comparison));
        }
        return express.ExpressionAndLambda(filter.WhereType);
    }

    /// <summary>
    /// <para lang="zh">指定 IFilter 集合获取 Lambda 表达式</para>
    /// <para lang="en">Specify IFilter collection to get Lambda expression</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="filters"></param>
    /// <param name="logic"></param>
    /// <param name="comparison"><para lang="zh"><see cref="StringComparison"/> 实例</para><para lang="en"><see cref="StringComparison"/> instance</para></param>
    private static Expression<Func<TItem, bool>> GetFilterLambda<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this IEnumerable<ConditionalModel> filters, WhereType logic, StringComparison? comparison = null)
    {
        var express = filters.Select(filter => filter.ConditionalModels.Count > 0
                ? filter.ConditionalModels.GetFilterLambda<TItem>(filter.WhereType, comparison)
                : filter.GetInnerFilterLambda<TItem>(comparison))
            .ToList();
        return express.ExpressionAndLambda(logic);
    }

    /// <summary>
    /// <para lang="zh">表达式取 and 逻辑操作方法</para>
    /// <para lang="en">Expression get and logic operation method</para>
    /// </summary>
    /// <typeparam name="TItem"></typeparam>
    /// <param name="expressions"></param>
    /// <param name="logic"></param>
    private static Expression<Func<TItem, bool>> ExpressionAndLambda<TItem>(this IEnumerable<Expression<Func<TItem, bool>>> expressions, WhereType logic)
    {
        Expression<Func<TItem, bool>>? ret = null;
        var exp_p = Expression.Parameter(typeof(TItem));
        var visitor = new ComboExpressionVisitor(exp_p);

        foreach (var exp in expressions)
        {
            if (ret == null)
            {
                ret = exp;
                continue;
            }

            var left = visitor.Visit(ret.Body);
            var right = visitor.Visit(exp.Body);
            ret = logic == WhereType.And
                ? Expression.Lambda<Func<TItem, bool>>(Expression.AndAlso(left, right), exp_p)
                : Expression.Lambda<Func<TItem, bool>>(Expression.OrElse(left, right), exp_p);
        }
        return ret ?? (r => true);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    private static Expression<Func<TItem, bool>> GetInnerFilterLambda<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TItem>(this ConditionalModel filter, StringComparison? comparison = null)
    {
        Expression<Func<TItem, bool>> ret = t => true;
        var type = typeof(TItem);
        if (!string.IsNullOrEmpty(filter.FieldName) && (filter.FieldValue != null || filter.ConditionalType is ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot))
        {
            ret = filter.FieldName.Contains('.') ? GetComplexFilterExpression() : GetSimpleFilterExpression();
        }
        return ret;

        Expression<Func<TItem, bool>> GetSimpleFilterExpression()
        {
            var prop = typeof(TItem).GetPropertyByName(filter.FieldName) ?? throw new InvalidOperationException($"the model {type.Name} not found the property {filter.FieldName}");
            var parameter = Expression.Parameter(type);
            var fieldExpression = Expression.Property(parameter, prop);
            ret = filter.GetFilterExpression<TItem>(prop, fieldExpression, parameter, comparison);
            return ret;
        }

        Expression<Func<TItem, bool>> GetComplexFilterExpression()
        {
            Expression<Func<TItem, bool>> ret = t => true;
            var propertyNames = filter.FieldName.Split('.');
            PropertyInfo? prop = null;
            Expression? fieldExpression = null;
            var parameter = Expression.Parameter(type);
            foreach (var name in propertyNames)
            {
                if (prop == null)
                {
                    prop = typeof(TItem).GetPropertyByName(name) ?? throw new InvalidOperationException($"the model {type.Name} not found the property {name}");
                    fieldExpression = Expression.Property(parameter, prop);
                }
                else
                {
                    prop = prop.PropertyType.GetPropertyByName(name) ?? throw new InvalidOperationException($"the model {prop.PropertyType.Name} not found the property {name}");
                    fieldExpression = Expression.Property(fieldExpression, prop);
                }
            }

            if (fieldExpression != null)
            {
                ret = filter.GetFilterExpression<TItem>(prop, fieldExpression, parameter, comparison);
            }
            return ret;
        }
    }

    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    private static Expression<Func<TItem, bool>> GetFilterExpression<TItem>(this ConditionalModel filter, PropertyInfo? prop, Expression fieldExpression, ParameterExpression parameter, StringComparison? comparison = null)
    {
        var isNullable = false;
        var eq = fieldExpression;

        if (prop != null)
        {
            // <para lang="zh">可为空类型转化为具体类型</para>
            // <para lang="en">Nullable type converted to specific type</para>
            if (prop.PropertyType.IsGenericType && prop.PropertyType.GetGenericTypeDefinition() == typeof(Nullable<>))
            {
                isNullable = true;
                eq = Expression.Convert(fieldExpression, prop.PropertyType.GenericTypeArguments[0]);
            }
            // <para lang="zh">处理类型不一致的情况</para>
            // <para lang="en">Handle inconsistent types</para>
            if (filter.FieldValue != null && (filter.FieldValue is string || filter.FieldValue is JsonElement) && filter.ConditionalType is not (ConditionalType.Custom or ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot))
            {
                var json = filter.FieldValue is JsonElement je ? je.GetRawText() : filter.FieldValue.ObjectToString();
                var actualType = isNullable ? prop.PropertyType.GenericTypeArguments[0] : prop.PropertyType;
                switch (filter.ConditionalType)
                {
                    case ConditionalType.In:
                    case ConditionalType.NotIn:
                    case ConditionalType.Range:
                    case ConditionalType.RangeDate:
                        filter.FieldValue = json.FromSystemTextJsonString(typeof(List<>).MakeGenericType(actualType));
                        break;
                    case ConditionalType.InLike:
                        filter.FieldValue = json.FromSystemTextJsonString<List<string>>()!;
                        break;
                    default:
                        if (prop.PropertyType != filter.FieldValue.GetType())
                        {
                            filter.FieldValue = json.FromSystemTextJsonString(actualType);
                        }
                        break;
                }
            }
            else if (filter.FieldValue != null)
            {
                var actualType = isNullable ? prop.PropertyType.GenericTypeArguments[0] : prop.PropertyType;

                if (filter.FieldValue is System.Collections.IEnumerable enumerable &&
                    filter.ConditionalType is ConditionalType.In or ConditionalType.NotIn or ConditionalType.Range or ConditionalType.RangeDate)
                {
                    var listType = typeof(List<>).MakeGenericType(actualType);

                    if (filter.FieldValue.GetType() != listType)
                    {
                        var list = (System.Collections.IList)Activator.CreateInstance(listType)!;

                        foreach (var item in enumerable)
                        {
                            if (item == null)
                            {
                                list.Add(null);
                            }
                            else if (actualType.IsInstanceOfType(item))
                            {
                                list.Add(item);
                            }
                            else
                            {
                                list.Add(Convert.ChangeType(item, actualType));
                            }
                        }

                        filter.FieldValue = list;
                    }
                }
            }
        }
        if (filter.ConditionalType is ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot)
        {
            eq = filter.GetExpression(fieldExpression, comparison);
        }
        else
        {
            eq = isNullable
                ? Expression.AndAlso(Expression.NotEqual(fieldExpression, Expression.Constant(null)), filter.GetExpression(eq, comparison))
                : filter.GetExpression(eq, comparison);
        }
        return Expression.Lambda<Func<TItem, bool>>(eq, parameter);
    }

    private static Expression GetExpression(this ConditionalModel filter, Expression left, StringComparison? comparison = null)
    {
        var right = Expression.Constant(filter.FieldValue);
        return filter.ConditionalType switch
        {
            ConditionalType.Equal => Expression.Equal(left, right),
            ConditionalType.NoEqual => Expression.NotEqual(left, right),
            ConditionalType.GreaterThan => Expression.GreaterThan(left, right),
            ConditionalType.GreaterThanOrEqual => Expression.GreaterThanOrEqual(left, right),
            ConditionalType.LessThan => Expression.LessThan(left, right),
            ConditionalType.LessThanOrEqual => Expression.LessThanOrEqual(left, right),
            ConditionalType.Like => left.Contains(right, comparison),
            ConditionalType.NoLike => Expression.Not(left.Contains(right, comparison)),
            ConditionalType.LikeLeft => left.StartsWith(right, comparison),
            ConditionalType.LikeRight => left.EndsWith(right, comparison),
            ConditionalType.In => left.InExpression(filter.FieldValue),
            ConditionalType.NotIn => Expression.Not(left.InExpression(filter.FieldValue)),
            ConditionalType.IsNullOrEmpty => left.IsNullOrEmptyExpression(),
            ConditionalType.EqualNull => Expression.Equal(left, Expression.Constant(null)),
            ConditionalType.IsNot => Expression.NotEqual(left, Expression.Constant(null)),
            ConditionalType.InLike => left.InLikeExpression(filter.FieldValue, comparison),
            ConditionalType.Range or ConditionalType.RangeDate => left.RangeExpression(filter.FieldValue),
            ConditionalType.Custom => Expression.Constant(true),
            _ => throw new InvalidOperationException(nameof(ConditionalModel.FieldValue))
        };
    }

    private static BinaryExpression Contains(this Expression left, Expression right, StringComparison? comparison) => comparison.HasValue
        ? ContainsWidthComparison(left, right, comparison.Value)
        : ContainsWithoutComparison(left, right);

    private static BinaryExpression ContainsWithoutComparison(this Expression left, Expression right)
    {
        var method = typeof(string).GetMethod("Contains", [typeof(string)])!;
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right));
    }

    private static BinaryExpression ContainsWidthComparison(this Expression left, Expression right, StringComparison comparison)
    {
        var method = typeof(string).GetMethod("Contains", [typeof(string), typeof(StringComparison)])!;
        var comparisonConstant = Expression.Constant(comparison);
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right, comparisonConstant));
    }

    private static BinaryExpression StartsWith(this Expression left, Expression right, StringComparison? comparison) => comparison.HasValue
        ? StartsWithWithComparison(left, right, comparison.Value)
        : StartsWithWithoutComparison(left, right);

    private static BinaryExpression StartsWithWithoutComparison(Expression left, Expression right)
    {
        var method = typeof(string).GetMethod("StartsWith", [typeof(string)])!;
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right));
    }

    private static BinaryExpression StartsWithWithComparison(Expression left, Expression right, StringComparison comparison)
    {
        var method = typeof(string).GetMethod("StartsWith", [typeof(string), typeof(StringComparison)])!;
        var comparisonConstant = Expression.Constant(comparison);
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right, comparisonConstant));
    }

    private static BinaryExpression EndsWith(this Expression left, Expression right, StringComparison? comparison) => comparison.HasValue
        ? EndsWithWithComparison(left, right, comparison.Value)
        : EndsWithWithoutComparison(left, right);

    private static BinaryExpression EndsWithWithoutComparison(Expression left, Expression right)
    {
        var method = typeof(string).GetMethod("EndsWith", [typeof(string)])!;
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right));
    }

    private static BinaryExpression EndsWithWithComparison(Expression left, Expression right, StringComparison comparison)
    {
        var method = typeof(string).GetMethod("EndsWith", [typeof(string), typeof(StringComparison)])!;
        var comparisonConstant = Expression.Constant(comparison);
        return Expression.AndAlso(Expression.NotEqual(left, Expression.Constant(null)), Expression.Call(left, method, right, comparisonConstant));
    }

    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    private static MethodCallExpression InExpression(this Expression left, object fieldValue)
    {
        var listType = typeof(List<>).MakeGenericType(left.Type);
        var containsMethod = listType.GetMethod("Contains", [left.Type])!;
        return Expression.Call(Expression.Constant(fieldValue), containsMethod, left);
    }

    private static Expression IsNullOrEmptyExpression(this Expression left)
    {
        if (left.Type == typeof(string))
        {
            var method = typeof(string).GetMethod(nameof(string.IsNullOrEmpty), [typeof(string)])!;
            return Expression.Call(null, method, left);
        }
        return Expression.Equal(left, Expression.Constant(null));
    }

    private static Expression InLikeExpression(this Expression left, object fieldValue, StringComparison? comparison)
    {
        var list = (List<string>)fieldValue;
        Expression? result = null;
        foreach (var item in list)
        {
            var right = Expression.Constant(item);
            Expression contains = left.Contains(right, comparison);
            result = result == null ? contains : Expression.OrElse(result, contains);
        }
        return result ?? Expression.Constant(false);
    }

    private static BinaryExpression RangeExpression(this Expression left, object fieldValue)
    {
        var list = (System.Collections.IList)fieldValue;
        if (list.Count < 2) throw new InvalidOperationException("Range filter requires at least 2 values");
        var min = Expression.Constant(list[0]);
        var max = Expression.Constant(list[1]);
        return Expression.AndAlso(Expression.GreaterThanOrEqual(left, min), Expression.LessThanOrEqual(left, max));
    }

}