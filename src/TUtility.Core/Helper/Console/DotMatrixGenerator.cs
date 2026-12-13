using System.Text;

namespace TUtility;

/// <summary>生成等宽字符点阵和适应终端宽度的启动横幅。</summary>
public static class DotMatrixGenerator
{
    /// <summary>每个字形占用的点阵列数，空白列也保留以保证对齐。</summary>
    private const int GlyphWidth = 5;

    /// <summary>每行文本对应的点阵行数。</summary>
    private const int GlyphHeight = 7;

    /// <summary>生成点阵文本，支持可打印 ASCII 字符并保留字母大小写。</summary>
    /// <param name="text">待生成的文本；空值或空字符串返回空字符串。</param>
    /// <param name="pixel">用于绘制点阵的前景字符，背景使用空格。</param>
    /// <param name="spacing">相邻字形之间的空格数，必须大于或等于零。</param>
    /// <returns>每行以当前平台换行符结束的点阵文本，可直接传给 Console.Write。</returns>
    /// <remarks>支持 CRLF、LF 和 CR 换行；每个输入行生成七行，不自动折行。未知 Unicode 字符按单个问号显示。</remarks>
    /// <exception cref="ArgumentOutOfRangeException">字距小于零。</exception>
    public static string Generate(string? text, char pixel = '#', int spacing = 1)
        => Render(text, pixel, spacing, compact: false);

    /// <summary>生成四行高的紧凑横幅，用半格方块连接笔画，并收紧字形两侧的空白。</summary>
    /// <param name="text">待生成的文本；空值或空字符串返回空字符串。</param>
    /// <param name="spacing">相邻字形之间的空格数，必须大于或等于零。</param>
    /// <returns>使用空格及 Unicode 方块绘制、每行以当前平台换行符结束的横幅。</returns>
    /// <remarks>适合支持 Unicode 的等宽终端；保留大小写和输入换行，空格占三列，未知字符显示为问号。</remarks>
    /// <exception cref="ArgumentOutOfRangeException">字距小于零。</exception>
    public static string GenerateCompact(string? text, int spacing = 1)
        => Render(text, '#', spacing, compact: true);

    /// <summary>按实际产品名绘制启动横幅，使用空格底色避免终端缺字或全角字符错位。</summary>
    /// <remarks>彩色横幅使用大写字形。重定向、禁用颜色或无法完整绘制时保留原文和大小写。</remarks>
    public static void WriteBanner(string text)
    {
        if (Console.IsOutputRedirected || Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 }
            || Environment.GetEnvironmentVariable("TERM") == "dumb")
        {
            Console.WriteLine(text);
            return;
        }

        var rows = GenerateBannerRows(text, Console.WindowWidth);
        if (rows.Length == 0)
        {
            Console.WriteLine(text);
            return;
        }

