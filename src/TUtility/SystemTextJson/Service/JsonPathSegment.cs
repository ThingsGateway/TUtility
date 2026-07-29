namespace TUtility.Json.Extension;

/// <summary>
/// 保存 JsonPathPlus 解析器生成的单个路径分段。
/// </summary>
/// <param name="PropertyName">属性名称。</param>
/// <param name="ArrayIndex">数组下标或切片起始下标。</param>
/// <param name="ArrayRangeEnd">数组切片的排他结束下标。</param>
/// <param name="SegmentType">路径分段类型。</param>
/// <param name="ArrayUnionIndices">数组联合选择器下标。</param>
/// <param name="PropertyUnionNames">属性联合选择器名称。</param>
/// <param name="FilterExpression">过滤表达式正文。</param>
/// <param name="ComputedIndexExpression">计算下标表达式正文。</param>
/// <param name="ProjectionFields">投影或排除字段。</param>
/// <param name="NestedQueryBranches">嵌套查询分支。</param>
internal readonly record struct JsonPathSegment(
    string? PropertyName,
    int ArrayIndex,
    int ArrayRangeEnd,
    JsonPathSegmentType SegmentType,
    int[]? ArrayUnionIndices = null,
    string[]? PropertyUnionNames = null,
    string? FilterExpression = null,
    string? ComputedIndexExpression = null,
    string[]? ProjectionFields = null,
    NestedQueryBranch[]? NestedQueryBranches = null);

/// <summary>
/// 保存 JsonPathPlus 嵌套查询中的属性名称和子路径分段。
/// </summary>
/// <param name="PropertyName">属性名称。</param>
/// <param name="SubSegments">子路径分段。</param>
internal readonly record struct NestedQueryBranch(
    string PropertyName,
    List<JsonPathSegment> SubSegments);

/// <summary>
/// 定义 JsonPathPlus 原始路径分段类型。
/// </summary>
internal enum JsonPathSegmentType
{
    Property,
    ArrayIndex,
    ArrayRange,
    ArrayUnion,
    PropertyUnion,
    Filter,
    ComputedIndex,
    Wildcard,
    RecursiveDescent,
    FieldProjection,
    FieldExclusion,
    FieldExistence,
    FieldCount,
    NestedQuery,
    Schema
}
