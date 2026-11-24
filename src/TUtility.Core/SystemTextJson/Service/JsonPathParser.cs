using System.Globalization;

namespace TUtility.Json.Extension;

/// <summary>
/// 按 JsonPathPlus 的手写跨度解析方式将 JSONPath 编译为选择器。
/// </summary>
/// <remarks>
/// 此解析器移植自 DimQ1/JsonPathPlus 的 JsonPathParser，并将其宽松错误处理收紧为显式失败，
/// 以免无效 MQTT 字段路径退化为部分路径后误更新变量。
/// </remarks>
internal static class JsonPathParser
{
    /// <summary>
    /// 标记递归下降中的单一下标选择器，避免与切片结束下标混淆。
    /// </summary>
    private const int RecursiveIndexMarker = int.MinValue;

    /// <summary>
    /// 将路径解析为可由 JSON 元素遍历器直接执行的选择器。
    /// </summary>
    /// <param name="expression">JSONPath 表达式。</param>
    /// <param name="segments">解析后的选择器。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>表达式是否完整有效。</returns>
    public static bool TryParse(
        string expression,
        out List<JsonPathSegment> segments,
        out string? error)
    {
        segments = new List<JsonPathSegment>();
        error = null;
        if (expression == null)
        {
            error = "JSONPath cannot be empty.";
            return false;
        }

        var path = expression.AsSpan().Trim();
        if (path.IsEmpty || path.SequenceEqual("$"))
            return true;

        if (path[0] == '$')
        {
            path = path[1..];
            if (path.IsEmpty)
                return true;
            if (path[0] is not ('.' or '['))
            {
                error = "The JSONPath root must be followed by a dot or bracket selector.";
                return false;
            }
        }

        while (!path.IsEmpty)
        {
            if (TryParseRecursiveSegment(ref path, segments, out error))
            {
                if (error != null)
                    return false;
                continue;
            }

            if (path[0] == '.')
            {
                path = path[1..];
                if (path.IsEmpty || path[0] is '.' or '[')
                {
                    error = "The JSONPath dot selector is missing a property name.";
                    return false;
                }
            }

            if (path[0] == '[')
            {
                if (!TryParseBracketSegment(ref path, segments, false, out error))
                    return false;
                if (!path.IsEmpty && path[0] is not ('.' or '['))
                {
                    error = "Invalid characters follow the JSONPath bracket selector.";
                    return false;
                }
                continue;
            }

            if (!TryParsePropertySegment(ref path, segments, false, out error))
                return false;
        }

        return segments.Count > 0;
    }

    /// <summary>
    /// 解析递归下降后的属性、通配符、下标或切片选择器。
    /// </summary>
    /// <param name="path">尚未解析的路径。</param>
    /// <param name="segments">选择器集合。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>当前位置是否为递归下降选择器。</returns>
    private static bool TryParseRecursiveSegment(
        ref ReadOnlySpan<char> path,
        List<JsonPathSegment> segments,
        out string? error)
    {
        error = null;
        if (path.Length < 2 || path[0] != '.' || path[1] != '.')
            return false;

        path = path[2..];
        if (path.IsEmpty)
        {
            error = "The JSONPath recursive descent selector is missing a target.";
            return true;
        }

        if (path[0] == '[')
            TryParseBracketSegment(ref path, segments, true, out error);
        else
            TryParsePropertySegment(ref path, segments, true, out error);

        return true;
    }

    /// <summary>
    /// 解析点号形式的普通或递归属性选择器。
    /// </summary>
    /// <param name="path">尚未解析的路径。</param>
    /// <param name="segments">选择器集合。</param>
    /// <param name="recursive">是否为递归下降选择器。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>属性选择器是否有效。</returns>
    private static bool TryParsePropertySegment(
        ref ReadOnlySpan<char> path,
        List<JsonPathSegment> segments,
        bool recursive,
        out string? error)
    {
        error = null;
        var end = path.IndexOfAny('.', '[');
        var name = end < 0 ? path : path[..end];
        if (name.IsEmpty)
        {
            error = "JSONPath property name cannot be empty.";
            return false;
        }

        if (name.SequenceEqual("*"))
        {
            segments.Add(new JsonPathSegment(
                recursive ? "*" : null,
                -1,
                -1,
                recursive ? JsonPathSegmentType.RecursiveDescent : JsonPathSegmentType.Wildcard));
        }
        else
        {
            segments.Add(new JsonPathSegment(
                name.ToString(),
                -1,
                -1,
                recursive ? JsonPathSegmentType.RecursiveDescent : JsonPathSegmentType.Property));
        }

        path = end < 0 ? ReadOnlySpan<char>.Empty : path[end..];
        return true;
    }

