using Xunit;

namespace TUtility.Test.CommonTest;

public class ReflectHelperTests
{
    #region Test Classes

    public class TestClass
    {
#pragma warning disable CS0169
#pragma warning disable CS0414
        private string PrivateField = "";
#pragma warning restore CS0414
#pragma warning restore CS0169
        public string PublicProperty { get; set; } = "default";
        private string PrivateProperty { get; set; } = "private";
        public int PublicField = 10;
        public static string StaticProperty { get; set; } = "static";
        public static int StaticField = 30;

        public string PublicMethod() => "public";
        private string PrivateMethod() => "private";
        public string MethodWithParam(int x) => $"param:{x}";
        public string MethodWithParams(int x, string y) => $"{x}:{y}";
        public static string StaticMethod() => "static method";

        public int? NullableIntProperty { get; set; }
    }

    public class DerivedClass : TestClass
    {
        public string DerivedProperty { get; set; } = "derived";
    }

    public enum TestEnum
    {
        Value1,
        Value2,
        Value3
    }

    #endregion

    #region IsNullable

    [Fact]
    public void IsNullable_NullableType_ShouldReturnTrue()
    {
        var type = typeof(int?);
        Assert.True(type.IsNullable());
    }

    [Fact]
    public void IsNullable_NonNullableType_ShouldReturnFalse()
    {
        Assert.False(typeof(int).IsNullable());
        Assert.False(typeof(string).IsNullable());
        Assert.False(typeof(DateTime).IsNullable());
    }

    [Fact]
    public void IsNullable_ReferenceType_ShouldReturnFalse()
    {
        Assert.False(typeof(string).IsNullable());
        Assert.False(typeof(List<int>).IsNullable());
    }

    #endregion

    #region IsNullableType

    [Fact]
    public void IsNullableType_NullableProperty_ShouldReturnTrue()
    {
        var prop = typeof(TestClass).GetProperty(nameof(TestClass.NullableIntProperty));
        Assert.True(ReflectHelper.IsNullableType(prop!));
    }

    [Fact]
    public void IsNullableType_NonNullableProperty_ShouldReturnFalse()
    {
        var prop = typeof(TestClass).GetProperty(nameof(TestClass.PublicProperty));
        Assert.False(ReflectHelper.IsNullableType(prop!));
    }

    #endregion

    #region GetPropertyEx

    [Fact]
    public void GetPropertyEx_PublicProperty_ShouldReturnProperty()
    {
        var prop = typeof(TestClass).GetPropertyEx("PublicProperty");
        Assert.NotNull(prop);
        Assert.Equal("PublicProperty", prop.Name);
    }

    [Fact]
    public void GetPropertyEx_PrivateProperty_ShouldReturnProperty()
    {
        var prop = typeof(TestClass).GetPropertyEx("PrivateProperty");
        Assert.NotNull(prop);
    }

    [Fact]
    public void GetPropertyEx_NonExistentProperty_ShouldReturnNull()
    {
        var prop = typeof(TestClass).GetPropertyEx("NonExistent");
        Assert.Null(prop);
    }

    [Fact]
    public void GetPropertyEx_IgnoreCase_ShouldFindProperty()
    {
        var prop = typeof(TestClass).GetPropertyEx("publicproperty", true);
        Assert.NotNull(prop);
    }

    [Fact]
    public void GetPropertyEx_InheritedProperty_ShouldReturnProperty()
    {
        var prop = typeof(DerivedClass).GetPropertyEx("PublicProperty");
        Assert.NotNull(prop);
    }

    #endregion

    #region GetFieldEx

    [Fact]
    public void GetFieldEx_PublicField_ShouldReturnField()
    {
        var field = typeof(TestClass).GetFieldEx("PublicField");
        Assert.NotNull(field);
        Assert.Equal("PublicField", field.Name);
    }

    [Fact]
    public void GetFieldEx_PrivateField_ShouldReturnField()
    {
        var field = typeof(TestClass).GetFieldEx("PrivateField");
        Assert.NotNull(field);
    }

    [Fact]
    public void GetFieldEx_NonExistentField_ShouldReturnNull()
    {
        var field = typeof(TestClass).GetFieldEx("NonExistent");
        Assert.Null(field);
    }

    [Fact]
    public void GetFieldEx_IgnoreCase_ShouldFindField()
    {
        var field = typeof(TestClass).GetFieldEx("publicfield", true);
        Assert.NotNull(field);
    }

    #endregion

    #region IsList

