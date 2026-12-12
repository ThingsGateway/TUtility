using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TUtility.Json.Extension;

/// <summary>
/// 控制 JSONPath 查询的属性匹配行为。
/// </summary>
[Flags]
public enum JsonPathQueryOptions
{
    /// <summary>
    /// 使用标准的区分大小写属性匹配。
    /// </summary>
    None = 0,

    /// <summary>
    /// 精确名称不存在时允许匹配唯一的忽略大小写属性。
    /// </summary>
    UniquePropertyNameCaseInsensitive = 1
}

/// <summary>
/// 表示可复用的预编译 JSONPath 查询，并以无结果集合分配的方式读取首个或唯一匹配节点。
/// </summary>
/// <remarks>
/// 路径分段与首匹配遍历方式移植自 MIT 许可的 DimQ1/JsonPathPlus；此适配层直接遍历
/// <see cref="JsonElement"/>，并在编译阶段解析过滤表达式，避免 MQTT 消息热路径重复物化节点或解析路径。
/// </remarks>
public sealed class JsonPathQuery
{
    /// <summary>
    /// 定义预编译选择器类型。
    /// </summary>
    private enum TokenKind
    {
        Property,
        Index,
        Range,
        ArrayUnion,
        PropertyUnion,
        Wildcard,
        Filter,
        RecursiveProperty,
        RecursiveWildcard,
        RecursiveIndex,
        RecursiveRange
    }

    /// <summary>
    /// 定义过滤表达式的逻辑运算符。
    /// </summary>
    private enum LogicalOperator
    {
        And,
        Or
    }

    /// <summary>
    /// 定义过滤表达式支持的比较运算符。
    /// </summary>
    private enum ComparisonOperator
    {
        Equal,
        NotEqual,
        LessThan,
        LessThanOrEqual,
        GreaterThan,
        GreaterThanOrEqual
    }

    /// <summary>
    /// 定义过滤操作数的来源和值类型。
    /// </summary>
    private enum OperandKind
    {
        Path,
        String,
        Number,
        Boolean,
        Null
    }

    /// <summary>
    /// 定义过滤器运行时标量类型。
    /// </summary>
    private enum FilterValueKind
    {
        Missing,
        Null,
        String,
        Number,
        Boolean
    }

    /// <summary>
    /// 保存属性原名及其预编码 UTF-8 字节，避免查询热路径重复转码。
    /// </summary>
    private sealed class PropertySelector
    {
        /// <summary>
        /// 在查询编译阶段生成属性名称的 UTF-8 表示。
        /// </summary>
        /// <param name="name">属性原名。</param>
        public PropertySelector(string name)
        {
            Name = name;
            Utf8Name = Encoding.UTF8.GetBytes(name);
        }

        /// <summary>
        /// 获取用于唯一忽略大小写回退的属性原名。
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// 获取用于精确属性查找的 UTF-8 名称。
        /// </summary>
        public byte[] Utf8Name { get; }
    }

    /// <summary>
    /// 保存字符串字面量及其预编码 UTF-8 字节，供 JSON 字符串直接比较。
    /// </summary>
    private sealed class StringLiteral
    {
        /// <summary>
        /// 在过滤器编译阶段生成字符串字面量的 UTF-8 表示。
        /// </summary>
        /// <param name="value">字符串字面量。</param>
        public StringLiteral(string value)
        {
            Value = value;
            Utf8Value = Encoding.UTF8.GetBytes(value);
        }

        /// <summary>
        /// 获取用于有序比较的字符串值。
        /// </summary>
        public string Value { get; }

        /// <summary>
        /// 获取用于等值比较的 UTF-8 字节。
        /// </summary>
        public byte[] Utf8Value { get; }
    }

    /// <summary>
    /// 保存单个预编译选择器。
    /// </summary>
    /// <param name="Kind">选择器类型。</param>
    /// <param name="Property">预编译属性选择器。</param>
    /// <param name="Index">数组下标。</param>
    /// <param name="RangeEnd">数组切片的排他结束下标。</param>
    /// <param name="Indices">数组联合选择器下标。</param>
    /// <param name="Properties">属性联合选择器。</param>
    /// <param name="Filter">预编译过滤表达式。</param>
    private readonly record struct PathToken(
        TokenKind Kind,
        PropertySelector? Property = null,
        int Index = 0,
        int RangeEnd = 0,
        int[]? Indices = null,
        PropertySelector[]? Properties = null,
        FilterExpression? Filter = null);

    /// <summary>
    /// 保存过滤器的路径或字面量操作数。
    /// </summary>
    /// <param name="Kind">操作数类型。</param>
    /// <param name="UsesRoot">路径是否从根节点开始。</param>
    /// <param name="Path">预编译路径。</param>
    /// <param name="StringLiteral">预编码字符串字面量。</param>
    /// <param name="NumberValue">数字字面量。</param>
    /// <param name="BooleanValue">布尔字面量。</param>
    private readonly record struct FilterOperand(
        OperandKind Kind,
        bool UsesRoot = false,
        PathToken[]? Path = null,
        StringLiteral? StringLiteral = null,
        double NumberValue = 0,
        bool BooleanValue = false);

    /// <summary>
    /// 保存过滤器求值后的标量，避免热路径创建装箱对象。
    /// </summary>
    /// <param name="Kind">标量类型。</param>
    /// <param name="Element">来自文档的 JSON 元素。</param>
    /// <param name="StringLiteral">预编码字符串字面量。</param>
    /// <param name="NumberValue">数字值。</param>
    /// <param name="BooleanValue">布尔值。</param>
    /// <param name="IsElement">值是否来自文档。</param>
    private readonly record struct FilterValue(
        FilterValueKind Kind,
        JsonElement Element = default,
        StringLiteral? StringLiteral = null,
        double NumberValue = 0,
        bool BooleanValue = false,
        bool IsElement = false);

