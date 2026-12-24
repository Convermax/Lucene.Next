using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Shared schema description used by {@link RandomIndexBuilder} (write side) and {@link
/// RandomLuceneQueryGenerator} (query side).
/// </summary>
internal record FieldSpec(string name, FieldSpec.FieldKind kind, IList<BytesRef> terms, long minValue, long maxValue)
{
    internal enum FieldKind
    {
        INDEXED_KEYWORD, DV_KEYWORD, DV_NUMERIC, POINT_LONG,
    }

    internal static FieldSpec Keyword(string name, FieldKind kind, IList<BytesRef> terms)
    {
        return new FieldSpec(name, kind, terms, 0, 0);
    }

    internal static FieldSpec Numeric(string name, FieldKind kind, long minValue, long maxValue)
    {
        return new FieldSpec(name, kind, Array.Empty<BytesRef>(), minValue, maxValue);
    }
}
