using System.Linq.Expressions;
using System.Text.Json;

using TUtility.Json.Extension;


namespace TUtility.Extension;


/// <summary>
/// Lambda 表达式扩展类。
/// </summary>
public static partial class LambdaExtensions
{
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
        var parameter = Expression.Parameter(typeof(TItem));
        var body = filter.BuildFilterBody(parameter, comparison);
        return Expression.Lambda<Func<TItem, bool>>(body, parameter);
    }

    /// <summary>整棵条件树共用一个参数，按原顺序短路求值，合并时不再遍历已构建的左侧表达式。</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "<Pending>")]
    private static Expression BuildFilterBody(this ConditionalModel filter, ParameterExpression parameter, StringComparison? comparison)
    {
        var children = filter.ConditionalModels;
        if (children.Count > 0)
        {
            var body = children[0].BuildFilterBody(parameter, comparison);
            for (var i = 1; i < children.Count; i++)
            {
                var next = children[i].BuildFilterBody(parameter, comparison);
                body = filter.WhereType == WhereType.And ? Expression.AndAlso(body, next) : Expression.OrElse(body, next);
            }
            return body;
        }

        var fieldName = filter.FieldName;
        if (string.IsNullOrEmpty(fieldName) || filter.FieldValue == null &&
            filter.ConditionalType is not (ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot))
            return Expression.Constant(true);

        Expression fieldExpression = parameter;
        foreach (var segment in fieldName.AsSpan().Split('.'))
        {
            var name = fieldName[segment];
            var type = fieldExpression.Type;
            var property = type.GetPropertyByName(name) ?? throw new InvalidOperationException($"the model {type.Name} not found the property {name}");
            fieldExpression = Expression.Property(fieldExpression, property);
        }
        return filter.GetFilterExpression(fieldExpression, comparison);
    }

    /// <summary>按属性类型转换筛选值，可空属性仅在比较实际值前检查是否有值。</summary>
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    private static Expression GetFilterExpression(this ConditionalModel filter, Expression fieldExpression, StringComparison? comparison)
    {
        var underlyingType = Nullable.GetUnderlyingType(fieldExpression.Type);
        var actualType = underlyingType ?? fieldExpression.Type;
        var fieldValue = filter.FieldValue;

        if (fieldValue is string or JsonElement &&
            filter.ConditionalType is not (ConditionalType.Custom or ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot))
        {
            var json = fieldValue is JsonElement je ? je.GetRawText() : fieldValue.ObjectToString();
            switch (filter.ConditionalType)
            {
                case ConditionalType.In:
                case ConditionalType.NotIn:
                case ConditionalType.Range:
                case ConditionalType.RangeDate:
                    fieldValue = json.FromSystemTextJsonString(typeof(List<>).MakeGenericType(actualType));
                    break;
                case ConditionalType.InLike:
                    fieldValue = json.FromSystemTextJsonString<List<string>>()!;
                    break;
                default:
                    if (fieldExpression.Type != fieldValue.GetType())
                        fieldValue = json.FromSystemTextJsonString(actualType);
                    break;
            }
        }
        else if (fieldValue is System.Collections.IEnumerable enumerable &&
            filter.ConditionalType is ConditionalType.In or ConditionalType.NotIn or ConditionalType.Range or ConditionalType.RangeDate)
        {
            var listType = typeof(List<>).MakeGenericType(actualType);
            if (fieldValue.GetType() != listType)
            {
                var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
                foreach (var item in enumerable)
                    list.Add(item == null || actualType.IsInstanceOfType(item) ? item : Convert.ChangeType(item, actualType));
                fieldValue = list;
            }
        }

        if (underlyingType != null && filter.ConditionalType is not (ConditionalType.IsNullOrEmpty or ConditionalType.EqualNull or ConditionalType.IsNot))
        {
            var value = Expression.Convert(fieldExpression, underlyingType);
            return Expression.AndAlso(Expression.NotEqual(fieldExpression, Expression.Constant(null)), filter.GetExpression(value, fieldValue, comparison));
        }
        return filter.GetExpression(fieldExpression, fieldValue, comparison);
    }

    private static Expression GetExpression(this ConditionalModel filter, Expression left, object? fieldValue, StringComparison? comparison = null)
    {
        var right = Expression.Constant(fieldValue);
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
            ConditionalType.In => left.InExpression(fieldValue),
            ConditionalType.NotIn => Expression.Not(left.InExpression(fieldValue)),
            ConditionalType.IsNullOrEmpty => left.IsNullOrEmptyExpression(),
            ConditionalType.EqualNull => Expression.Equal(left, Expression.Constant(null)),
            ConditionalType.IsNot => Expression.NotEqual(left, Expression.Constant(null)),
            ConditionalType.InLike => left.InLikeExpression(fieldValue, comparison),
            ConditionalType.Range or ConditionalType.RangeDate => left.RangeExpression(fieldValue),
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
    private static MethodCallExpression InExpression(this Expression left, object? fieldValue)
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

    private static Expression InLikeExpression(this Expression left, object? fieldValue, StringComparison? comparison)
    {
        var list = (List<string>)fieldValue!;
        Expression? result = null;
        foreach (var item in list)
        {
            var right = Expression.Constant(item);
            Expression contains = left.Contains(right, comparison);
            result = result == null ? contains : Expression.OrElse(result, contains);
        }
        return result ?? Expression.Constant(false);
    }

    private static BinaryExpression RangeExpression(this Expression left, object? fieldValue)
    {
        var list = (System.Collections.IList)fieldValue!;
        if (list.Count < 2) throw new InvalidOperationException("Range filter requires at least 2 values");
        var min = Expression.Constant(list[0]);
        var max = Expression.Constant(list[1]);
        return Expression.AndAlso(Expression.GreaterThanOrEqual(left, min), Expression.LessThanOrEqual(left, max));
    }

}