    [Fact]
    public void IsList_ListType_ShouldReturnTrue()
    {
        Assert.True(typeof(List<int>).IsList());
        Assert.True(typeof(List<string>).IsList());
    }

    [Fact]
    public void IsList_ArrayType_ShouldReturnFalse()
    {
        Assert.False(typeof(int[]).IsList());
    }

    [Fact]
    public void IsList_NonListType_ShouldReturnFalse()
    {
        Assert.False(typeof(int).IsList());
        Assert.False(typeof(string).IsList());
        Assert.False(typeof(Dictionary<string, int>).IsList());
    }

    #endregion

    #region IsDictionary

    [Fact]
    public void IsDictionary_DictionaryType_ShouldReturnTrue()
    {
        Assert.True(typeof(Dictionary<string, int>).IsDictionary());
        Assert.True(typeof(Dictionary<int, string>).IsDictionary());
    }

    [Fact]
    public void IsDictionary_NonDictionaryType_ShouldReturnFalse()
    {
        Assert.False(typeof(List<int>).IsDictionary());
        Assert.False(typeof(int).IsDictionary());
        Assert.False(typeof(string).IsDictionary());
    }

    #endregion

    #region IsBaseType

    [Fact]
    public void IsBaseType_PrimitiveTypes_ShouldReturnTrue()
    {
        Assert.True(typeof(int).IsBaseType());
        Assert.True(typeof(long).IsBaseType());
        Assert.True(typeof(double).IsBaseType());
        Assert.True(typeof(float).IsBaseType());
        Assert.True(typeof(bool).IsBaseType());
        Assert.True(typeof(byte).IsBaseType());
        Assert.True(typeof(char).IsBaseType());
        Assert.True(typeof(DateTime).IsBaseType());
        Assert.True(typeof(string).IsBaseType());
    }

    [Fact]
    public void IsBaseType_Enum_ShouldReturnTrue()
    {
        Assert.True(typeof(TestEnum).IsBaseType());
    }

    [Fact]
    public void IsBaseType_NullableBaseType_ShouldReturnTrue()
    {
        Assert.True(typeof(int?).IsBaseType());
        Assert.True(typeof(DateTime?).IsBaseType());
        Assert.True(typeof(TestEnum?).IsBaseType());
    }

    [Fact]
    public void IsBaseType_ComplexType_ShouldReturnFalse()
    {
        Assert.False(typeof(List<int>).IsBaseType());
        Assert.False(typeof(Dictionary<string, int>).IsBaseType());
        Assert.False(typeof(TestClass).IsBaseType());
    }

    #endregion

    #region IsNumber

    [Fact]
    public void IsNumber_NumericTypes_ShouldReturnTrue()
    {
        Assert.True(typeof(int).IsNumber());
        Assert.True(typeof(long).IsNumber());
        Assert.True(typeof(double).IsNumber());
        Assert.True(typeof(float).IsNumber());
        Assert.True(typeof(byte).IsNumber());
        Assert.True(typeof(short).IsNumber());
        Assert.True(typeof(decimal).IsNumber());
    }

    [Fact]
    public void IsNumber_NonNumericTypes_ShouldReturnFalse()
    {
        Assert.False(typeof(string).IsNumber());
        Assert.False(typeof(bool).IsNumber());
        Assert.False(typeof(DateTime).IsNumber());
    }

    #endregion

    #region IsNullNumber

    [Fact]
    public void IsNullNumber_NullableNumericType_ShouldReturnTrue()
    {
        Assert.True(typeof(int?).IsNullNumber());
        Assert.True(typeof(double?).IsNullNumber());
        Assert.True(typeof(decimal?).IsNullNumber());
    }

    [Fact]
    public void IsNullNumber_NonNullableNumericType_ShouldReturnTrue()
    {
        Assert.True(typeof(int).IsNullNumber());
        Assert.True(typeof(double).IsNullNumber());
    }

    [Fact]
    public void IsNullNumber_NonNumericType_ShouldReturnFalse()
    {
        Assert.False(typeof(string).IsNullNumber());
        Assert.False(typeof(bool).IsNullNumber());
    }

    #endregion

    #region IsNumberArray

    [Fact]
    public void IsNumberArray_NumericArray_ShouldReturnTrue()
    {
        Assert.True(typeof(int[]).IsNumberArray());
        Assert.True(typeof(double[]).IsNumberArray());
        Assert.True(typeof(byte[]).IsNumberArray());
    }

