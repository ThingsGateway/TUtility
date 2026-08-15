using System.Buffers;
using System.Text;

using Xunit;

namespace TUtility.Test.CommonTest
{
    public class ArrayHelperTests
    {
        #region ====== IsNullOrEmpty / HasValue ======

        [Fact]
        public void IsNullOrEmpty_ICollection_ShouldWork()
        {
            IReadOnlyCollection<int>? data = null;
            Assert.True(data.IsNullOrEmpty());
            data = new List<int>();
            Assert.True(data.IsNullOrEmpty());
            data = new List<int> { 1 };
            Assert.False(data.IsNullOrEmpty());
        }

        [Fact]
        public void HasValue_ShouldWork()
        {
            IReadOnlyCollection<int>? data = null;
            Assert.False(data.HasValue());
            data = new List<int>();
            Assert.False(data.HasValue());
            data = new List<int> { 1 };
            Assert.True(data.HasValue());
        }

        #endregion

        #region ====== ArrayExpandToLength (Array/Span/Memory) ======

        [Fact]
        public void ArrayExpandToLength_Array_ShouldExpandAndShrink()
        {
            int[] arr = { 1, 2 };
            var expanded = arr.ArrayExpandToLength(4);
            Assert.Equal(4, expanded.Length);
            var shrunk = expanded.ArrayExpandToLength(2);
            Assert.Equal(2, shrunk.Length);
        }

        [Fact]
        public void ArrayExpandToLength_Array_ShouldHandleNull()
        {
            int[]? arr = null;
            var result = arr.ArrayExpandToLength(3);
            Assert.Equal(3, result.Length);
        }

        [Fact]
        public void ArrayExpandToLength_Array_SameLength_ShouldReturnSame()
        {
            int[] arr = { 1, 2, 3 };
            var result = arr.ArrayExpandToLength(3);
            Assert.Same(arr, result);
        }

        [Fact]
        public void ArrayExpandToLength_Memory_ShouldExpandAndShrink()
        {
            Memory<int> mem = new int[] { 1, 2, 3 };
            var expanded = mem.ArrayExpandToLength(5);
            Assert.Equal(5, expanded.Length);
            var shrunk = expanded.ArrayExpandToLength(2);
            Assert.Equal(2, shrunk.Length);
        }

        [Fact]
        public void ArrayExpandToLength_Memory_Empty_ShouldReturnEmpty()
        {
            Memory<int> mem = Memory<int>.Empty;
            var result = mem.ArrayExpandToLength(5);
            Assert.False(result.IsEmpty);
        }

        [Fact]
        public void ArrayExpandToLength_ReadOnlyMemory_ShouldExpandAndShrink()
        {
            ReadOnlyMemory<int> mem = new int[] { 1, 2, 3 };
            var expanded = mem.ArrayExpandToLength(5);
            Assert.Equal(5, expanded.Length);
            var shrunk = expanded.ArrayExpandToLength(2);
            Assert.Equal(2, shrunk.Length);
        }

        [Fact]
        public void ArrayExpandToLength_Span_ShouldExpandAndShrink()
        {
            Span<int> span = stackalloc int[3] { 1, 2, 3 };
            var expanded = span.ArrayExpandToLength(5);
            Assert.Equal(5, expanded.Length);
            var shrunk = expanded.ArrayExpandToLength(2);
            Assert.Equal(2, shrunk.Length);
        }

        [Fact]
        public void ArrayExpandToLength_ReadOnlySpan_ShouldExpandAndShrink()
        {
            ReadOnlySpan<int> span = new int[] { 1, 2, 3 };
            var expanded = span.ArrayExpandToLength(5);
            Assert.Equal(5, expanded.Length);
            var shrunk = expanded.ArrayExpandToLength(2);
            Assert.Equal(2, shrunk.Length);
        }

        #endregion

        #region ====== ArrayExpandToLengthEven ======

        [Fact]
        public void ArrayExpandToLengthEven_Array_ShouldAddOneWhenOdd()
        {
            int[] arr = { 1, 2, 3 };
            var result = arr.ArrayExpandToLengthEven();
            Assert.Equal(4, result.Length);
        }

        [Fact]
        public void ArrayExpandToLengthEven_Array_ShouldKeepEven()
        {
            int[] arr = { 1, 2, 3, 4 };
            var result = arr.ArrayExpandToLengthEven();
            Assert.Equal(4, result.Length);
        }

        [Fact]
        public void ArrayExpandToLengthEven_Array_Null_ShouldReturnEmpty()
        {
            int[]? arr = null;
            var result = arr!.ArrayExpandToLengthEven();
            Assert.Empty(result);
        }