    /// <summary>
    /// 解析括号形式的属性、下标、切片、联合、通配符或过滤选择器。
    /// </summary>
    /// <param name="path">尚未解析的路径。</param>
    /// <param name="segments">选择器集合。</param>
    /// <param name="recursive">是否为递归下降选择器。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>括号选择器是否有效。</returns>
    private static bool TryParseBracketSegment(
        ref ReadOnlySpan<char> path,
        List<JsonPathSegment> segments,
        bool recursive,
        out string? error)
    {
        error = null;
        var close = FindMatchingCloseBracket(path);
        if (close < 0)
        {
            error = "The JSONPath bracket selector is not closed.";
            return false;
        }

        var inner = path[1..close].Trim();
        path = path[(close + 1)..];
        if (inner.IsEmpty)
        {
            error = "JSONPath bracket selector cannot be empty.";
            return false;
        }

        if (inner.SequenceEqual("*"))
        {
            segments.Add(new JsonPathSegment(
                recursive ? "*" : null,
                -1,
                -1,
                recursive ? JsonPathSegmentType.RecursiveDescent : JsonPathSegmentType.Wildcard));
            return true;
        }

        if (TryParseFilter(inner, out var filterExpression))
        {
            if (recursive)
            {
                error = "A JSONPath filter selector cannot directly follow recursive descent.";
                return false;
            }
            segments.Add(new JsonPathSegment(
                null,
                -1,
                -1,
                JsonPathSegmentType.Filter,
                FilterExpression: filterExpression));
            return true;
        }

        if (TryParseUnion(inner, out var indexUnion, out var propertyUnion, out error))
        {
            if (recursive)
            {
                error = "A JSONPath union selector cannot directly follow recursive descent.";
                return false;
            }

            if (indexUnion != null)
            {
                segments.Add(new JsonPathSegment(
                    null,
                    -1,
                    -1,
                    JsonPathSegmentType.ArrayUnion,
                    ArrayUnionIndices: indexUnion));
            }
            else
            {
                segments.Add(new JsonPathSegment(
                    null,
                    -1,
                    -1,
                    JsonPathSegmentType.PropertyUnion,
                    PropertyUnionNames: propertyUnion));
            }
            return true;
        }
        if (error != null)
            return false;

        if (TryParseQuotedProperty(inner, out var propertyName, out error))
        {
            if (recursive)
            {
                segments.Add(new JsonPathSegment(
                    propertyName,
                    -1,
                    -1,
                    JsonPathSegmentType.RecursiveDescent));
            }
            else
            {
                segments.Add(new JsonPathSegment(
                    propertyName,
                    -1,
                    -1,
                    JsonPathSegmentType.Property));
            }
            return true;
        }
        if (error != null)
            return false;

        if (TryParseArrayRange(inner, out var rangeStart, out var rangeEnd))
        {
            segments.Add(new JsonPathSegment(
                null,
                rangeStart,
                rangeEnd,
                recursive ? JsonPathSegmentType.RecursiveDescent : JsonPathSegmentType.ArrayRange));
            return true;
        }

        if (int.TryParse(inner, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            segments.Add(new JsonPathSegment(
                null,
                index,
                recursive ? RecursiveIndexMarker : -1,
                recursive ? JsonPathSegmentType.RecursiveDescent : JsonPathSegmentType.ArrayIndex));
            return true;
        }

        error = "Unrecognized JSONPath bracket selector.";
        return false;
    }

    /// <summary>
    /// 解析单个带引号的属性名称并处理反斜杠转义。
    /// </summary>
    /// <param name="inner">括号选择器正文。</param>
    /// <param name="propertyName">属性名称。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>正文是否为单个属性选择器。</returns>
    private static bool TryParseQuotedProperty(
        ReadOnlySpan<char> inner,
        out string? propertyName,
        out string? error)
    {
        propertyName = null;
        error = null;
        if (inner.Length < 2 || inner[0] is not ('\'' or '"'))
            return false;
        if (inner[^1] != inner[0])
        {
            error = "The JSONPath property selector has an unclosed quote.";
            return false;
        }
        if (ContainsUnquotedSeparator(inner[1..^1], ','))
            return false;
        if (!TryUnescapeString(inner[1..^1], out var value))
        {
            error = "The JSONPath property selector contains an invalid escape.";
            return false;
        }

        propertyName = value;
        return true;
    }

    /// <summary>
    /// 解析 JsonPathPlus 支持的数组下标联合或属性名称联合。
    /// </summary>
    /// <param name="inner">括号选择器正文。</param>
    /// <param name="indexUnion">数组下标联合。</param>
    /// <param name="propertyUnion">属性名称联合。</param>
    /// <param name="error">解析失败原因。</param>
    /// <returns>正文是否为有效联合选择器。</returns>
    private static bool TryParseUnion(
        ReadOnlySpan<char> inner,
        out int[]? indexUnion,
        out string[]? propertyUnion,
        out string? error)
    {
        indexUnion = null;
        propertyUnion = null;
        error = null;
        if (!ContainsUnquotedSeparator(inner, ','))
            return false;

        var partCount = CountUnquotedSeparators(inner, ',') + 1;
        var indices = new List<int>(partCount);
        var allIndices = true;
        foreach (var part in SplitAndTrim(inner, ','))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
            {
                allIndices = false;
                break;
            }
            indices.Add(index);
        }
        if (allIndices && indices.Count == partCount)
        {
            indexUnion = indices.ToArray();
            return true;
        }

        var properties = new List<string>(partCount);
        foreach (var part in SplitAndTrim(inner, ','))
        {
            if (!TryParseQuotedProperty(part, out var property, out error) || property == null)
            {
                error ??= "Names in a JSONPath property union must be quoted.";
                return false;
            }
            properties.Add(property);
        }

        propertyUnion = properties.ToArray();
        return propertyUnion.Length == partCount;
    }