    /// <summary>
    /// 表示可重复执行的预编译过滤表达式。
    /// </summary>
    private abstract class FilterExpression
    {
        /// <summary>
        /// 针对当前候选节点执行过滤判断。
        /// </summary>
        /// <param name="current">当前候选节点。</param>
        /// <param name="root">完整文档根节点。</param>
        /// <param name="options">查询选项。</param>
        /// <returns>候选节点是否满足条件。</returns>
        public abstract bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options);
    }

    /// <summary>
    /// 组合两个过滤表达式并保持逻辑短路语义。
    /// </summary>
    private sealed class LogicalExpression : FilterExpression
    {
        /// <summary>
        /// 左侧过滤表达式。
        /// </summary>
        private readonly FilterExpression _left;

        /// <summary>
        /// 逻辑运算符。
        /// </summary>
        private readonly LogicalOperator _operator;

        /// <summary>
        /// 右侧过滤表达式。
        /// </summary>
        private readonly FilterExpression _right;

        /// <summary>
        /// 创建逻辑表达式。
        /// </summary>
        /// <param name="left">左表达式。</param>
        /// <param name="operator">逻辑运算符。</param>
        /// <param name="right">右表达式。</param>
        public LogicalExpression(FilterExpression left, LogicalOperator @operator, FilterExpression right)
        {
            _left = left;
            _operator = @operator;
            _right = right;
        }

        /// <inheritdoc />
        public override bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options)
        {
            return _operator == LogicalOperator.And
                ? _left.Evaluate(current, root, options) && _right.Evaluate(current, root, options)
                : _left.Evaluate(current, root, options) || _right.Evaluate(current, root, options);
        }
    }

    /// <summary>
    /// 对过滤表达式执行逻辑取反。
    /// </summary>
    private sealed class NotExpression : FilterExpression
    {
        /// <summary>
        /// 待取反表达式。
        /// </summary>
        private readonly FilterExpression _expression;

        /// <summary>
        /// 创建逻辑取反表达式。
        /// </summary>
        /// <param name="expression">待取反表达式。</param>
        public NotExpression(FilterExpression expression)
        {
            _expression = expression;
        }

        /// <inheritdoc />
        public override bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options)
        {
            return !_expression.Evaluate(current, root, options);
        }
    }

    /// <summary>
    /// 判断路径是否至少匹配一个节点，显式 null 也视为存在。
    /// </summary>
    private sealed class ExistsExpression : FilterExpression
    {
        /// <summary>
        /// 待判断的路径操作数。
        /// </summary>
        private readonly FilterOperand _operand;

        /// <summary>
        /// 创建路径存在性表达式。
        /// </summary>
        /// <param name="operand">路径操作数。</param>
        public ExistsExpression(FilterOperand operand)
        {
            _operand = operand;
        }

        /// <inheritdoc />
        public override bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options)
        {
            return DoesOperandExist(_operand, current, root, options);
        }
    }

    /// <summary>
    /// 比较两个预编译过滤操作数。
    /// </summary>
    private sealed class CompareExpression : FilterExpression
    {
        /// <summary>
        /// 左侧操作数。
        /// </summary>
        private readonly FilterOperand _left;

        /// <summary>
        /// 比较运算符。
        /// </summary>
        private readonly ComparisonOperator _operator;

        /// <summary>
        /// 右侧操作数。
        /// </summary>
        private readonly FilterOperand _right;

        /// <summary>
        /// 创建比较表达式。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="operator">比较运算符。</param>
        /// <param name="right">右操作数。</param>
        public CompareExpression(FilterOperand left, ComparisonOperator @operator, FilterOperand right)
        {
            _left = left;
            _operator = @operator;
            _right = right;
        }

        /// <inheritdoc />
        public override bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options)
        {
            if (!TryResolveOperand(_left, current, root, options, out var left) ||
                !TryResolveOperand(_right, current, root, options, out var right))
                return false;

            return EvaluateComparison(left, _operator, right);
        }
    }

    /// <summary>
    /// 直接比较路径节点与预编码字符串字面量，避免常见过滤条件进入通用标量分派。
    /// </summary>
    private sealed class StringPathCompareExpression : FilterExpression
    {
        /// <summary>
        /// 字符串等值或不等值运算符。
        /// </summary>
        private readonly ComparisonOperator _operator;

        /// <summary>
        /// 待解析的路径操作数。
        /// </summary>
        private readonly FilterOperand _path;

        /// <summary>
        /// 缓存比较字面量的 UTF-8 字节，避免候选节点循环中重复读取对象字段。
        /// </summary>
        private readonly byte[] _utf8Value;

        /// <summary>
        /// 缓存单属性过滤器的选择器，避免每个候选节点重复经过通用路径分派。
        /// </summary>
        private readonly PropertySelector? _singleProperty;

        /// <summary>
        /// 创建字符串路径专用比较表达式。
        /// </summary>
        /// <param name="path">路径操作数。</param>
        /// <param name="operator">等值或不等值运算符。</param>
        /// <param name="stringLiteral">预编码字符串字面量。</param>
        public StringPathCompareExpression(
            FilterOperand path,
            ComparisonOperator @operator,
            StringLiteral stringLiteral)
        {
            _path = path;
            _operator = @operator;
            _utf8Value = stringLiteral.Utf8Value;
            _singleProperty = path.Path is [{ Kind: TokenKind.Property, Property: not null }]
                ? path.Path[0].Property
                : null;
        }

        /// <inheritdoc />
        public override bool Evaluate(JsonElement current, JsonElement root, JsonPathQueryOptions options)
        {
            var pathRoot = _path.UsesRoot ? root : current;
            if (_path.Path == null)
                return false;

            JsonElement element = default;
            var resolved = _singleProperty != null &&
                pathRoot.ValueKind == JsonValueKind.Object &&
                pathRoot.TryGetProperty(_singleProperty.Utf8Name, out element);
            var simplePath = _path.Path.Length == 1 &&
                _path.Path[0].Kind is TokenKind.Property or TokenKind.Index;
            if (!resolved)
            {
                if (simplePath)
                {
                    ref readonly var token = ref _path.Path[0];
                    resolved = TryResolveSinglePathToken(pathRoot, in token, options, out element);
                }
                else
                {
                    if (!TryResolvePath(pathRoot, root, _path.Path, 0, options, out element))
                        return false;
                    resolved = true;
                }
            }
            if (!resolved)
                return false;

            if (element.ValueKind is JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Undefined)
                return false;

            var equals = element.ValueKind == JsonValueKind.String &&
                element.ValueEquals(_utf8Value);
            return _operator == ComparisonOperator.Equal ? equals : !equals;
        }
    }

    /// <summary>
    /// 预编译路径令牌。
    /// </summary>
    private readonly PathToken[] _tokens;

    /// <summary>
    /// 创建不可变 JSONPath 查询。
    /// </summary>
    /// <param name="expression">原始查询文本。</param>
    /// <param name="options">查询选项。</param>
    /// <param name="tokens">预编译令牌。</param>
    private JsonPathQuery(string expression, JsonPathQueryOptions options, PathToken[] tokens)
    {
        Expression = expression;
        Options = options;
        _tokens = tokens;
    }

    /// <summary>
    /// 获取原始 JSONPath 查询文本。
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// 获取查询选项。
    /// </summary>
    public JsonPathQueryOptions Options { get; }

    /// <summary>
    /// 尝试将 JSONPath 文本预编译为不可变查询。
    /// </summary>
    /// <param name="expression">JSONPath 查询文本。</param>
    /// <param name="query">预编译查询。</param>
    /// <param name="error">语法错误信息。</param>
    /// <param name="options">查询选项。</param>
    /// <returns>查询语法是否有效。</returns>
    public static bool TryCompile(
        string expression,
        out JsonPathQuery? query,
        out string? error,
        JsonPathQueryOptions options = JsonPathQueryOptions.None)
    {
        if (!TryParsePath(expression, out var tokens, out error))
        {
            query = null;
            return false;
        }

        query = new JsonPathQuery(expression, options, tokens.ToArray());
        return true;
    }

    /// <summary>
    /// 从 JSON 根节点读取文档顺序中的第一个匹配节点。
    /// </summary>
    /// <param name="root">JSON 根节点。</param>
    /// <param name="value">第一个匹配节点。</param>
    /// <returns>是否至少匹配一个节点。</returns>
    public bool TrySelectFirst(JsonElement root, out JsonElement value)
    {
        return TryResolvePath(root, root, _tokens, 0, Options, out value);
    }

    /// <summary>
    /// 读取唯一匹配节点；没有匹配时返回假值，出现第二个匹配时立即拒绝歧义路径。
    /// </summary>
    /// <param name="root">JSON 根节点。</param>
    /// <param name="value">唯一匹配节点，显式空值也属于有效匹配。</param>
    /// <returns>是否恰好匹配一个节点。</returns>
    /// <exception cref="JsonException">路径匹配了多个节点。</exception>
    public bool TrySelectSingle(JsonElement root, out JsonElement value)
    {
        var selection = new SelectionState { Remaining = 2 };
        if (TryResolvePath(root, root, _tokens, 0, Options, ref selection))
            throw new JsonException("The JSONPath expression matched more than one JSON node.");
        value = selection.Value;
        return selection.Remaining == 1;
    }

    /// <summary>
    /// 在当前调用栈保存有界匹配状态，查询实例可并发复用且不分配结果集合。
    /// </summary>
    private struct SelectionState
    {
        /// <summary>距离停止遍历还需要的匹配数；首匹配为一，唯一匹配检查为二。</summary>
        internal int Remaining;

        /// <summary>最近匹配的节点，唯一匹配成功时即为调用者需要的节点。</summary>
        internal JsonElement Value;

        /// <summary>记录完整路径的匹配，达到调用者所需数量时终止所有上层遍历。</summary>
        internal bool Add(JsonElement value)
        {
            Value = value;
            return --Remaining == 0;
        }
    }

    /// <summary>
    /// 为过滤操作数及首匹配调用建立独立的栈上状态，不让嵌套过滤消耗外层匹配数。
    /// </summary>
    private static bool TryResolvePath(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int tokenIndex,
        JsonPathQueryOptions options,
        out JsonElement value)
    {
        var selection = new SelectionState { Remaining = 1 };
        var found = TryResolvePath(current, root, tokens, tokenIndex, options, ref selection);
        value = selection.Value;
        return found;
    }

    /// <summary>
    /// 从指定令牌位置继续解析路径，简单属性链保持循环执行，分支选择器才进入递归。
    /// </summary>
    private static bool TryResolvePath(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int tokenIndex,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        var value = current;
        if ((uint)tokenIndex < (uint)tokens.Length && tokenIndex == tokens.Length - 1)
        {
            ref readonly var lastToken = ref tokens[tokenIndex];
            if (lastToken.Kind is TokenKind.Property or TokenKind.Index)
                return TryResolveSinglePathToken(current, in lastToken, options, out value) && selection.Add(value);
        }

        while (tokenIndex < tokens.Length)
        {
            ref readonly var token = ref tokens[tokenIndex];
            switch (token.Kind)
            {
                case TokenKind.Property:
                    if (token.Property == null || !TryResolvePropertyOrIndex(value, token.Property, options, out value))
                        return false;
                    tokenIndex++;
                    break;
                case TokenKind.Index:
                    if (!TryResolveArrayIndex(value, token.Index, out value))
                        return false;
                    tokenIndex++;
                    break;
                case TokenKind.Range:
                    return TryResolveArrayRange(
                        value,
                        root,
                        tokens,
                        tokenIndex + 1,
                        token.Index,
                        token.RangeEnd,
                        options,
                        ref selection);
                case TokenKind.ArrayUnion:
                    return TryResolveArrayUnion(
                        value,
                        root,
                        tokens,
                        tokenIndex + 1,
                        token.Indices,
                        options,
                        ref selection);
                case TokenKind.PropertyUnion:
                    return TryResolvePropertyUnion(
                        value,
                        root,
                        tokens,
                        tokenIndex + 1,
                        token.Properties,
                        options,
                        ref selection);
                case TokenKind.Wildcard:
                    return TryResolveWildcard(value, root, tokens, tokenIndex + 1, options, ref selection);
                case TokenKind.Filter:
                    return token.Filter != null &&
                        TryResolveFilter(value, root, tokens, tokenIndex + 1, token.Filter, options, ref selection);
                case TokenKind.RecursiveProperty:
                case TokenKind.RecursiveWildcard:
                case TokenKind.RecursiveIndex:
                case TokenKind.RecursiveRange:
                    return TryResolveRecursive(value, root, tokens, tokenIndex, options, ref selection);
                default:
                    return false;
            }
        }

        return selection.Add(value);
    }

    /// <summary>
    /// 直接执行单个属性或数组下标令牌，避免尾路径再次进入通用状态机。
    /// </summary>
    /// <param name="current">当前 JSON 节点。</param>
    /// <param name="token">待执行的单个令牌。</param>
    /// <param name="options">查询属性匹配选项。</param>
    /// <param name="value">解析后的节点。</param>
    /// <returns>令牌是否匹配。</returns>
    private static bool TryResolveSinglePathToken(
        JsonElement current,
        in PathToken token,
        JsonPathQueryOptions options,
        out JsonElement value)
    {
        if (token.Kind == TokenKind.Property && token.Property != null)
            return TryResolvePropertyOrIndex(current, token.Property, options, out value);
        if (token.Kind == TokenKind.Index)
            return TryResolveArrayIndex(current, token.Index, out value);

        value = default;
        return false;
    }

    /// <summary>
    /// 按属性名称读取对象字段，数组节点同时支持点号数字下标。
    /// </summary>
    private static bool TryResolvePropertyOrIndex(
        JsonElement current,
        PropertySelector property,
        JsonPathQueryOptions options,
        out JsonElement value)
    {
        if (current.ValueKind == JsonValueKind.Object)
        {
            if (current.TryGetProperty(property.Utf8Name, out value))
                return true;
            if ((options & JsonPathQueryOptions.UniquePropertyNameCaseInsensitive) != 0)
                return TryGetUniquePropertyIgnoreCase(current, property.Name, out value);
        }
        else if (current.ValueKind == JsonValueKind.Array &&
                 int.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            return TryResolveArrayIndex(current, index, out value);
        }

        value = default;
        return false;
    }

    /// <summary>
    /// 读取数组下标，并支持负数倒序下标。
    /// </summary>
    private static bool TryResolveArrayIndex(JsonElement current, int index, out JsonElement value)
    {
        if (current.ValueKind != JsonValueKind.Array)
        {
            value = default;
            return false;
        }

        var length = current.GetArrayLength();
        var resolvedIndex = index < 0 ? length + index : index;
        if ((uint)resolvedIndex >= (uint)length)
        {
            value = default;
            return false;
        }

        value = current[resolvedIndex];
        return true;
    }

    /// <summary>
    /// 按排他结束下标遍历数组切片，在所需匹配数满足时终止。
    /// </summary>
    private static bool TryResolveArrayRange(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int nextTokenIndex,
        int start,
        int end,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        if (current.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var length = current.GetArrayLength();
        var resolvedStart = start < 0 ? length + start : start;
        var resolvedEnd = end == int.MaxValue ? length : end < 0 ? length + end : end;
        resolvedStart = Math.Clamp(resolvedStart, 0, length);
        resolvedEnd = Math.Clamp(resolvedEnd, 0, length);
        for (var index = resolvedStart; index < resolvedEnd; index++)
        {
            if (TryResolvePath(current[index], root, tokens, nextTokenIndex, options, ref selection))
                return true;
        }

        return false;
    }

    /// <summary>
    /// 按联合选择器声明顺序遍历数组下标，在所需匹配数满足时终止。
    /// </summary>
    private static bool TryResolveArrayUnion(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int nextTokenIndex,
        int[]? indices,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        if (indices != null)
        {
            for (var index = 0; index < indices.Length; index++)
            {
                if (TryResolveArrayIndex(current, indices[index], out var child) &&
                    TryResolvePath(child, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 按联合选择器声明顺序遍历对象属性，在所需匹配数满足时终止。
    /// </summary>
    private static bool TryResolvePropertyUnion(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int nextTokenIndex,
        PropertySelector[]? properties,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        if (properties != null)
        {
            for (var index = 0; index < properties.Length; index++)
            {
                if (TryResolvePropertyOrIndex(current, properties[index], options, out var child) &&
                    TryResolvePath(child, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 按文档顺序遍历直接子节点并继续解析后续路径。
    /// </summary>
    private static bool TryResolveWildcard(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int nextTokenIndex,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        if (current.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in current.EnumerateArray())
            {
                if (TryResolvePath(child, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }
        else if (current.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in current.EnumerateObject())
            {
                if (TryResolvePath(property.Value, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 对直接子节点执行预编译过滤器，在所需匹配数满足时终止。
    /// </summary>
    private static bool TryResolveFilter(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int nextTokenIndex,
        FilterExpression filter,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        if (current.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in current.EnumerateArray())
            {
                if (filter.Evaluate(child, root, options) &&
                    TryResolvePath(child, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }
        else if (current.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in current.EnumerateObject())
            {
                if (filter.Evaluate(property.Value, root, options) &&
                    TryResolvePath(property.Value, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 按文档顺序执行递归下降选择器，在所需匹配数满足时终止。
    /// </summary>
    private static bool TryResolveRecursive(
        JsonElement current,
        JsonElement root,
        PathToken[] tokens,
        int tokenIndex,
        JsonPathQueryOptions options,
        ref SelectionState selection)
    {
        ref readonly var token = ref tokens[tokenIndex];
        var nextTokenIndex = tokenIndex + 1;
        if (token.Kind == TokenKind.RecursiveProperty && token.Property != null)
        {
            if (current.ValueKind == JsonValueKind.Object &&
                TryResolvePropertyOrIndex(current, token.Property, options, out var propertyValue) &&
                TryResolvePath(propertyValue, root, tokens, nextTokenIndex, options, ref selection))
                return true;
        }
        else if (token.Kind == TokenKind.RecursiveIndex &&
                 TryResolveArrayIndex(current, token.Index, out var indexedValue) &&
                 TryResolvePath(indexedValue, root, tokens, nextTokenIndex, options, ref selection))
        {
            return true;
        }
        else if (token.Kind == TokenKind.RecursiveRange &&
                 TryResolveArrayRange(
                     current,
                     root,
                     tokens,
                     nextTokenIndex,
                     token.Index,
                     token.RangeEnd,
                     options,
                     ref selection))
        {
            return true;
        }

        if (current.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in current.EnumerateArray())
            {
                if (token.Kind == TokenKind.RecursiveWildcard &&
                    TryResolvePath(child, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
                if (TryResolveRecursive(child, root, tokens, tokenIndex, options, ref selection))
                    return true;
            }
        }
        else if (current.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in current.EnumerateObject())
            {
                if (token.Kind == TokenKind.RecursiveWildcard &&
                    TryResolvePath(property.Value, root, tokens, nextTokenIndex, options, ref selection))
                    return true;
                if (TryResolveRecursive(property.Value, root, tokens, tokenIndex, options, ref selection))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 将过滤操作数解析为不装箱的标量值。
    /// </summary>
    private static bool TryResolveOperand(
        FilterOperand operand,
        JsonElement current,
        JsonElement root,
        JsonPathQueryOptions options,
        out FilterValue value)
    {
        switch (operand.Kind)
        {
            case OperandKind.Path:
                var pathRoot = operand.UsesRoot ? root : current;
                if (operand.Path == null || !TryResolvePath(pathRoot, root, operand.Path, 0, options, out var element))
                {
                    value = new FilterValue(FilterValueKind.Missing);
                    return false;
                }
                return TryCreateFilterValue(element, out value);
            case OperandKind.String:
                value = new FilterValue(FilterValueKind.String, StringLiteral: operand.StringLiteral);
                return true;
            case OperandKind.Number:
                value = new FilterValue(FilterValueKind.Number, NumberValue: operand.NumberValue);
                return true;
            case OperandKind.Boolean:
                value = new FilterValue(FilterValueKind.Boolean, BooleanValue: operand.BooleanValue);
                return true;
            case OperandKind.Null:
                value = new FilterValue(FilterValueKind.Null);
                return true;
            default:
                value = new FilterValue(FilterValueKind.Missing);
                return false;
        }
    }

    /// <summary>
    /// 判断路径操作数是否至少匹配一个节点。
    /// </summary>
    private static bool DoesOperandExist(
        FilterOperand operand,
        JsonElement current,
        JsonElement root,
        JsonPathQueryOptions options)
    {
        if (operand.Kind != OperandKind.Path || operand.Path == null)
            return false;
        var pathRoot = operand.UsesRoot ? root : current;
        return TryResolvePath(pathRoot, root, operand.Path, 0, options, out _);
    }

    /// <summary>
    /// 将 JSON 标量转换为过滤器内部值。
    /// </summary>
    private static bool TryCreateFilterValue(JsonElement element, out FilterValue value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                value = new FilterValue(FilterValueKind.String, element, IsElement: true);
                return true;
            case JsonValueKind.Number:
                value = new FilterValue(FilterValueKind.Number, element, NumberValue: element.GetDouble(), IsElement: true);
                return true;
            case JsonValueKind.True:
                value = new FilterValue(FilterValueKind.Boolean, element, BooleanValue: true, IsElement: true);
                return true;
            case JsonValueKind.False:
                value = new FilterValue(FilterValueKind.Boolean, element, BooleanValue: false, IsElement: true);
                return true;
            case JsonValueKind.Null:
                value = new FilterValue(FilterValueKind.Null, element, IsElement: true);
                return true;
            default:
                value = new FilterValue(FilterValueKind.Missing);
                return false;
        }
    }

    /// <summary>
    /// 执行过滤标量比较。
    /// </summary>
    private static bool EvaluateComparison(FilterValue left, ComparisonOperator @operator, FilterValue right)
    {
        if (@operator is ComparisonOperator.Equal or ComparisonOperator.NotEqual)
        {
            var equals = AreValuesEqual(left, right);
            return @operator == ComparisonOperator.Equal ? equals : !equals;
        }

        if (!TryCompareValues(left, right, out var comparison))
            return false;
        return @operator switch
        {
            ComparisonOperator.LessThan => comparison < 0,
            ComparisonOperator.LessThanOrEqual => comparison <= 0,
            ComparisonOperator.GreaterThan => comparison > 0,
            ComparisonOperator.GreaterThanOrEqual => comparison >= 0,
            _ => false
        };
    }

    /// <summary>
    /// 判断两个同类型过滤标量是否相等。
    /// </summary>
    private static bool AreValuesEqual(FilterValue left, FilterValue right)
    {
        if (left.Kind != right.Kind)
            return false;
        return left.Kind switch
        {
            FilterValueKind.Null => true,
            FilterValueKind.Number => left.NumberValue.Equals(right.NumberValue),
            FilterValueKind.Boolean => left.BooleanValue == right.BooleanValue,
            FilterValueKind.String => AreStringsEqual(left, right),
            _ => false
        };
    }

    /// <summary>
    /// 比较字符串标量，并优化报文字段与字面量之间的无分配等值比较。
    /// </summary>
    private static bool AreStringsEqual(FilterValue left, FilterValue right)
    {
        if (left.IsElement && !right.IsElement)
            return right.StringLiteral != null && left.Element.ValueEquals(right.StringLiteral.Utf8Value);
        if (!left.IsElement && right.IsElement)
            return left.StringLiteral != null && right.Element.ValueEquals(left.StringLiteral.Utf8Value);
        var leftValue = left.IsElement ? left.Element.GetString() : left.StringLiteral?.Value;
        var rightValue = right.IsElement ? right.Element.GetString() : right.StringLiteral?.Value;
        return string.Equals(leftValue, rightValue, StringComparison.Ordinal);
    }

    /// <summary>
    /// 对数字或字符串执行有序比较。
    /// </summary>
    private static bool TryCompareValues(FilterValue left, FilterValue right, out int comparison)
    {
        if (left.Kind != right.Kind)
        {
            comparison = 0;
            return false;
        }
        if (left.Kind == FilterValueKind.Number)
        {
            comparison = left.NumberValue.CompareTo(right.NumberValue);
            return true;
        }
        if (left.Kind == FilterValueKind.String)
        {
            var leftValue = left.IsElement ? left.Element.GetString() : left.StringLiteral?.Value;
            var rightValue = right.IsElement ? right.Element.GetString() : right.StringLiteral?.Value;
            comparison = string.CompareOrdinal(leftValue, rightValue);
            return true;
        }
        comparison = 0;
        return false;
    }

    /// <summary>
    /// 在精确名称不存在时读取唯一的忽略大小写属性。
    /// </summary>
    /// <remarks>未转义的 ASCII 名称直接比较 UTF-8；短 Unicode 名称在栈上解码，其他名称保留 JSON 解码规则。</remarks>
    private static bool TryGetUniquePropertyIgnoreCase(JsonElement json, string propertyName, out JsonElement property)
    {
        var found = false;
        property = default;
#if NET10_0_OR_GREATER
        Span<char> nameBuffer = stackalloc char[256];
        var asciiQuery = Ascii.IsValid(propertyName);
#endif
        foreach (var item in json.EnumerateObject())
        {
            bool matches;
#if NET10_0_OR_GREATER
            var rawName = System.Runtime.InteropServices.JsonMarshal.GetRawUtf8PropertyName(item);
            if (asciiQuery && rawName.IndexOf((byte)'\\') < 0 && Ascii.IsValid(rawName))
                matches = Ascii.EqualsIgnoreCase(rawName, propertyName);
            else if (rawName.Length <= nameBuffer.Length && rawName.IndexOf((byte)'\\') < 0
                && System.Text.Unicode.Utf8.ToUtf16(rawName, nameBuffer, out _, out var charsWritten,
                    replaceInvalidSequences: false) == System.Buffers.OperationStatus.Done)
                matches = nameBuffer[..charsWritten].Equals(propertyName.AsSpan(), StringComparison.OrdinalIgnoreCase);
            else
#endif
                matches = item.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase);
            if (!matches)
                continue;
            if (found)
            {
                property = default;
                return false;
            }
            found = true;
            property = item.Value;
        }
        return found;
    }

    /// <summary>
    /// 将 JSONPath 文本解析为属性、数组、通配符、过滤器和递归下降令牌。
    /// </summary>
    private static bool TryParsePath(string expression, out List<PathToken> tokens, out string? error)
    {
        tokens = new List<PathToken>();
        if (!JsonPathParser.TryParse(expression, out var segments, out error))
            return false;

        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            switch (segment.SegmentType)
            {
                case JsonPathSegmentType.Property:
                    tokens.Add(new PathToken(
                        TokenKind.Property,
                        Property: new PropertySelector(segment.PropertyName!)));
                    break;
                case JsonPathSegmentType.ArrayIndex:
                    tokens.Add(new PathToken(TokenKind.Index, Index: segment.ArrayIndex));
                    break;
                case JsonPathSegmentType.ArrayRange:
                    tokens.Add(new PathToken(
                        TokenKind.Range,
                        Index: segment.ArrayIndex,
                        RangeEnd: segment.ArrayRangeEnd));
                    break;
                case JsonPathSegmentType.ArrayUnion:
                    tokens.Add(new PathToken(TokenKind.ArrayUnion, Indices: segment.ArrayUnionIndices));
                    break;
                case JsonPathSegmentType.PropertyUnion:
                    tokens.Add(new PathToken(
                        TokenKind.PropertyUnion,
                        Properties: CreatePropertySelectors(segment.PropertyUnionNames)));
                    break;
                case JsonPathSegmentType.Filter:
                    if (segment.FilterExpression == null ||
                        !TryParseFilter(segment.FilterExpression, out var filter, out error))
                        return false;
                    tokens.Add(new PathToken(TokenKind.Filter, Filter: filter));
                    break;
                case JsonPathSegmentType.Wildcard:
                    tokens.Add(new PathToken(TokenKind.Wildcard));
                    break;
                case JsonPathSegmentType.RecursiveDescent:
                    if (segment.PropertyName == "*")
                    {
                        tokens.Add(new PathToken(TokenKind.RecursiveWildcard));
                    }
                    else if (segment.PropertyName != null)
                    {
                        tokens.Add(new PathToken(
                            TokenKind.RecursiveProperty,
                            Property: new PropertySelector(segment.PropertyName)));
                    }
                    else if (segment.ArrayRangeEnd == int.MinValue)
                    {
                        tokens.Add(new PathToken(TokenKind.RecursiveIndex, Index: segment.ArrayIndex));
                    }
                    else
                    {
                        tokens.Add(new PathToken(
                            TokenKind.RecursiveRange,
                            Index: segment.ArrayIndex,
                            RangeEnd: segment.ArrayRangeEnd));
                    }
                    break;
                default:
                    error = "JSONPath contains an unsupported selector.";
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 在查询编译阶段创建属性联合选择器，执行阶段只读取预编码结果。
    /// </summary>
    /// <param name="propertyNames">属性联合中的原始名称。</param>
    /// <returns>预编码属性选择器；输入为空时返回空值。</returns>
    private static PropertySelector[]? CreatePropertySelectors(string[]? propertyNames)
    {
        if (propertyNames == null)
            return null;

        var selectors = new PropertySelector[propertyNames.Length];
        for (var index = 0; index < propertyNames.Length; index++)
            selectors[index] = new PropertySelector(propertyNames[index]);
        return selectors;
    }

    /// <summary>
    /// 将过滤器文本预编译为表达式树。
    /// </summary>
    private static bool TryParseFilter(string filterText, out FilterExpression filter, out string? error)
    {
        try
        {
            var parser = new FilterParser(filterText);
            filter = parser.Parse();
            error = null;
            return true;
        }
        catch (FormatException exception)
        {
            filter = null!;
            error = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// 为常见的路径与字符串等值条件选择专用执行节点，其余比较保留通用语义。
    /// </summary>
    /// <param name="left">左侧操作数。</param>
    /// <param name="operator">比较运算符。</param>
    /// <param name="right">右侧操作数。</param>
    /// <returns>预编译比较表达式。</returns>
    private static FilterExpression CreateComparisonExpression(
        FilterOperand left,
        ComparisonOperator @operator,
        FilterOperand right)
    {
        if (@operator is ComparisonOperator.Equal or ComparisonOperator.NotEqual)
        {
            if (left.Kind == OperandKind.Path &&
                right.Kind == OperandKind.String &&
                right.StringLiteral != null)
                return new StringPathCompareExpression(left, @operator, right.StringLiteral);
            if (right.Kind == OperandKind.Path &&
                left.Kind == OperandKind.String &&
                left.StringLiteral != null)
                return new StringPathCompareExpression(right, @operator, left.StringLiteral);
        }

        return new CompareExpression(left, @operator, right);
    }

    /// <summary>
    /// 解码 JSONPath 引号文本中的常用反斜杠转义。
    /// </summary>
    private static bool TryUnescapeString(ReadOnlySpan<char> value, out string result)
    {
        var escapeIndex = value.IndexOf('\\');
        if (escapeIndex < 0)
        {
            result = value.ToString();
            return true;
        }

        var builder = new StringBuilder(value.Length);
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
            var escaped = value[index];
            if (escaped == 'u')
            {
                if (index + 4 >= value.Length ||
                    !ushort.TryParse(
                        value.Slice(index + 1, 4),
                        NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture,
                        out var codePoint))
                {
                    result = string.Empty;
                    return false;
                }
                builder.Append((char)codePoint);
                index += 4;
                continue;
            }
            builder.Append(escaped switch
            {
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => escaped
            });
        }
        result = builder.ToString();
        return true;
    }

    /// <summary>
    /// 按逻辑优先级解析过滤表达式，解析过程仅发生在查询编译阶段。
    /// </summary>
    private ref struct FilterParser
    {
        /// <summary>
        /// 过滤器原始文本。
        /// </summary>
        private readonly string _text;

        /// <summary>
        /// 当前解析位置。
        /// </summary>
        private int _position;

        /// <summary>
        /// 创建过滤表达式解析器。
        /// </summary>
        public FilterParser(string text)
        {
            _text = text;
            _position = 0;
        }

        /// <summary>
        /// 解析完整过滤表达式并拒绝尾随字符。
        /// </summary>
        public FilterExpression Parse()
        {
            if (string.IsNullOrWhiteSpace(_text))
                throw CreateFormatException();
            var expression = ParseOr();
            SkipWhitespace();
            if (!IsEnd)
                throw CreateFormatException();
            return expression;
        }

        /// <summary>
        /// 解析逻辑或表达式。
        /// </summary>
        private FilterExpression ParseOr()
        {
            var expression = ParseAnd();
            while (true)
            {
                SkipWhitespace();
                if (!Match("||"))
                    return expression;
                expression = new LogicalExpression(expression, LogicalOperator.Or, ParseAnd());
            }
        }

        /// <summary>
        /// 解析逻辑与表达式。
        /// </summary>
        private FilterExpression ParseAnd()
        {
            var expression = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (!Match("&&"))
                    return expression;
                expression = new LogicalExpression(expression, LogicalOperator.And, ParseUnary());
            }
        }

        /// <summary>
        /// 解析逻辑取反表达式。
        /// </summary>
        private FilterExpression ParseUnary()
        {
            SkipWhitespace();
            if (!IsEnd && Current == '!' && Peek(1) != '=')
            {
                _position++;
                return new NotExpression(ParseUnary());
            }
            return ParsePrimary();
        }

        /// <summary>
        /// 解析括号、存在性或比较表达式。
        /// </summary>
        private FilterExpression ParsePrimary()
        {
            SkipWhitespace();
            if (!IsEnd && Current == '(')
            {
                _position++;
                var expression = ParseOr();
                SkipWhitespace();
                if (IsEnd || Current != ')')
                    throw CreateFormatException();
                _position++;
                return expression;
            }

            var left = ParseOperand();
            SkipWhitespace();
            if (TryParseComparisonOperator(out var comparisonOperator))
                return CreateComparisonExpression(left, comparisonOperator, ParseOperand());
            if (left.Kind == OperandKind.Path)
                return new ExistsExpression(left);
            throw CreateFormatException();
        }

        /// <summary>
        /// 解析路径、字符串、数字、布尔或 null 操作数。
        /// </summary>
        private FilterOperand ParseOperand()
        {
            SkipWhitespace();
            if (IsEnd)
                throw CreateFormatException();
            if (Current is '@' or '$')
                return ParsePathOperand();
            if (Current is '\'' or '"')
                return new FilterOperand(
                    OperandKind.String,
                    StringLiteral: new StringLiteral(ParseStringLiteral()));
            if (MatchKeyword("true"))
                return new FilterOperand(OperandKind.Boolean, BooleanValue: true);
            if (MatchKeyword("false"))
                return new FilterOperand(OperandKind.Boolean, BooleanValue: false);
            if (MatchKeyword("null"))
                return new FilterOperand(OperandKind.Null);
            return new FilterOperand(OperandKind.Number, NumberValue: ParseNumberLiteral());
        }

        /// <summary>
        /// 读取以当前节点或根节点开始的过滤器路径。
        /// </summary>
        private FilterOperand ParsePathOperand()
        {
            var start = _position;
            var bracketDepth = 0;
            var quote = '\0';
            var escaped = false;
            while (!IsEnd)
            {
                var character = Current;
                if (quote != '\0')
                {
                    _position++;
                    if (escaped)
                        escaped = false;
                    else if (character == '\\')
                        escaped = true;
                    else if (character == quote)
                        quote = '\0';
                    continue;
                }
                if (character is '\'' or '"')
                {
                    quote = character;
                    _position++;
                    continue;
                }
                if (character == '[')
                {
                    bracketDepth++;
                    _position++;
                    continue;
                }
                if (character == ']')
                {
                    bracketDepth--;
                    _position++;
                    continue;
                }
                if (bracketDepth == 0 &&
                    (char.IsWhiteSpace(character) || character is '=' or '!' or '<' or '>' or '&' or '|' or '(' or ')'))
                    break;
                _position++;
            }

            if (quote != '\0' || bracketDepth != 0)
                throw CreateFormatException();
            var rawPath = _text[start.._position];
            var usesRoot = rawPath[0] == '$';
            var normalizedPath = usesRoot ? rawPath : "$" + rawPath[1..];
            if (!TryParsePath(normalizedPath, out var pathTokens, out _))
                throw CreateFormatException();
            return new FilterOperand(OperandKind.Path, UsesRoot: usesRoot, Path: pathTokens.ToArray());
        }

        /// <summary>
        /// 解析带转义的单引号或双引号字符串。
        /// </summary>
        private string ParseStringLiteral()
        {
            var quote = Current;
            _position++;
            var start = _position;
            var escaped = false;
            while (!IsEnd)
            {
                var character = Current;
                if (!escaped && character == quote)
                {
                    var value = _text.AsSpan(start, _position - start);
                    _position++;
                    if (!TryUnescapeString(value, out var result))
                        throw CreateFormatException();
                    return result;
                }
                _position++;
                if (escaped)
                    escaped = false;
                else if (character == '\\')
                    escaped = true;
            }
            throw CreateFormatException();
        }

        /// <summary>
        /// 解析 JSON 数字字面量。
        /// </summary>
        private double ParseNumberLiteral()
        {
            var start = _position;
            while (!IsEnd && (char.IsDigit(Current) || Current is '+' or '-' or '.' or 'e' or 'E'))
                _position++;
            if (start == _position ||
                !double.TryParse(
                    _text.AsSpan(start, _position - start),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value))
                throw CreateFormatException();
            return value;
        }

        /// <summary>
        /// 解析比较运算符并保持最长符号优先。
        /// </summary>
        private bool TryParseComparisonOperator(out ComparisonOperator comparisonOperator)
        {
            SkipWhitespace();
            if (Match("=="))
                comparisonOperator = ComparisonOperator.Equal;
            else if (Match("!="))
                comparisonOperator = ComparisonOperator.NotEqual;
            else if (Match("<="))
                comparisonOperator = ComparisonOperator.LessThanOrEqual;
            else if (Match(">="))
                comparisonOperator = ComparisonOperator.GreaterThanOrEqual;
            else if (Match("<"))
                comparisonOperator = ComparisonOperator.LessThan;
            else if (Match(">"))
                comparisonOperator = ComparisonOperator.GreaterThan;
            else
            {
                comparisonOperator = default;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 匹配固定符号并推进读取位置。
        /// </summary>
        private bool Match(string value)
        {
            if (!_text.AsSpan(_position).StartsWith(value, StringComparison.Ordinal))
                return false;
            _position += value.Length;
            return true;
        }

        /// <summary>
        /// 匹配具有标识符边界的固定关键字。
        /// </summary>
        private bool MatchKeyword(string value)
        {
            if (!_text.AsSpan(_position).StartsWith(value, StringComparison.Ordinal) ||
                _position + value.Length < _text.Length &&
                (char.IsLetterOrDigit(_text[_position + value.Length]) || _text[_position + value.Length] == '_'))
                return false;
            _position += value.Length;
            return true;
        }

        /// <summary>
        /// 跳过表达式中的空白字符。
        /// </summary>
        private void SkipWhitespace()
        {
            while (!IsEnd && char.IsWhiteSpace(Current))
                _position++;
        }

        /// <summary>
        /// 获取相对当前位置的字符，越界时返回空字符。
        /// </summary>
        private readonly char Peek(int offset)
        {
            var index = _position + offset;
            return (uint)index < (uint)_text.Length ? _text[index] : '\0';
        }

        /// <summary>
        /// 创建带当前位置的过滤语法异常。
        /// </summary>
        private readonly FormatException CreateFormatException()
        {
            return new FormatException($"Invalid JSONPath filter expression at position {_position}.");
        }

        /// <summary>
        /// 获取当前字符。
        /// </summary>
        private readonly char Current => _text[_position];

        /// <summary>
        /// 获取是否已读取到表达式末尾。
        /// </summary>
        private readonly bool IsEnd => _position >= _text.Length;
    }
}
