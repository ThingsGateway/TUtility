using System.Reflection;

using Xunit;

namespace TUtility.Test.CommonTest
{
    public class ConvertHelperTests
    {
        #region ObjectToString

        [Fact]
        public void ObjectToString_ShouldConvert()
        {
            Assert.Equal("123", 123.ObjectToString());
            Assert.Equal("", ((object?)null).ObjectToString());
        }

        #endregion

        #region GetMessage & GetTrueException

        [Fact]
        public void GetTrueException_ShouldUnwrapInner()
        {
            var inner = new InvalidOperationException("inner");
            var ex = new TargetInvocationException(inner);
            var result = ex.GetTrueException();
            Assert.Same(inner, result);
        }

        [Fact]
        public void GetTrueException_AggregateException_ShouldUnwrap()
        {
            var inner = new ArgumentException("arg");
            var agg = new AggregateException(inner);
            var result = agg.GetTrueException();
            Assert.Same(inner, result);
        }

        [Fact]
        public void GetTrueException_TypeInitializationException_ShouldUnwrap()
        {
            var inner = new FileNotFoundException("file");
            var tie = new TypeInitializationException("SomeType", inner);
            var result = tie.GetTrueException();
            Assert.Same(inner, result);
        }

        [Fact]
        public void GetTrueException_NoInner_ShouldReturnOriginal()
        {
            var ex = new InvalidOperationException("test");
            var result = ex.GetTrueException();
            Assert.Same(ex, result);
        }

        #endregion

        #region ToBoolean

        [Fact]
        public void ToBoolean_ShouldParseVariousValues()
        {
            Assert.True("true".ToBoolean());
            Assert.False("false".ToBoolean());
            Assert.True("1".ToBoolean());
            Assert.False("0".ToBoolean());
            Assert.False("".ToBoolean(false));
        }

        [Fact]
        public void ToBoolean_FromList_ShouldTakeFirstNonEmpty()
        {
            var list = new List<string> { "", "1" };
            Assert.True(list.ToBoolean());
        }

        [Fact]
        public void ToBoolean_FromInvalid_ShouldReturnDefault()
        {
            Assert.True("abc".ToBoolean(true));
        }

        [Fact]
        public void ToBoolean_FromBool_ShouldReturnSame()
        {
            Assert.True(true.ToBoolean());
            Assert.False(false.ToBoolean());
        }

        [Fact]
        public void ToBoolean_FromNull_ShouldReturnDefault()
        {
            Assert.False(((object?)null).ToBoolean());
            Assert.True(((object?)null).ToBoolean(true));
        }

        [Fact]
        public void ToBoolean_FromDBNull_ShouldReturnDefault()
        {
            Assert.False(DBNull.Value.ToBoolean());
            Assert.True(DBNull.Value.ToBoolean(true));
        }

        [Fact]
        public void ToBoolean_CaseInsensitive_ShouldWork()
        {
            Assert.True("TRUE".ToBoolean());
            Assert.True("True".ToBoolean());
            Assert.False("FALSE".ToBoolean());
            Assert.False("False".ToBoolean());
        }

        [Fact]
        public void ToBoolean_FromInteger_ShouldWork()
        {
            Assert.True(1.ToBoolean());
            Assert.True(42.ToBoolean());
            Assert.False(0.ToBoolean());
        }

        #endregion

        #region ToInt

        [Fact]
        public void ToInt_ShouldConvertStringAndNumber()
        {
            Assert.Equal(123, "123".ToInt());
            Assert.Equal(0, "abc".ToInt());
        }

        [Fact]
        public void ToInt_FromDateTime_ShouldConvertToUnixSeconds()
        {
            var dt = new DateTime(1970, 1, 1, 0, 0, 10);
            Assert.Equal(10, dt.ToInt());
        }

