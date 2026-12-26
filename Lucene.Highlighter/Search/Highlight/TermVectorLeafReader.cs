using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Highlight;

/// <summary>
/// Wraps a Terms with a <see cref="Lucene.Index.LeafReader"/>, typically from term vectors.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TermVectorLeafReader : LeafReader
{
    private readonly Fields fields;
    private readonly FieldInfos fieldInfos;

    public TermVectorLeafReader(string field, Terms terms)
    {
        fields = new AnonymousFields(field, terms);

        IndexOptions indexOptions;
        if (!terms.HasFreqs)
        {
            indexOptions = IndexOptions.Docs;
        }
        else if (!terms.HasPositions)
        {
            indexOptions = IndexOptions.DocsAndFreqs;
        }
        else if (!terms.HasOffsets)
        {
            indexOptions = IndexOptions.DocsAndFreqsAndPositions;
        }
        else
        {
            indexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        }

        FieldInfo fieldInfo = new FieldInfo(field, 0, true, true, terms.HasPayloads, indexOptions, DocValuesType.None, DocValuesSkipIndexType.None, -1, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, false, false);
        fieldInfos = new FieldInfos(new FieldInfo[] { fieldInfo });
    }

    private sealed class AnonymousFields(string field, Terms terms) : Fields
    {
        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.SingletonList(field).GetEnumerator();
        }

        public override Terms GetTerms(string fld)
        {
            if (!field.Equals(fld))
            {
                return null;
            }

            return terms;
        }

        public override int Count => 1;
    }

    protected override void DoClose()
    {
    }

    public override Terms GetTerms(string field)
    {
        return fields.GetTerms(field);
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        return null;
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        return null;
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        return null;
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        return null;
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        return null;
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        return null;
    }

    public override NumericDocValues GetNormValues(string field)
    {
        return null; // Is this needed?  See MemoryIndex for a way to do it.
    }

    public override FieldInfos FieldInfos => fieldInfos;

    public override IBits LiveDocs => null;

    public override PointValues GetPointValues(string fieldName)
    {
        return null;
    }

    public override FloatVectorValues GetFloatVectorValues(string fieldName)
    {
        return null;
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        return null;
    }

    public override ByteVectorValues GetByteVectorValues(string fieldName)
    {
        return null;
    }

    public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
    }

    public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
    }

    public override void CheckIntegrity()
    {
    }

    public override TermVectors GetTermVectors()
    {
        return new AnonymousTermVectors(this);
    }

    private sealed class AnonymousTermVectors(TermVectorLeafReader pclass) : TermVectors
    {
        public override Fields Get(int docID)
        {
            if (docID != 0)
            {
                return null;
            }
            else
            {
                return pclass.fields;
            }
        }
    }

    public override int NumDocs => 1;

    public override int MaxDoc => 1;

    public override StoredFields GetStoredFields()
    {
        return new AnonymousStoredFields();
    }

    private sealed class AnonymousStoredFields() : StoredFields
    {
        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
        }
    }

    public override LeafMetaData MetaData => new LeafMetaData(Version.Latest.Major, null, null, false);

    public override ICacheHelper CoreCacheHelper => null;

    public override ICacheHelper ReaderCacheHelper => null;
}
