using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

public abstract class VectorFieldFunction : FunctionValues
{
    protected readonly ValueSource valueSource;
    internal int lastDocID;
    protected VectorFieldFunction(ValueSource valueSource)
    {
        this.valueSource = valueSource;
    }

    protected abstract DocIdSetIterator GetVectorIterator();
    public override string ToString(int doc)
    {
        return valueSource.Description() + StrVal(doc);
    }

    public override bool Exists(int doc)
    {
        if (doc < lastDocID)
        {
            throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
        }

        lastDocID = doc;
        int curDocID = GetVectorIterator().DocID();
        if (doc > curDocID)
        {
            curDocID = GetVectorIterator().Advance(doc);
        }

        return doc == curDocID;
    }

    /// <summary>
    /// Checks the Vector Encoding of a field
    /// </summary>
    /// <exception cref = "IllegalStateException">if {@code field} exists, but was not indexed with vectors.</exception>
    /// <exception cref = "IllegalStateException">if {@code field} has vectors, but using a different encoding</exception>
    /// <remarks>
    /// @lucene.internal
    /// @lucene.experimental
    /// </remarks>
    internal static void CheckField(LeafReader @in, string field, VectorEncoding expectedEncoding)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null)
        {
            VectorEncoding? actual = fi.HasVectorValues() ? fi.GetVectorEncoding() : null;
            if (expectedEncoding != actual)
            {
                throw new InvalidOperationException("Unexpected vector encoding (" + actual + ") for field " + field + "(expected=" + expectedEncoding + ")");
            }
        }
    }
}