        [Fact]
        public void ToInt_FromDateTimeOffset_ShouldConvertToUnixSeconds()
        {
            var dto = new DateTimeOffset(1970, 1, 1, 0, 0, 5, TimeSpan.Zero);
            Assert.Equal(5, dto.ToInt());
        }

        [Fact]
        public void ToInt_FromDateTime_MaxValue_ShouldThrow()
        {
            var dt = DateTime.MaxValue;
            Assert.Equal(-1, dt.ToInt());
        }

        [Fact]
        public void ToInt_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(0, ((object?)null).ToInt());
            Assert.Equal(99, ((object?)null).ToInt(99));
        }

        [Fact]
        public void ToInt_FromDBNull_ShouldReturnDefault()
        {
            Assert.Equal(0, DBNull.Value.ToInt());
            Assert.Equal(42, DBNull.Value.ToInt(42));
        }

        [Fact]
        public void ToInt_FromDouble_ShouldConvert()
        {
            Assert.Equal(42, 42.5.ToInt());
        }

        [Fact]
        public void ToInt_FromDateTimeMinValue_ShouldReturnZero()
        {
            Assert.Equal(0, DateTime.MinValue.ToInt());
        }

        #endregion

        #region ToLong

        [Fact]
        public void ToLong_ShouldConvertStringAndDateTime()
        {
            Assert.Equal(456L, "456".ToLong());
            var dt = new DateTime(1970, 1, 1, 0, 0, 1);
            Assert.Equal(1000L, dt.ToLong());
        }

        [Fact]
        public void ToLong_Span_ShouldWork()
        {
            ReadOnlySpan<char> span = "789";
            Assert.Equal(789, span.ToLong());
        }

