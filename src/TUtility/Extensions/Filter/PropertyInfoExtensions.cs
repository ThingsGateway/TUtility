using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TUtility.Extension;

/// <summary>
/// 属性信息扩展类。
/// </summary>
public static class PropertyInfoExtensions
{
    private static readonly ExpiringDictionary<PropertyInfo, Func<object, object?>> _getters = new(3600);
    private static readonly ExpiringDictionary<PropertyInfo, Action<object, object?>> _setters = new(3600);

    /// <summary>
    /// 快速获取属性值。
    /// </summary>
    /// <param name="prop">属性信息。</param>
    /// <param name="instance">实例对象。</param>
    /// <returns>属性值。</returns>
    public static object? GetValueFast(this PropertyInfo prop, object? instance)
    {
        ArgumentNullException.ThrowIfNull(prop);

        if (prop.GetMethod == null)
            return null;

        var getter = _getters.GetOrAdd(prop, CreateGetter);
        return getter(instance!);
    }

    /// <summary>
    /// 快速设置属性值。
    /// </summary>
    /// <param name="prop">属性信息。</param>
    /// <param name="instance">实例对象。</param>
    /// <param name="value">属性值。</param>
    public static void SetValueFast(this PropertyInfo prop, object? instance, object? value)
    {
        ArgumentNullException.ThrowIfNull(prop);

        if (prop.SetMethod == null)
            throw new InvalidOperationException($"Property '{prop.Name}' does not have a setter.");

        var setter = _setters.GetOrAdd(prop, CreateSetter);
        setter(instance!, value);
    }
    private static Func<object, object?> CreateGetter(PropertyInfo prop)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return CreateGetterCompile(prop);
        }
        else
        {
            return CreateGetterReflection(prop);

        }
    }
    private static Action<object, object?> CreateSetter(PropertyInfo prop)
    {
        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            return CreateSetterCompile(prop);
        }
        else
        {
            return CreateSetterReflection(prop);

        }
    }
    private static Func<object, object?> CreateGetterReflection(PropertyInfo field)
    {
        return obj => field.GetValue(obj);
    }
    private static Action<object, object?> CreateSetterReflection(PropertyInfo field)
    {
        return (obj, value) => field.SetValue(obj, value);
    }

    private static Action<object, object?> CreateSetterGeneric<TTarget, TValue>(MethodInfo method)
    {
        var setter = (Action<TTarget, TValue>)method.CreateDelegate(typeof(Action<TTarget, TValue>));

        if (typeof(TValue).IsValueType)
        {
            return (obj, value) =>
            {
                if (value == null)
                {
                    setter((TTarget)obj, default!);
                }
                else
                {
                    setter((TTarget)obj, (TValue)value);
                }
            };
        }

        return (obj, value) =>
        {
            setter((TTarget)obj, (TValue)value!);
        };
    }

    private static Func<object, object?> CreateGetterCompile(PropertyInfo prop)
    {
        var instanceParam = Expression.Parameter(typeof(object), "target");

        Expression? instanceCast = null;
        if (!prop.GetMethod!.IsStatic)
        {
            instanceCast = Expression.Convert(instanceParam, prop.DeclaringType!);
        }

        Expression access = prop.GetMethod.IsStatic
            ? Expression.Property(null, prop)
            : Expression.Property(instanceCast!, prop);

        var convert = Expression.Convert(access, typeof(object));
        var lambda = Expression.Lambda<Func<object, object?>>(convert, instanceParam);
        return lambda.Compile();
    }

    private static Action<object, object?> CreateSetterCompile(PropertyInfo prop)
    {
        var instanceParam = Expression.Parameter(typeof(object), "target");
        var valueParam = Expression.Parameter(typeof(object), "value");

        Expression? instanceCast = null;
        if (!prop.SetMethod!.IsStatic)
        {
            instanceCast = Expression.Convert(instanceParam, prop.DeclaringType!);
        }

        Expression valueCast;
        var propertyType = prop.PropertyType;
        if (propertyType.IsValueType)
        {
            // if value == null then use default(T)
            var whenNull = Expression.Default(propertyType);
            var whenNotNull = Expression.Convert(valueParam, propertyType);
            valueCast = Expression.Condition(
                Expression.Equal(valueParam, Expression.Constant(null, typeof(object))),
                whenNull,
                whenNotNull);
        }
        else
        {
            valueCast = Expression.Convert(valueParam, propertyType);
        }

        Expression assign = prop.SetMethod!.IsStatic
            ? Expression.Assign(Expression.Property(null, prop), valueCast)
            : Expression.Assign(Expression.Property(instanceCast!, prop), valueCast);

        var lambda = Expression.Lambda<Action<object, object?>>(assign, instanceParam, valueParam);
        return lambda.Compile();
    }
}