    /// <summary>
    /// 解析排他结束下标形式的数组切片。
    /// </summary>
    /// <param name="inner">括号选择器正文。</param>
    /// <param name="start">切片起始下标。</param>
    /// <param name="end">切片排他结束下标。</param>
    /// <returns>正文是否为有效切片。</returns>
    private static bool TryParseArrayRange(ReadOnlySpan<char> inner, out int start, out int end)
    {
        start = 0;
        end = 0;
        var colon = inner.IndexOf(':');
        if (colon < 0 || inner[(colon + 1)..].IndexOf(':') >= 0)
            return false;

        var startPart = inner[..colon].Trim();
        var endPart = inner[(colon + 1)..].Trim();
        if (!startPart.IsEmpty &&
            !int.TryParse(startPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out start))
            return false;
        if (!endPart.IsEmpty &&
            !int.TryParse(endPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out end))
            return false;

        end = endPart.IsEmpty ? int.MaxValue : end;
        return true;
    }

    /// <summary>
    /// 解析标准过滤选择器并保留表达式正文供预编译器处理。
    /// </summary>
    /// <param name="inner">括号选择器正文。</param>
    /// <param name="expression">过滤表达式正文。</param>
    /// <returns>正文是否为过滤选择器。</returns>
    private static bool TryParseFilter(ReadOnlySpan<char> inner, out string? expression)
    {
        expression = null;
        if (inner.Length < 4 || !inner.StartsWith("?(") || inner[^1] != ')')
            return false;

        var body = inner[2..^1].Trim();
        if (body.IsEmpty)
            return false;

        expression = body.ToString();
        return true;
    }

    /// <summary>
    /// 查找与首个左括号配对的右括号，并忽略字符串中的括号字符。
    /// </summary>
    /// <param name="path">以左括号开始的路径。</param>
    /// <returns>配对右括号下标，未找到时返回负数。</returns>
    private static int FindMatchingCloseBracket(ReadOnlySpan<char> path)
    {
        var depth = 0;
        var quote = '\0';
        var escaped = false;
        for (var index = 0; index < path.Length; index++)
        {
            var character = path[index];
            if (quote != '\0')
            {
                if (escaped)
                    escaped = false;
                else if (character == '\\')
                    escaped = true;
                else if (character == quote)
                    quote = '\0';
                continue;
            }

            if (character is '\'' or '"')
                quote = character;
            else if (character == '[')
                depth++;
            else if (character == ']' && --depth == 0)
                return index;
        }

        return -1;
    }