        [Fact]
        public void ArrayExpandToLengthEven_Memory_ShouldWork()
        {
            Memory<int> mem = new int[] { 1, 2, 3 };
            var result = mem.ArrayExpandToLengthEven();
            Assert.Equal(4, result.Length);
        }

        [Fact]
        public void ArrayExpandToLengthEven_ReadOnlyMemory_ShouldWork()
        {
            ReadOnlyMemory<int> mem = new int[] { 1, 2, 3 };
            var result = mem.ArrayExpandToLengthEven();
            Assert.Equal(4, result.Length);
        }

        #endregion

        #region ====== ToHex ======

        [Fact]
        public void ToHex_Span_ShouldConvertToHex()
        {
            ReadOnlySpan<byte> data = new byte[] { 0x0A, 0x1B, 0x2C };
            var result = data.ToHex();
            Assert.Equal("0A1B2C", result);
        }

        [Fact]
        public void ToHex_Empty_ShouldReturnEmpty()
        {
            ReadOnlySpan<byte> data = ReadOnlySpan<byte>.Empty;
            var result = data.ToHex();
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void ToHex_WithMaxLength_ShouldTruncate()
        {
            ReadOnlySpan<byte> data = new byte[] { 0x01, 0x02, 0x03, 0x04 };
            var result = data.ToHex(2);
            Assert.Equal("0102", result);
        }

        [Fact]
        public void ToHex_WithSeparator_ShouldAddSeparator()
        {
            ReadOnlySpan<byte> data = new byte[] { 0x01, 0x02, 0x03 };
            var result = data.ToHex("-");
            Assert.Equal("01-02-03", result);
        }

        [Fact]
        public void ToHex_WithSeparatorAndGroupSize_ShouldGroup()
        {
            ReadOnlySpan<byte> data = new byte[] { 0x01, 0x02, 0x03, 0x04 };
            var result = data.ToHex(" ", 2);
            Assert.Equal("0102 0304", result);
        }

        #endregion

        #region ====== ToStr ======

        [Fact]
        public void ToStr_ReadOnlySpan_ShouldConvertToString()
        {
            ReadOnlySpan<byte> data = Encoding.UTF8.GetBytes("Hello");
            var result = data.ToStr();
            Assert.Equal("Hello", result);
        }

        [Fact]
        public void ToStr_Empty_ShouldReturnEmpty()
        {
            ReadOnlySpan<byte> data = ReadOnlySpan<byte>.Empty;
            var result = data.ToStr();
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void ToStr_WithEncoding_ShouldUseEncoding()
        {
            ReadOnlySpan<byte> data = Encoding.Unicode.GetBytes("测试");
            var result = data.ToStr(Encoding.Unicode);
            Assert.Equal("测试", result);
        }

        #endregion

        #region ====== Substring ======

        [Fact]
        public void Substring_WithStartAndEnd_ShouldExtract()
        {
            ReadOnlySpan<char> source = "<tag>content</tag>".AsSpan();
            var result = source.Substring("<tag>".AsSpan(), "</tag>".AsSpan());
            Assert.Equal("content", result.ToString());
        }

        [Fact]
        public void Substring_StartNotFound_ShouldReturnEmpty()
        {
            ReadOnlySpan<char> source = "hello world".AsSpan();
            var result = source.Substring("missing".AsSpan(), "world".AsSpan());
            Assert.True(result.IsEmpty);
        }

        [Fact]
        public void Substring_EndNotFound_ShouldReturnEmpty()
        {
            ReadOnlySpan<char> source = "hello world".AsSpan();
            var result = source.Substring("hello ".AsSpan(), "missing".AsSpan());
            Assert.True(result.IsEmpty);
        }

        #endregion

        #region ====== ArrayRemoveDouble ======

        [Fact]
        public void ArrayRemoveDouble_ShouldRemoveFromBothEnds()
        {
            int[] arr = { 1, 2, 3, 4, 5 };
            var result = ArrayHelper.ArrayRemoveDouble(arr, 1, 1);
            Assert.Equal(new[] { 2, 3, 4 }, result);
        }

        [Fact]
        public void ArrayRemoveBegin_ShouldRemoveFromStart()
        {
            int[] arr = { 1, 2, 3, 4, 5 };
            var result = arr.ArrayRemoveBegin(2);
            Assert.Equal(new[] { 3, 4, 5 }, result);
        }

        [Fact]
        public void ArrayRemoveLast_ShouldRemoveFromEnd()
        {
            int[] arr = { 1, 2, 3, 4, 5 };
            var result = arr.ArrayRemoveLast(2);
            Assert.Equal(new[] { 1, 2, 3 }, result);
        }

        [Fact]
        public void ArrayRemoveDouble_EmptyArray_ShouldReturnEmpty()
        {
            int[] arr = Array.Empty<int>();
            var result = ArrayHelper.ArrayRemoveDouble(arr, 1, 1);
            Assert.Empty(result);
        }

        [Fact]
        public void ArrayRemoveDouble_RemoveAll_ShouldReturnEmpty()
        {
            int[] arr = { 1, 2, 3 };
            var result = ArrayHelper.ArrayRemoveDouble(arr, 1, 2);
            Assert.Empty(result);
        }

        [Fact]
        public void ArrayRemoveDouble_ReadOnlySpan_ShouldWork()
        {
            ReadOnlySpan<int> span = new int[] { 1, 2, 3, 4, 5 };
            var result = ArrayHelper.ArrayRemoveDouble(span, 1, 1);
            Assert.Equal(new[] { 2, 3, 4 }, result.ToArray());
        }

        [Fact]
        public void ArrayRemoveDouble_ReadOnlyMemory_ShouldWork()
        {
            ReadOnlyMemory<int> mem = new int[] { 1, 2, 3, 4, 5 };
            var result = ArrayHelper.ArrayRemoveDouble(mem, 1, 1);
            Assert.Equal(new[] { 2, 3, 4 }, result.ToArray());
        }

        #endregion

        #region ====== ArraySplitByLength ======

        [Fact]
        public void ArraySplitByLength_ShouldSplitCorrectly()
        {
            int[] arr = { 1, 2, 3, 4, 5, 6, 7 };
            var result = arr.ArraySplitByLength(3);
            Assert.Equal(3, result.Count);
            Assert.Equal(new[] { 1, 2, 3 }, result[0]);
            Assert.Equal(new[] { 4, 5, 6 }, result[1]);
            Assert.Equal(new[] { 7 }, result[2]);
        }

        [Fact]
        public void ArraySplitByLength_EmptyArray_ShouldReturnEmpty()
        {
            int[] arr = Array.Empty<int>();
            var result = arr.ArraySplitByLength(3);
            Assert.Empty(result);
        }

        [Fact]
        public void ArraySplitByLength_NullArray_ShouldReturnEmpty()
        {
            int[]? arr = null;
            var result = arr!.ArraySplitByLength(3);
            Assert.Empty(result);
        }

        #endregion

        #region ====== ChunkBetter ======

        [Fact]
        public void ChunkBetter_Memory_ShouldChunk()
        {
            ReadOnlyMemory<int> mem = new int[] { 1, 2, 3, 4, 5, 6, 7 };
            var result = mem.ChunkBetter(3).ToList();
            Assert.Equal(3, result.Count);
            Assert.Equal(new[] { 1, 2, 3 }, result[0].ToArray());
            Assert.Equal(new[] { 4, 5, 6 }, result[1].ToArray());
            Assert.Equal(new[] { 7 }, result[2].ToArray());
        }

        [Fact]
        public void ChunkBetter_Sequence_ShouldChunk()
        {
            var data = new byte[] { 1, 2, 3, 4, 5 };
            var sequence = new ReadOnlySequence<byte>(data);
            var result = sequence.ChunkBetter(2).ToList();
            Assert.Equal(3, result.Count);
        }

        #endregion

        #region ====== CopyArray ======

        [Fact]
        public void CopyArray_ShouldCreateShallowCopy()
        {
            int[] arr = { 1, 2, 3 };
            var copy = arr.CopyArray();
            Assert.NotSame(arr, copy);
            Assert.Equal(arr, copy);
        }

        [Fact]
        public void CopyArray_Null_ShouldReturnEmpty()
        {
            int[]? arr = null;
            var result = arr!.CopyArray();
            Assert.Empty(result);
        }

        #endregion

        #region ====== ToArray ======

        [Fact]
        public void ToArray_ShouldConvertCollection()
        {
            var list = new List<int> { 1, 2, 3 };
            var arr = list.ToArray();
            Assert.Equal(new[] { 1, 2, 3 }, arr);
        }

        [Fact]
        public void ToArray_EmptyCollection_ShouldReturnEmpty()
        {
            var list = new List<int>();
            var arr = list.ToArray();
            Assert.Empty(arr);
        }

        #endregion

        #region ====== IsIn ======

        [Fact]
        public void IsIn_ShouldReturnTrueWhenInValues()
        {
            Assert.True(2.IsIn(1, 2, 3));
            Assert.False(5.IsIn(1, 2, 3));
        }

        [Fact]
        public void IsIn_NullValue_ShouldReturnFalse()
        {
            string? s = null;
            Assert.False(s.IsIn("a", "b"));
        }

        #endregion
    }
}
