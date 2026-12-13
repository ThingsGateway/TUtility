using Xunit;

namespace TUtility.Test;

/// <summary>验证点阵文本的字形拼接、行布局和不可显示字符的替代行为。</summary>
public class DotMatrixGeneratorTests
{
    /// <summary>混合大小写必须按行横向拼接，并保留字距和每个字形的空白列。</summary>
    [Fact]
    public void Generate_MixedCaseText_ComposesGlyphsByRow()
    {
        var expectedRows = new[]
        {
            " ###  #    ",
            "#   # #    ",
            "#   # # ## ",
            "##### ##  #",
            "#   # #   #",
            "#   # #   #",
            "#   # #### ",
        };

        Assert.Equal(string.Join(Environment.NewLine, expectedRows) + Environment.NewLine,
            DotMatrixGenerator.Generate("Ab"));
    }

    /// <summary>指定前景字符与字距时，背景及文本中的空格仍占据原有位置。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Generate_CustomPixelAndSpacing_PreservesWhitespace(int spacing)
    {
        var rows = DotMatrixGenerator.Generate("I I", '*', spacing).Split(Environment.NewLine);
        var gap = new string(' ', 7 + spacing * 2);

        Assert.Equal($" ***{gap}*** ", rows[0]);
        Assert.Equal($"  *{new string(' ', 9 + spacing * 2)}*  ", rows[1]);
        Assert.Equal(15 + spacing * 2, rows[0].Length);
        Assert.Equal(string.Empty, rows[^1]);
    }

    /// <summary>各种换行形式和中间空行都应保持输入行的顺序及七行字高。</summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Generate_LineBreaks_PreservesEmptyLines(string newline)
    {
        var expected = DotMatrixGenerator.Generate("A")
            + string.Concat(Enumerable.Repeat(Environment.NewLine, 7))
            + DotMatrixGenerator.Generate("1!");

        Assert.Equal(expected, DotMatrixGenerator.Generate($"A{newline}{newline}1!"));
    }

    /// <summary>结尾的换行代表一个空输入行，仍输出完整字高。</summary>
    [Fact]
    public void Generate_TrailingLineBreak_PreservesLastEmptyLine()
    {
        var expected = DotMatrixGenerator.Generate("A")
            + string.Concat(Enumerable.Repeat(Environment.NewLine, 7));

        Assert.Equal(expected, DotMatrixGenerator.Generate("A\n"));
    }

    /// <summary>中文、辅助平面字符及控制字符均替换为单个问号，不拆开代理项对。</summary>
    [Theory]
    [InlineData("中")]
    [InlineData("😀")]
    [InlineData("\t")]
    public void Generate_UnsupportedCharacter_UsesOneQuestionMark(string text)
    {
        Assert.Equal(DotMatrixGenerator.Generate("?"), DotMatrixGenerator.Generate(text));
    }

    /// <summary>没有输入文本时不产生空白横幅。</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Generate_EmptyText_ReturnsEmpty(string? text)
    {
        Assert.Equal(string.Empty, DotMatrixGenerator.Generate(text));
    }

    /// <summary>负字距在入口处报错，不依赖文本是否足以进入拼接分支。</summary>
    [Fact]
    public void Generate_NegativeSpacing_Throws()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            static () => DotMatrixGenerator.Generate("A", spacing: -1));

        Assert.Equal("spacing", exception.ParamName);
    }

    /// <summary>紧凑字形将七行像素合并成四行，细字母两侧不再保留多余空列。</summary>
    [Fact]
    public void GenerateCompact_NarrowGlyph_CombinesPixelsAndTrimsEmptyColumns()
    {
        var expected = string.Join(Environment.NewLine, "▀█▀", " █ ", " █ ", "▀▀▀", string.Empty);

        Assert.Equal(expected, DotMatrixGenerator.GenerateCompact("I"));
    }

    /// <summary>上下半格可单独点亮，紧凑字形之间仍使用指定的空白字距。</summary>
    [Fact]
    public void GenerateCompact_SpacedSymbols_PreservesIndependentHalfPixels()
    {
        var expected = string.Join(Environment.NewLine, "█  █", "█  █", "▀  █", "▀  ▀", string.Empty);

        Assert.Equal(expected, DotMatrixGenerator.GenerateCompact("!|", spacing: 2));
    }

    /// <summary>紧凑模式的每个输入行各占四行，尾行缺少的下半像素不会借用下一输入行。</summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void GenerateCompact_LineBreaks_KeepsGlyphBlocksSeparate(string newline)
    {
        var expected = DotMatrixGenerator.GenerateCompact("I")
            + string.Concat(Enumerable.Repeat(Environment.NewLine, 4))
            + DotMatrixGenerator.GenerateCompact("!");

        Assert.Equal(expected, DotMatrixGenerator.GenerateCompact($"I{newline}{newline}!"));
    }

    /// <summary>两个实际产品名称在常见的八十列终端中均保留完整横幅。</summary>
    [Theory]
    [InlineData("TGateway", 47)]
    [InlineData("TScada", 35)]
    public void GenerateCompact_ProductName_FitsEightyColumns(string text, int expectedWidth)
    {
        var rows = DotMatrixGenerator.GenerateCompact(text).Split(Environment.NewLine);

        Assert.Equal(5, rows.Length);
        Assert.All(rows[..4], row => Assert.Equal(expectedWidth, row.Length));
        Assert.Equal(string.Empty, rows[^1]);
    }
}
