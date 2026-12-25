using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// An implementation for retrieving <see cref="Lucene.Queries.Function.FunctionValues"/> instances for knn vectors fields.
/// </summary>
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
    /// <exception cref="InvalidOperationException">if <c>field</c> exists, but was not indexed with vectors.</exception>
    /// <exception cref="InvalidOperationException">if <c>field</c> has vectors, but using a different encoding</exception>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.
    /// This API is experimental and might change in incompatible ways in the next release.</remarks>
    internal static void CheckField(LeafReader @in, string field, VectorEncoding expectedEncoding)
    {
        FieldInfo fi = @in.GetFieldInfos().FieldInfo(field);
        if (fi != null)
        {
            VectorEncoding? actual = fi.HasVectorValues() ? fi.GetVectorEncoding() : null;
            if (expectedEncoding != actual)
            {
                throw new InvalidOperationException("Unexpected vector encoding (" + actual?.Name() + ") for field " + field + "(expected=" + expectedEncoding.Name() + ")");
            }
        }
    }
}