        var spaces = new string(' ', rows[0].Length);
        var background = Console.BackgroundColor;
        var ink = background is ConsoleColor.White or ConsoleColor.Gray or ConsoleColor.Yellow
            ? ConsoleColor.Black : ConsoleColor.White;
        try
        {
            Console.WriteLine();
            for (var row = 0; row < rows.Length; row++)
            {
                var pixels = rows[row].AsSpan();
                while (!pixels.IsEmpty)
                {
                    var color = pixels[0] switch
                    {
                        ' ' => background,
                        '+' when row == 0 => ConsoleColor.Cyan,
                        '+' when row <= rows.Length / 2 => ConsoleColor.DarkCyan,
                        '+' => ConsoleColor.Blue,
                        _ => ink
                    };
                    SetBannerBackground(color);
                    var length = pixels.IndexOfAnyExcept(pixels[0]);
                    if (length < 0)
                        length = pixels.Length;
                    Console.Out.Write(spaces.AsSpan(0, length));
                    pixels = pixels[length..];
                }
                SetBannerBackground(background);
                Console.WriteLine();
            }
            Console.WriteLine();
        }
        finally
        {
            SetBannerBackground(background);
        }
    }

    /// <summary>拼接五行宽体字形，首字符使用加号标识强调色。较长名称改用标准点阵，末列留空以免自动折行。</summary>
    /// <returns>等宽点阵行；不支持的字符或宽度不足时返回空数组，由调用方输出完整原文。</returns>
    internal static string[] GenerateBannerRows(string text, int columns)
    {
        if (text.Length == 0 || text.Length >= columns)
            return [];

        var name = text.ToUpperInvariant();
        StringBuilder[] lines = [new(), new(), new(), new(), new()];
        for (var index = 0; index < name.Length; index++)
        {
            var glyph = GetBannerGlyph(name[index]);
            if (glyph.Length == 0)
                return [];

            for (var row = 0; row < lines.Length; row++)
            {
                lines[row].Append("  ");
                lines[row].Append(index == 0 ? glyph[row].Replace('#', '+') : glyph[row]);
            }
        }

        if (lines[0].Length < columns)
            return Array.ConvertAll(lines, static line => line.ToString().Replace('.', ' '));

        if (name.Length * (GlyphWidth + 1) > columns)
            return [];

        var rows = Generate(name).TrimEnd('\r', '\n').Split(Environment.NewLine);
        for (var row = 0; row < rows.Length; row++)
            rows[row] = rows[row][..GlyphWidth].Replace('#', '+') + rows[row][GlyphWidth..];
        return rows;
    }

    /// <summary>适配终端约 1:2 的字格比例。每个字符的五行等宽，点号表示留白。</summary>
    private static string[] GetBannerGlyph(char character) => character switch
    {
        'A' => [".#####.", "##...##", "#######", "##...##", "##...##"],
        'B' => ["######.", "##...##", "######.", "##...##", "######."],
        'C' => [".######", "##.....", "##.....", "##.....", ".######"],
        'D' => ["######.", "##...##", "##...##", "##...##", "######."],
        'E' => ["#######", "##.....", "#####..", "##.....", "#######"],
        'F' => ["#######", "##.....", "#####..", "##.....", "##....."],
        'G' => [".######", "##.....", "##..###", "##...##", ".######"],
        'H' => ["##...##", "##...##", "#######", "##...##", "##...##"],
        'I' => ["######", "..##..", "..##..", "..##..", "######"],
        'J' => [".######", "....##.", "....##.", "##..##.", ".####.."],
        'K' => ["##...##", "##..##.", "#####..", "##..##.", "##...##"],
        'L' => ["##.....", "##.....", "##.....", "##.....", "#######"],
        'M' => ["##.....##", "####.####", "##.###.##", "##.....##", "##.....##"],
        'N' => ["###..##", "####.##", "##.#.##", "##.####", "##..###"],
        'O' => [".#####.", "##...##", "##...##", "##...##", ".#####."],
        'P' => ["######.", "##...##", "######.", "##.....", "##....."],
        'Q' => [".#####.", "##...##", "##...##", "##..##.", ".####.#"],
        'R' => ["######.", "##...##", "######.", "##..##.", "##...##"],
        'S' => [".######", "##.....", ".#####.", ".....##", "######."],
        'T' => ["########", "...##...", "...##...", "...##...", "...##..."],
        'U' => ["##...##", "##...##", "##...##", "##...##", ".#####."],
        'V' => ["##....##", "##....##", ".##..##.", "..####..", "...##..."],
        'W' => ["##.....##", "##.....##", "##..#..##", "##.###.##", ".###.###."],
        'X' => ["##...##", ".##.##.", "..###..", ".##.##.", "##...##"],
        'Y' => ["##....##", ".##..##.", "..####..", "...##...", "...##..."],
        'Z' => ["#######", "....##.", "..###..", ".##....", "#######"],
        '0' => [".#####.", "##..###", "##.#.##", "###..##", ".#####."],
        '1' => [".###..", "..##..", "..##..", "..##..", "######"],
        '2' => ["######.", ".....##", ".#####.", "##.....", "#######"],
        '3' => ["######.", ".....##", "..####.", ".....##", "######."],
        '4' => ["##..##.", "##..##.", "#######", "....##.", "....##."],
        '5' => ["#######", "##.....", "######.", ".....##", "######."],
        '6' => [".######", "##.....", "######.", "##...##", ".#####."],
        '7' => ["#######", "....##.", "...##..", "..##...", "..##..."],
        '8' => [".#####.", "##...##", ".#####.", "##...##", ".#####."],
        '9' => [".#####.", "##...##", ".######", ".....##", "######."],
        '.' => ["..", "..", "..", "..", "##"],
        '-' => [".....", ".....", "#####", ".....", "....."],
        '_' => [".....", ".....", ".....", ".....", "#####"],
        _ => []
    };

    /// <summary>Unix 终端未指定底色时返回 -1，只能通过重置颜色恢复终端默认值。</summary>
    private static void SetBannerBackground(ConsoleColor color)
    {
        if ((int)color < 0)
            Console.ResetColor();
        else
            Console.BackgroundColor = color;
    }

    /// <summary>按点阵行拼接文本，普通模式保留完整字格，紧凑模式每两行合并为一个终端字符。</summary>
    /// <remarks>紧凑模式仅裁掉整个字形都未占用的边列，内部留白和相邻字形的字距保持不变。</remarks>
    private static string Render(string? text, char pixel, int spacing, bool compact)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(spacing);

        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var result = new StringBuilder();
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            for (var row = 0; row < GlyphHeight; row += compact ? 2 : 1)
            {
                var firstCharacter = true;
                foreach (var character in line.EnumerateRunes())
                {
                    if (!firstCharacter)
                        result.Append(' ', spacing);
                    firstCharacter = false;

                    var glyph = GetGlyph(character.Value);
                    var firstColumn = GlyphWidth - 1;
                    var lastColumn = 0;
                    if (compact)
                    {
                        var occupied = 0;
                        foreach (var glyphRow in glyph)
                            occupied |= glyphRow;

                        if (occupied == 0)
                            firstColumn = 2;
                        else
                        {
                            while ((occupied & (1 << firstColumn)) == 0)
                                firstColumn--;
                            while ((occupied & (1 << lastColumn)) == 0)
                                lastColumn++;
                        }
                    }

                    var upper = glyph[row];
                    var lower = row + 1 < GlyphHeight ? glyph[row + 1] : 0;
                    for (var column = firstColumn; column >= lastColumn; column--)
                    {
                        if (compact)
                        {
                            var state = ((upper >> column) & 1) | (((lower >> column) & 1) << 1);
                            result.Append(" ▀▄█"[state]);
                        }
                        else
                            result.Append((upper & (1 << column)) != 0 ? pixel : ' ');
                    }
                }

                result.AppendLine();
            }
        }

        return result.ToString();
    }

    /// <summary>取得字形从上到下的七行位图，每行低五位从高到低对应从左到右的像素。</summary>
    /// <remarks>常量集合由编译器存储为只读数据；未收录的 Unicode 码点使用问号字形。</remarks>
    private static ReadOnlySpan<byte> GetGlyph(int character) => character switch
    {
        ' ' => [0, 0, 0, 0, 0, 0, 0],
        '!' => [4, 4, 4, 4, 4, 0, 4],
        '"' => [10, 10, 10, 0, 0, 0, 0],
        '#' => [10, 31, 10, 10, 31, 10, 0],
        '$' => [4, 15, 20, 14, 5, 30, 4],
        '%' => [24, 25, 2, 4, 8, 19, 3],
        '&' => [12, 18, 20, 8, 21, 18, 13],
        '\'' => [4, 4, 8, 0, 0, 0, 0],
        '(' => [2, 4, 8, 8, 8, 4, 2],
        ')' => [8, 4, 2, 2, 2, 4, 8],
        '*' => [0, 4, 21, 14, 21, 4, 0],
        '+' => [0, 4, 4, 31, 4, 4, 0],
        ',' => [0, 0, 0, 0, 0, 4, 8],
        '-' => [0, 0, 0, 31, 0, 0, 0],
        '.' => [0, 0, 0, 0, 0, 0, 4],
        '/' => [1, 2, 2, 4, 8, 8, 16],
        '0' => [14, 17, 19, 21, 25, 17, 14],
        '1' => [4, 12, 4, 4, 4, 4, 14],
        '2' => [14, 17, 1, 2, 4, 8, 31],
        '3' => [30, 1, 1, 14, 1, 1, 30],
        '4' => [2, 6, 10, 18, 31, 2, 2],
        '5' => [31, 16, 16, 30, 1, 1, 30],
        '6' => [14, 16, 16, 30, 17, 17, 14],
        '7' => [31, 1, 2, 4, 8, 8, 8],
        '8' => [14, 17, 17, 14, 17, 17, 14],
        '9' => [14, 17, 17, 15, 1, 1, 14],
        ':' => [0, 4, 0, 0, 4, 0, 0],
        ';' => [0, 4, 0, 0, 4, 4, 8],
        '<' => [1, 2, 4, 8, 4, 2, 1],
        '=' => [0, 0, 31, 0, 31, 0, 0],
        '>' => [16, 8, 4, 2, 4, 8, 16],
        '@' => [14, 17, 23, 21, 23, 16, 14],
        'A' => [14, 17, 17, 31, 17, 17, 17],
        'B' => [30, 17, 17, 30, 17, 17, 30],
        'C' => [14, 17, 16, 16, 16, 17, 14],
        'D' => [30, 17, 17, 17, 17, 17, 30],
        'E' => [31, 16, 16, 30, 16, 16, 31],
        'F' => [31, 16, 16, 30, 16, 16, 16],
        'G' => [14, 17, 16, 23, 17, 17, 15],
        'H' => [17, 17, 17, 31, 17, 17, 17],
        'I' => [14, 4, 4, 4, 4, 4, 14],
        'J' => [7, 2, 2, 2, 2, 18, 12],
        'K' => [17, 18, 20, 24, 20, 18, 17],
        'L' => [16, 16, 16, 16, 16, 16, 31],
        'M' => [17, 27, 21, 21, 17, 17, 17],
        'N' => [17, 25, 21, 19, 17, 17, 17],
        'O' => [14, 17, 17, 17, 17, 17, 14],
        'P' => [30, 17, 17, 30, 16, 16, 16],
        'Q' => [14, 17, 17, 17, 21, 18, 13],
        'R' => [30, 17, 17, 30, 20, 18, 17],
        'S' => [15, 16, 16, 14, 1, 1, 30],
        'T' => [31, 4, 4, 4, 4, 4, 4],
        'U' => [17, 17, 17, 17, 17, 17, 14],
        'V' => [17, 17, 17, 17, 17, 10, 4],
        'W' => [17, 17, 17, 21, 21, 21, 10],
        'X' => [17, 17, 10, 4, 10, 17, 17],
        'Y' => [17, 17, 10, 4, 4, 4, 4],
        'Z' => [31, 1, 2, 4, 8, 16, 31],
        '[' => [14, 8, 8, 8, 8, 8, 14],
        '\\' => [16, 8, 8, 4, 2, 2, 1],
        ']' => [14, 2, 2, 2, 2, 2, 14],
        '^' => [4, 10, 17, 0, 0, 0, 0],
        '_' => [0, 0, 0, 0, 0, 0, 31],
        '`' => [8, 4, 2, 0, 0, 0, 0],
        'a' => [0, 0, 14, 1, 15, 17, 15],
        'b' => [16, 16, 22, 25, 17, 17, 30],
        'c' => [0, 0, 14, 16, 16, 17, 14],
        'd' => [1, 1, 13, 19, 17, 17, 15],
        'e' => [0, 0, 14, 17, 31, 16, 14],
        'f' => [6, 9, 8, 28, 8, 8, 8],
        'g' => [0, 14, 17, 17, 15, 1, 14],
        'h' => [16, 16, 22, 25, 17, 17, 17],
        'i' => [4, 0, 12, 4, 4, 4, 14],
        'j' => [2, 0, 6, 2, 2, 18, 12],
        'k' => [16, 16, 18, 20, 24, 20, 18],
        'l' => [12, 4, 4, 4, 4, 4, 14],
        'm' => [0, 0, 26, 21, 21, 17, 17],
        'n' => [0, 0, 22, 25, 17, 17, 17],
        'o' => [0, 0, 14, 17, 17, 17, 14],
        'p' => [0, 0, 30, 17, 30, 16, 16],
        'q' => [0, 0, 15, 17, 15, 1, 1],
        'r' => [0, 0, 22, 25, 16, 16, 16],
        's' => [0, 0, 15, 16, 14, 1, 30],
        't' => [8, 8, 28, 8, 8, 9, 6],
        'u' => [0, 0, 17, 17, 17, 19, 13],
        'v' => [0, 0, 17, 17, 17, 10, 4],
        'w' => [0, 0, 17, 17, 21, 21, 10],
        'x' => [0, 0, 17, 10, 4, 10, 17],
        'y' => [0, 0, 17, 17, 15, 1, 14],
        'z' => [0, 0, 31, 2, 4, 8, 31],
        '{' => [2, 4, 4, 8, 4, 4, 2],
        '|' => [4, 4, 4, 4, 4, 4, 4],
        '}' => [8, 4, 4, 2, 4, 4, 8],
        '~' => [0, 0, 8, 21, 2, 0, 0],
        _ => [14, 17, 1, 2, 4, 0, 4],
    };
}