    [Fact]
    public void IsNumberArray_NumericList_ShouldReturnTrue()
    {
        Assert.True(typeof(List<int>).IsNumberArray());
        Assert.True(typeof(List<double>).IsNumberArray());
    }

    [Fact]
    public void IsNumberArray_NonNumericArray_ShouldReturnFalse()
    {
        Assert.False(typeof(string[]).IsNumberArray());
        Assert.False(typeof(List<string>).IsNumberArray());
    }

    #endregion

    #region IsEnum

    [Fact]
    public void IsEnum_EnumType_ShouldReturnTrue()
    {
        Assert.True(typeof(TestEnum).IsEnum());
    }

    [Fact]
    public void IsEnum_NonEnumType_ShouldReturnFalse()
    {
        Assert.False(typeof(int).IsEnum());
        Assert.False(typeof(string).IsEnum());
    }

    #endregion

    #region GetTypeCode

    [Fact]
    public void GetTypeCode_PrimitiveTypes_ShouldReturnCorrectCode()
    {
        Assert.Equal(TypeCode.Int32, typeof(int).GetTypeCode());
        Assert.Equal(TypeCode.Int64, typeof(long).GetTypeCode());
        Assert.Equal(TypeCode.Double, typeof(double).GetTypeCode());
        Assert.Equal(TypeCode.String, typeof(string).GetTypeCode());
        Assert.Equal(TypeCode.Boolean, typeof(bool).GetTypeCode());
    }

    [Fact]
    public void GetTypeCode_NullableType_ShouldReturnUnderlyingCode()
    {
        Assert.Equal(TypeCode.Int32, typeof(int?).GetTypeCode());
        Assert.Equal(TypeCode.Double, typeof(double?).GetTypeCode());
    }

    [Fact]
    public void GetTypeCode_NullType_ShouldReturnEmpty()
    {
        Assert.Equal(TypeCode.Empty, ((Type?)null).GetTypeCode());
    }

    #endregion

    #region GetValueEx

    [Fact]
    public void GetValueEx_Property_ShouldReturnValue()
    {
        var obj = new TestClass { PublicProperty = "test" };
        var value = obj.GetValueEx(typeof(TestClass), "PublicProperty");
        Assert.Equal("test", value);
    }

    [Fact]
    public void GetValueEx_Field_ShouldReturnValue()
    {
        var obj = new TestClass { PublicField = 100 };
        var value = obj.GetValueEx(typeof(TestClass), "PublicField");
        Assert.Equal(100, value);
    }

    [Fact]
    public void GetValueEx_PrivateProperty_ShouldReturnValue()
    {
        var obj = new TestClass();
        var value = obj.GetValueEx(typeof(TestClass), "PrivateProperty");
        Assert.Equal("private", value);
    }

    [Fact]
    public void GetValueEx_NonExistent_ShouldThrow()
    {
        var obj = new TestClass();
        Assert.Throws<ArgumentException>(() => obj.GetValueEx(typeof(TestClass), "NonExistent"));
    }

    [Fact]
    public void GetValueEx_NonExistent_NoThrow_ShouldReturnNull()
    {
        var obj = new TestClass();
        var value = obj.GetValueEx(typeof(TestClass), "NonExistent", false);
        Assert.Null(value);
    }

    #endregion

    #region SetValueEx

    [Fact]
    public void SetValueEx_Property_ShouldSetValue()
    {
        var obj = new TestClass();
        var result = obj.SetValueEx(typeof(TestClass), "PublicProperty", "new value");
        Assert.True(result);
        Assert.Equal("new value", obj.PublicProperty);
    }

    [Fact]
    public void SetValueEx_Field_ShouldSetValue()
    {
        var obj = new TestClass();
        var result = obj.SetValueEx(typeof(TestClass), "PublicField", 200);
        Assert.True(result);
        Assert.Equal(200, obj.PublicField);
    }

    [Fact]
    public void SetValueEx_NonExistent_ShouldReturnFalse()
    {
        var obj = new TestClass();
        var result = obj.SetValueEx(typeof(TestClass), "NonExistent", "value");
        Assert.False(result);
    }

    #endregion

    #region InvokeEx

    [Fact]
    public void InvokeEx_PublicMethod_ShouldReturnResult()
    {
        var obj = new TestClass();
        var result = obj.InvokeEx(typeof(TestClass), "PublicMethod");
        Assert.Equal("public", result);
    }