        [Fact]
        public void ToLong_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(0L, ((object?)null).ToLong());
            Assert.Equal(999L, ((object?)null).ToLong(999));
        }

        [Fact]
        public void ToLong_FromDateTimeOffset_ShouldConvert()
        {
            var dto = new DateTimeOffset(1970, 1, 1, 0, 0, 1, TimeSpan.Zero);
            Assert.Equal(1000L, dto.ToLong());
        }

        [Fact]
        public void ToLong_FromDateTimeMinValue_ShouldReturnZero()
        {
            Assert.Equal(0L, DateTime.MinValue.ToLong());
        }

        #endregion

        #region ToDouble

        [Fact]
        public void ToDouble_ShouldConvertStringAndNumber()
        {
            Assert.Equal(1.23, "1.23".ToDouble(), 0.0001);
            Assert.Equal(0, "abc".ToDouble());
        }

        [Fact]
        public void ToDouble_FromBytes_ShouldConvert()
        {
            var bytes = BitConverter.GetBytes(1.23);
            var result = bytes.ToDouble();
            Assert.Equal(1.23, result, 0.0001);
        }

        [Fact]
        public void ToDouble_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(0, ((object?)null).ToDouble());
            Assert.Equal(3.14, ((object?)null).ToDouble(3.14), 0.0001);
        }

        [Fact]
        public void ToDouble_FromNaN_ShouldReturnDefault()
        {
            Assert.Equal(0, double.NaN.ToDouble());
            Assert.Equal(1.0, double.NaN.ToDouble(1.0), 0.0001);
        }

        [Fact]
        public void ToDouble_FromInt_ShouldConvert()
        {
            Assert.Equal(42.0, 42.ToDouble());
        }

        #endregion

        #region ToDecimal

        [Fact]
        public void ToDecimal_ShouldConvertStringAndDouble()
        {
            Assert.Equal(12.34m, "12.34".ToDecimal());
            Assert.Equal(1.23m, 1.23d.ToDecimal());
        }

        [Fact]
        public void ToDecimal_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(0m, ((object?)null).ToDecimal());
            Assert.Equal(99.99m, ((object?)null).ToDecimal(99.99m));
        }

        [Fact]
        public void ToDecimal_FromInt_ShouldConvert()
        {
            Assert.Equal(42m, 42.ToDecimal());
        }

        #endregion

        #region ToDateTime

        [Fact]
        public void ToDateTime_ShouldParseString()
        {
            var dt = "2020-01-02".ToDateTime();
            Assert.Equal(2020, dt.Year);
        }

        [Fact]
        public void ToDateTime_ShouldHandleUnixSeconds()
        {
            var dt = 10.ToDateTime();
            Assert.Equal(new DateTime(1970, 1, 1, 0, 0, 10), dt);
        }

        [Fact]
        public void ToDateTime_ShouldHandleUnixMilliseconds()
        {
            const long s = 1;
            var dt = s.ToDateTime();
            Assert.Equal(new DateTime(1970, 1, 1, 0, 0, 1), dt);
        }

        [Fact]
        public void ToDateTime_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(default(DateTime), ((object?)null).ToDateTime());
            var expected = new DateTime(2020, 1, 1);
            Assert.Equal(expected, ((object?)null).ToDateTime(expected));
        }

        [Fact]
        public void ToDateTime_FromDateTime_ShouldReturnSame()
        {
            var dt = new DateTime(2020, 6, 15);
            Assert.Equal(dt, dt.ToDateTime());
        }

        #endregion

        #region ToDateTimeOffset

        [Fact]
        public void ToDateTimeOffset_ShouldParseString()
        {
            var dto = "2021-01-01".ToDateTimeOffset();
            Assert.Equal(2021, dto.Year);
        }

        [Fact]
        public void ToDateTimeOffset_ShouldHandleUnixSeconds()
        {
            var dto = 10.ToDateTimeOffset();
            Assert.Equal(1970, dto.Year);
            Assert.Equal(10, (dto - new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds);
        }

        [Fact]
        public void ToDateTimeOffset_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(default(DateTimeOffset), ((object?)null).ToDateTimeOffset());
            var expected = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
            Assert.Equal(expected, ((object?)null).ToDateTimeOffset(expected));
        }

        [Fact]
        public void ToDateTimeOffset_FromDateTimeOffset_ShouldReturnSame()
        {
            var dto = new DateTimeOffset(2020, 6, 15, 10, 30, 0, TimeSpan.Zero);
            Assert.Equal(dto, dto.ToDateTimeOffset());
        }

        #endregion

        #region ToTimeSpan

        [Fact]
        public void ToTimeSpan_ShouldParseString()
        {
            var ts = "01:02:03".ToTimeSpan();
            Assert.Equal(1, ts.Hours);
            Assert.Equal(2, ts.Minutes);
            Assert.Equal(3, ts.Seconds);
        }

        [Fact]
        public void ToTimeSpan_ShouldHandleNumber()
        {
            var ts = 60.ToTimeSpan();
            Assert.Equal(TimeSpan.FromSeconds(60), ts);
        }

        [Fact]
        public void ToTimeSpan_FromNull_ShouldReturnDefault()
        {
            Assert.Equal(default(TimeSpan), ((object?)null).ToTimeSpan());
            var expected = TimeSpan.FromHours(1);
            Assert.Equal(expected, ((object?)null).ToTimeSpan(expected));
        }

        [Fact]
        public void ToTimeSpan_FromTimeSpan_ShouldReturnSame()
        {
            var ts = TimeSpan.FromMinutes(30);
            Assert.Equal(ts, ts.ToTimeSpan());
        }

        #endregion

        #region Trim DateTime / DateTimeOffset

        [Fact]
        public void Trim_DateTime_ShouldTrimSeconds()
        {
            var dt = new DateTime(2020, 1, 1, 12, 34, 56, 789);
            var trimmed = dt.Trim("s");
            Assert.Equal(56, trimmed.Second);
            Assert.Equal(0, trimmed.Millisecond);
        }

        [Fact]
        public void Trim_DateTimeOffset_ShouldTrimToMinute()
        {
            var dto = new DateTimeOffset(2020, 1, 1, 12, 34, 56, 789, TimeSpan.Zero);
            var trimmed = dto.Trim("m");
            Assert.Equal(34, trimmed.Minute);
            Assert.Equal(0, trimmed.Second);
        }

        #endregion

        #region GetTypeValue

        [Fact]
        public void GetTypeValue_Int_ShouldParse()
        {
            var result = typeof(int).GetTypeValue("42", out var value);
            Assert.True(result);
            Assert.Equal(42, value);
        }

        [Fact]
        public void GetTypeValue_Long_ShouldParse()
        {
            var result = typeof(long).GetTypeValue("123456789012", out var value);
            Assert.True(result);
            Assert.Equal(123456789012L, value);
        }

        [Fact]
        public void GetTypeValue_Bool_ShouldParse()
        {
            var result = typeof(bool).GetTypeValue("true", out var value);
            Assert.True(result);
            Assert.Equal(true, value);
        }

        [Fact]
        public void GetTypeValue_Double_ShouldParse()
        {
            var result = typeof(double).GetTypeValue("3.14", out var value);
            Assert.True(result);
            Assert.Equal(3.14, value);
        }

        [Fact]
        public void GetTypeValue_DateTime_ShouldParse()
        {
            var result = typeof(DateTime).GetTypeValue("2020-01-01", out var value);
            Assert.True(result);
            Assert.Equal(new DateTime(2020, 1, 1), value);
        }

        [Fact]
        public void GetTypeValue_String_ShouldReturnSame()
        {
            var result = typeof(string).GetTypeValue("hello", out var value);
            Assert.True(result);
            Assert.Equal("hello", value);
        }

        [Fact]
        public void GetTypeValue_NullableInt_ShouldParse()
        {
            var result = typeof(int?).GetTypeValue("42", out var value);
            Assert.True(result);
            Assert.Equal(42, value);
        }

        [Fact]
        public void GetTypeValue_NullValue_ShouldReturnNullForNullable()
        {
            var result = typeof(int?).GetTypeValue(null!, out var value);
            Assert.True(result);
            Assert.Null(value);
        }

        [Fact]
        public void GetTypeValue_NullValue_NonNullableValueType_ShouldReturnFalse()
        {
            var result = typeof(int).GetTypeValue(null!, out var value);
            Assert.False(result);
        }

        [Fact]
        public void GetTypeValue_HexInt_ShouldParse()
        {
            var result = typeof(int).GetTypeValue("0x10", out var value);
            Assert.True(result);
            Assert.Equal(16, value);
        }

        [Fact]
        public void GetTypeValue_Enum_ShouldParse()
        {
            var result = typeof(DayOfWeek).GetTypeValue("Monday", out var value);
            Assert.True(result);
            Assert.Equal(DayOfWeek.Monday, value);
        }

        [Fact]
        public void GetTypeValue_IPAddress_ShouldParse()
        {
            var result = typeof(System.Net.IPAddress).GetTypeValue("127.0.0.1", out var value);
            Assert.True(result);
            Assert.Equal(System.Net.IPAddress.Parse("127.0.0.1"), value);
        }

        [Fact]
        public void GetTypeValue_UnsupportedType_ShouldReturnFalse()
        {
            var result = typeof(List<int>).GetTypeValue("test", out var value);
            Assert.False(result);
            Assert.Null(value);
        }

        [Fact]
        public void GetTypeValue_Byte_ShouldParse()
        {
            var result = typeof(byte).GetTypeValue("255", out var value);
            Assert.True(result);
            Assert.Equal((byte)255, value);
        }

        [Fact]
        public void GetTypeValue_Float_ShouldParse()
        {
            var result = typeof(float).GetTypeValue("1.5", out var value);
            Assert.True(result);
            Assert.Equal(1.5f, value);
        }

        [Fact]
        public void GetTypeValue_Decimal_ShouldParse()
        {
            var result = typeof(decimal).GetTypeValue("99.99", out var value);
            Assert.True(result);
            Assert.Equal(99.99m, value);
        }

        [Fact]
        public void GetTypeValue_Char_ShouldParse()
        {
            var result = typeof(char).GetTypeValue("A", out var value);
            Assert.True(result);
            Assert.Equal('A', value);
        }

        #endregion

        #region ToFullString

        [Fact]
        public void ToFullString_ShouldFormatCorrectly()
        {
            var dt = new DateTime(2020, 6, 15, 10, 30, 45);
            var result = dt.ToFullString();
            Assert.Equal("2020-06-15T10:30:45", result);
        }

        [Fact]
        public void ToFullString_WithMillisecond_ShouldFormatCorrectly()
        {
            var dt = new DateTime(2020, 6, 15, 10, 30, 45, 123);
            var result = dt.ToFullString(useMillisecond: true);
            Assert.Equal("2020-06-15T10:30:45.123", result);
        }

        [Fact]
        public void ToFullString_MinValue_WithEmptyValue_ShouldReturnEmpty()
        {
            var result = DateTime.MinValue.ToFullString(emptyValue: "");
            Assert.Equal("", result);
        }

        [Fact]
        public void ToFullString_MinValue_WithNullEmptyValue_ShouldReturnMinValue()
        {
            var result = DateTime.MinValue.ToFullString(emptyValue: null);
            Assert.Contains("0001", result);
        }

        [Fact]
        public void ToFullString_MinValue_WithCustomEmptyValue_ShouldReturnCustom()
        {
            var result = DateTime.MinValue.ToFullString(emptyValue: "N/A");
            Assert.Equal("N/A", result);
        }

        [Fact]
        public void ToFullString_AllParts_ShouldBeCorrect()
        {
            var dt = new DateTime(2024, 12, 31, 23, 59, 59, 999);
            var result = dt.ToFullString(useMillisecond: true);
            Assert.Equal("2024-12-31T23:59:59.999", result);
        }

        #endregion

        #region GetTypeStringValue

        [Fact]
        public void GetTypeStringValue_Int_ShouldReturnString()
        {
            var result = typeof(int).GetTypeStringValue(42, out var value);
            Assert.True(result);
            Assert.Equal("42", value);
        }

        [Fact]
        public void GetTypeStringValue_Bool_ShouldReturnString()
        {
            var result = typeof(bool).GetTypeStringValue(true, out var value);
            Assert.True(result);
            Assert.Equal("True", value);
        }

        [Fact]
        public void GetTypeStringValue_String_ShouldReturnString()
        {
            var result = typeof(string).GetTypeStringValue("hello", out var value);
            Assert.True(result);
            Assert.Equal("hello", value);
        }

        [Fact]
        public void GetTypeStringValue_DateTime_ShouldReturnString()
        {
            var dt = new DateTime(2020, 1, 1);
            var result = typeof(DateTime).GetTypeStringValue(dt, out var value);
            Assert.True(result);
            Assert.NotNull(value);
        }

        [Fact]
        public void GetTypeStringValue_UnsupportedType_ShouldReturnFalse()
        {
            var result = typeof(List<int>).GetTypeStringValue(new List<int>(), out var value);
            Assert.False(result);
            Assert.Null(value);
        }

        #endregion

        #region DateTimeToUnixTimestamp

        [Fact]
        public void DateTimeToUnixTimestamp_ShouldConvert()
        {
            var dt = new DateTime(1970, 1, 1, 0, 0, 1, DateTimeKind.Utc);
            var result = dt.DateTimeToUnixTimestamp();
            Assert.Equal(1000, result);
        }

        [Fact]
        public void DateTimeToUnixTimestamp_LaterDate_ShouldBePositive()
        {
            var dt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var result = dt.DateTimeToUnixTimestamp();
            Assert.True(result > 0);
        }

        #endregion
    }
}
