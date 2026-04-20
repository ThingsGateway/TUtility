using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TUtility.Extension;

/// <summary>
/// 字段信息扩展类。
/// </summary>
public static class FieldInfoExtensions
{
    private static readonly ExpiringDictionary<FieldInfo, Func<object, object?>> _getters = new(3600);
    private static readonly ExpiringDictionary<FieldInfo, Action<object, object?>> _setters = new(3600);

    /// <summary>
    /// 快速获取字段值。
    /// </summary>
    /// <param name="field">字段信息。</param>
    /// <param name="instance">实例对象。</param>
    /// <returns>字段值。</returns>
    public static object? GetValueFast(this FieldInfo field, object? instance)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (_getters.TryGetValue(field, out var getter))
        {
            return getter(instance!);
        }
        getter = _getters.GetOrAdd(field, CreateGetter);
        return getter(instance!);
    }

    /// <summary>
    /// 快速设置字段值。
    /// </summary>
    /// <param name="field">字段信息。</param>
    /// <param name="instance">实例对象。</param>
    /// <param name="value">字段值。</param>
    public static void SetValueFast(this FieldInfo field, object? instance, object? value)
    {
        ArgumentNullException.ThrowIfNull(field);

        if (field.IsInitOnly)
            throw new InvalidOperationException($"Field '{field.Name}' is readonly.");
        if (_setters.TryGetValue(field, out var setter))
        {
            setter(instance!, value);
            return;
        }
        setter = _setters.GetOrAdd(field, CreateSetter);
        setter(instance!, value);
    }

    private static Func<object, object?> CreateGetter(FieldInfo field)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return CreateGetterCompile(field);
        }
        else
        {
            return CreateGetterReflection(field);
        }
    }

    private static Action<object, object?> CreateSetter(FieldInfo field)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return CreateSetterCompile(field);
        }
        else
        {
            return CreateSetterReflection(field);
        }
    }

    private static Func<object, object?> CreateGetterReflection(FieldInfo field)
    {
        return obj => field.GetValue(obj);
    }

    private static Action<object, object?> CreateSetterReflection(FieldInfo field)
    {
        return (obj, value) => field.SetValue(obj, value);
    }


    private static Func<object, object?> CreateGetterCompile(FieldInfo field)
    {
        var instanceParam = Expression.Parameter(typeof(object), "target");

        Expression? instanceCast = null;
        if (!field.IsStatic)
        {
            instanceCast = Expression.Convert(instanceParam, field.DeclaringType!);
        }

        Expression access = field.IsStatic
            ? Expression.Field(null, field)
            : Expression.Field(instanceCast!, field);

        var convert = Expression.Convert(access, typeof(object));
        var lambda = Expression.Lambda<Func<object, object?>>(convert, instanceParam);
        return lambda.Compile();
    }

    private static Action<object, object?> CreateSetterCompile(FieldInfo field)
    {
        var instanceParam = Expression.Parameter(typeof(object), "target");
        var valueParam = Expression.Parameter(typeof(object), "value");

        Expression? instanceCast = null;
        if (!field.IsStatic)
        {
            instanceCast = Expression.Convert(instanceParam, field.DeclaringType!);
        }

        var fieldType = field.FieldType;

        Expression valueCast;
        if (fieldType.IsValueType)
        {
            var whenNull = Expression.Default(fieldType);
            var whenNotNull = Expression.Convert(valueParam, fieldType);

            valueCast = Expression.Condition(
                Expression.Equal(valueParam, Expression.Constant(null, typeof(object))),
                whenNull,
                whenNotNull);
        }
        else
        {
            valueCast = Expression.Convert(valueParam, fieldType);
        }

        Expression assign = field.IsStatic
            ? Expression.Assign(Expression.Field(null, field), valueCast)
            : Expression.Assign(Expression.Field(instanceCast!, field), valueCast);

        var lambda = Expression.Lambda<Action<object, object?>>(assign, instanceParam, valueParam);
        return lambda.Compile();
    }
}
