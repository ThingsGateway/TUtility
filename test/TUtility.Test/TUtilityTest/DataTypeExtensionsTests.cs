using Xunit;

namespace TUtility.Test.CommonTest;

public class DataTypeExtensionsTests
{
    #region GetByteLength

    [Theory]
    [InlineData(DataTypeEnum.Boolean, 1)]
    [InlineData(DataTypeEnum.Byte, 1)]
    [InlineData(DataTypeEnum.Int16, 2)]
    [InlineData(DataTypeEnum.UInt16, 2)]
    [InlineData(DataTypeEnum.Int32, 4)]
    [InlineData(DataTypeEnum.UInt32, 4)]
    [InlineData(DataTypeEnum.Int64, 8)]
    [InlineData(DataTypeEnum.UInt64, 8)]
    [InlineData(DataTypeEnum.Float, 4)]
    [InlineData(DataTypeEnum.Double, 8)]
    [InlineData(DataTypeEnum.Decimal, 16)]
    public void GetByteLength_KnownTypes_ShouldReturnCorrectLength(DataTypeEnum dataType, byte expected)
    {
        Assert.Equal(expected, dataType.GetByteLength());
    }

    [Theory]
    [InlineData(DataTypeEnum.Object)]
    [InlineData(DataTypeEnum.String)]
    public void GetByteLength_VariableLengthTypes_ShouldReturnZero(DataTypeEnum dataType)
    {
        Assert.Equal(0, dataType.GetByteLength());
    }

    #endregion

    #region GetDataType

    [Theory]
    [InlineData(TypeCode.String, DataTypeEnum.String)]
    [InlineData(TypeCode.Boolean, DataTypeEnum.Boolean)]
    [InlineData(TypeCode.Byte, DataTypeEnum.Byte)]
    [InlineData(TypeCode.Int16, DataTypeEnum.Int16)]
    [InlineData(TypeCode.UInt16, DataTypeEnum.UInt16)]
    [InlineData(TypeCode.Int32, DataTypeEnum.Int32)]
    [InlineData(TypeCode.UInt32, DataTypeEnum.UInt32)]
    [InlineData(TypeCode.Int64, DataTypeEnum.Int64)]
    [InlineData(TypeCode.UInt64, DataTypeEnum.UInt64)]
    [InlineData(TypeCode.Single, DataTypeEnum.Float)]
    [InlineData(TypeCode.Double, DataTypeEnum.Double)]
    [InlineData(TypeCode.Decimal, DataTypeEnum.Decimal)]
    public void GetDataType_KnownTypeCodes_ShouldReturnCorrectDataType(TypeCode typeCode, DataTypeEnum expected)
    {
        Assert.Equal(expected, typeCode.GetDataType());
    }

    [Theory]
    [InlineData(TypeCode.Object)]
    [InlineData(TypeCode.DateTime)]
    [InlineData(TypeCode.Char)]
    [InlineData(TypeCode.DBNull)]
    [InlineData(TypeCode.Empty)]
    [InlineData(TypeCode.SByte)]
    public void GetDataType_UnmappedTypeCodes_ShouldReturnObject(TypeCode typeCode)
    {
        Assert.Equal(DataTypeEnum.Object, typeCode.GetDataType());
    }

    #endregion

    #region GetSystemType

    [Theory]
    [InlineData(DataTypeEnum.String, typeof(string))]
    [InlineData(DataTypeEnum.Boolean, typeof(bool))]
    [InlineData(DataTypeEnum.Byte, typeof(byte))]
    [InlineData(DataTypeEnum.Int16, typeof(short))]
    [InlineData(DataTypeEnum.UInt16, typeof(ushort))]
    [InlineData(DataTypeEnum.Int32, typeof(int))]
    [InlineData(DataTypeEnum.UInt32, typeof(uint))]
    [InlineData(DataTypeEnum.Int64, typeof(long))]
    [InlineData(DataTypeEnum.UInt64, typeof(ulong))]
    [InlineData(DataTypeEnum.Float, typeof(float))]
    [InlineData(DataTypeEnum.Double, typeof(double))]
    [InlineData(DataTypeEnum.Decimal, typeof(decimal))]
    public void GetSystemType_KnownDataTypes_ShouldReturnCorrectType(DataTypeEnum dataType, Type expected)
    {
        Assert.Equal(expected, dataType.GetSystemType());
    }

    [Fact]
    public void GetSystemType_Object_ShouldReturnObjectType()
    {
        Assert.Equal(typeof(object), DataTypeEnum.Object.GetSystemType());
    }

    #endregion

    #region Roundtrip

    [Theory]
    [InlineData(TypeCode.Int32)]
    [InlineData(TypeCode.Double)]
    [InlineData(TypeCode.String)]
    [InlineData(TypeCode.Boolean)]
    public void GetDataType_GetSystemType_ShouldRoundtrip(TypeCode typeCode)
    {
        var dataType = typeCode.GetDataType();
        var systemType = dataType.GetSystemType();
        Assert.Equal(typeCode, Type.GetTypeCode(systemType));
    }

    #endregion
}
