using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// A <see cref="Column"/> that provides caller-supplied <see cref="TokenStream"/>s for term inversion. This is
/// the columnar analogue of setting a custom <see cref="TokenStream"/> on a <c>Lucene.Documents.Field</c>: the per-doc tokens are fed straight to the inverter without
/// going through an <c>Lucene.Analysis.Analyzer</c>.
/// </para>
/// <para>
/// Token-stream columns are inverted-index-only: the field type must declare <c>indexOptions() != NONE</c> and <c>tokenized() == true</c>, and must not also set doc values,
/// points, be stored, or declare vectors. To both store a value and invert a custom token stream
/// under one field name, add a separate stored <see cref="BinaryColumn"/> (or <see cref="LongColumn"/>) with the
/// same name in the same batch — each column carries a distinct indexing aspect.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TokenStreamColumn : Column
{
    /// <summary>
    /// Creates a TokenStreamColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref="ArgumentException">if <c>fieldType</c> is not indexed or not tokenized</exception>
    protected TokenStreamColumn(string name, IIndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
        if (fieldType.IndexOptions == IndexOptions.None || fieldType.IsTokenized == false)
        {
            throw new ArgumentException("TokenStreamColumn \"" + name + "\" requires fieldType.indexOptions() != NONE and fieldType.tokenized() == true; got" + " indexOptions=" + fieldType.IndexOptions.Name() + ", tokenized=" + fieldType.IsTokenized);
        }
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<TokenStream> Tuples();
}