    /// <summary>
    /// 解码属性名称中的 JSON 风格反斜杠转义。
    /// </summary>
    /// <param name="value">转义前文本。</param>
    /// <param name="result">解码后文本。</param>
    /// <returns>转义序列是否有效。</returns>
    private static bool TryUnescapeString(ReadOnlySpan<char> value, out string result)
    {
        var escapeIndex = value.IndexOf('\\');
        if (escapeIndex < 0)
        {
            result = value.ToString();
            return true;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        builder.Append(value[..escapeIndex]);
        for (var index = escapeIndex; index < value.Length; index++)
        {
            var character = value[index];
            if (character != '\\')
            {
                builder.Append(character);
                continue;
            }
            if (++index >= value.Length)
            {
                result = string.Empty;
                return false;
            }

            builder.Append(value[index] switch
            {
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => value[index]
            });
        }

        result = builder.ToString();
        return true;
    }

    /// <summary>
    /// 判断文本是否包含不位于字符串中的指定分隔符。
    /// </summary>
    /// <param name="value">待检查文本。</param>
    /// <param name="separator">分隔符。</param>
    /// <returns>是否存在顶层分隔符。</returns>
    private static bool ContainsUnquotedSeparator(ReadOnlySpan<char> value, char separator)
    {
        return CountUnquotedSeparators(value, separator) > 0;
    }

    /// <summary>
    /// 统计不位于字符串中的指定分隔符数量。
    /// </summary>
    /// <param name="value">待检查文本。</param>
    /// <param name="separator">分隔符。</param>
    /// <returns>顶层分隔符数量。</returns>
    private static int CountUnquotedSeparators(ReadOnlySpan<char> value, char separator)
    {
        var count = 0;
        var quote = '\0';
        var escaped = false;
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (quote != '\0')
            {
                if (escaped)
                    escaped = false;
                else if (character == '\\')
                    escaped = true;
                else if (character == quote)
                    quote = '\0';
                continue;
            }

            if (character is '\'' or '"')
                quote = character;
            else if (character == separator)
                count++;
        }

        return count;
    }

    /// <summary>
    /// 创建按顶层分隔符枚举且自动去除空白的跨度切分器。
    /// </summary>
    /// <param name="source">待切分文本。</param>
    /// <param name="separator">分隔符。</param>
    /// <returns>跨度切分器。</returns>
    private static ReadOnlySpanSplitter SplitAndTrim(ReadOnlySpan<char> source, char separator)
    {
        return new ReadOnlySpanSplitter(source, separator);
    }

    /// <summary>
    /// 在不创建中间字符串数组的情况下枚举顶层分隔片段。
    /// </summary>
    private ref struct ReadOnlySpanSplitter
    {
        /// <summary>
        /// 尚未读取的文本。
        /// </summary>
        private ReadOnlySpan<char> _remaining;

        /// <summary>
        /// 当前切分分隔符。
        /// </summary>
        private readonly char _separator;

        /// <summary>
        /// 创建跨度切分器。
        /// </summary>
        /// <param name="source">待切分文本。</param>
        /// <param name="separator">分隔符。</param>
        public ReadOnlySpanSplitter(ReadOnlySpan<char> source, char separator)
        {
            _remaining = source;
            _separator = separator;
            Current = default;
        }

        /// <summary>
        /// 获取当前已去除空白的片段。
        /// </summary>
        public ReadOnlySpan<char> Current { get; private set; }

        /// <summary>
        /// 返回当前切分器作为模式枚举器。
        /// </summary>
        /// <returns>当前切分器。</returns>
        public readonly ReadOnlySpanSplitter GetEnumerator()
        {
            return this;
        }

        /// <summary>
        /// 移动到下一个非空顶层片段。
        /// </summary>
        /// <returns>是否存在下一个片段。</returns>
        public bool MoveNext()
        {
            while (!_remaining.IsEmpty)
            {
                var separatorIndex = FindSeparator(_remaining, _separator);
                if (separatorIndex < 0)
                {
                    Current = _remaining.Trim();
                    _remaining = default;
                    return !Current.IsEmpty;
                }

                Current = _remaining[..separatorIndex].Trim();
                _remaining = _remaining[(separatorIndex + 1)..];
                if (!Current.IsEmpty)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 查找不位于字符串中的下一个分隔符。
        /// </summary>
        /// <param name="value">待检查文本。</param>
        /// <param name="separator">分隔符。</param>
        /// <returns>分隔符下标，未找到时返回负数。</returns>
        private static int FindSeparator(ReadOnlySpan<char> value, char separator)
        {
            var quote = '\0';
            var escaped = false;
            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                if (quote != '\0')
                {
                    if (escaped)
                        escaped = false;
                    else if (character == '\\')
                        escaped = true;
                    else if (character == quote)
                        quote = '\0';
                    continue;
                }

                if (character is '\'' or '"')
                    quote = character;
                else if (character == separator)
                    return index;
            }

            return -1;
        }
    }
}