    [Fact]
    public void InvokeEx_PrivateMethod_ShouldReturnResult()
    {
        var obj = new TestClass();
        var result = obj.InvokeEx(typeof(TestClass), "PrivateMethod");
        Assert.Equal("private", result);
    }

    [Fact]
    public void InvokeEx_MethodWithParam_ShouldReturnResult()
    {
        var obj = new TestClass();
        var result = obj.InvokeEx(typeof(TestClass), "MethodWithParam", 42);
        Assert.Equal("param:42", result);
    }

    [Fact]
    public void InvokeEx_MethodWithParams_ShouldReturnResult()
    {
        var obj = new TestClass();
        var result = obj.InvokeEx(typeof(TestClass), "MethodWithParams", 42, "test");
        Assert.Equal("42:test", result);
    }

    [Fact]
    public void InvokeEx_NonExistentMethod_ShouldThrow()
    {
        var obj = new TestClass();
        Assert.Throws<Exception>(() => obj.InvokeEx(typeof(TestClass), "NonExistent"));
    }

    #endregion

    #region TryInvokeEx

    [Fact]
    public void TryInvokeEx_ExistingMethod_ShouldReturnTrue()
    {
        var obj = new TestClass();
        var result = obj.TryInvokeEx(typeof(TestClass), "PublicMethod", out var value);
        Assert.True(result);
        Assert.Equal("public", value);
    }

    [Fact]
    public void TryInvokeEx_NonExistentMethod_ShouldReturnFalse()
    {
        var obj = new TestClass();
        var result = obj.TryInvokeEx(typeof(TestClass), "NonExistent", out var value);
        Assert.False(result);
        Assert.Null(value);
    }

    #endregion

    #region GetMethodsEx

    [Fact]
    public void GetMethodsEx_WithParamCount_ShouldReturnMatchingMethods()
    {
        var methods = typeof(TestClass).GetMethodsEx("PublicMethod", 0);
        Assert.NotEmpty(methods);
        Assert.All(methods, m => Assert.Equal("PublicMethod", m.Name));
    }

    [Fact]
    public void GetMethodsEx_WithSpecificParamCount_ShouldReturnMatchingMethods()
    {
        var methods = typeof(TestClass).GetMethodsEx("MethodWithParam", 1);
        Assert.NotEmpty(methods);
        Assert.All(methods, m => Assert.Single(m.GetParameters()));
    }

    [Fact]
    public void GetMethodsEx_NonExistentMethod_ShouldReturnEmpty()
    {
        var methods = typeof(TestClass).GetMethodsEx("NonExistent", 0);
        Assert.Empty(methods);
    }

    #endregion

    #region GetMethodEx

    [Fact]
    public void GetMethodEx_NoParams_ShouldReturnMethod()
    {
        var method = typeof(TestClass).GetMethodEx("PublicMethod");
        Assert.NotNull(method);
        Assert.Equal("PublicMethod", method.Name);
    }

    [Fact]
    public void GetMethodEx_WithParams_ShouldReturnMethod()
    {
        var method = typeof(TestClass).GetMethodEx("MethodWithParam", typeof(int));
        Assert.NotNull(method);
        Assert.Single(method.GetParameters());
    }

    [Fact]
    public void GetMethodEx_NonExistent_ShouldReturnNull()
    {
        var method = typeof(TestClass).GetMethodEx("NonExistent");
        Assert.Null(method);
    }

    #endregion

    #region IsCollectionsList

    [Fact]
    public void IsCollectionsList_List_ShouldReturnTrue()
    {
        Assert.True(typeof(List<int>).IsCollectionsList());
        Assert.True(typeof(List<string>).IsCollectionsList());
    }

    [Fact]
    public void IsCollectionsList_IEnumerable_ShouldReturnTrue()
    {
        Assert.True(typeof(IEnumerable<int>).IsCollectionsList());
    }

    [Fact]
    public void IsCollectionsList_Array_ShouldReturnFalse()
    {
        Assert.False(typeof(int[]).IsCollectionsList());
    }

    #endregion

    #region IsIterator

    [Fact]
    public void IsIterator_Iterator_ShouldReturnTrue()
    {
        var iterator = Enumerable.Range(0, 10).GetEnumerator();
        Assert.True(iterator.GetType().IsIterator());
    }

    [Fact]
    public void IsIterator_NonIterator_ShouldReturnFalse()
    {
        Assert.False(typeof(List<int>).IsIterator());
        Assert.False(typeof(int[]).IsIterator());
    }

    #endregion
}
