using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Documents.Columns;

public abstract class TokenStreamColumn : Column
{
    /// <summary>
    /// Creates a TokenStreamColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if {@code fieldType} is not indexed or not tokenized</exception>
    protected TokenStreamColumn(string name, IndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
        if (fieldType.IndexOptions == IndexOptions.NONE || fieldType.IsTokenized == false)
        {
            throw new ArgumentException("TokenStreamColumn \"" + name + "\" requires fieldType.indexOptions() != NONE and fieldType.tokenized() == true; got" + " indexOptions=" + fieldType.IndexOptions + ", tokenized=" + fieldType.IsTokenized);
        }
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<TokenStream> Tuples();
}
