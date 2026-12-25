using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

internal abstract class DocValuesLeafReader : LeafReader
{
    public override ICacheHelper CoreCacheHelper
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override Terms GetTerms(string field)
    {
        throw new NotSupportedException();
    }

    public override NumericDocValues GetNormValues(string field)
    {
        throw new NotSupportedException();
    }

    public override IBits LiveDocs
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override PointValues GetPointValues(string field)
    {
        throw new NotSupportedException();
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public sealed override Float16VectorValues GetFloat16VectorValues(string field)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        throw new NotSupportedException();
    }

    public override void CheckIntegrity()
    {
        throw new NotSupportedException();
    }

    public override LeafMetaData MetaData
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override TermVectors GetTermVectors()
    {
        throw new NotSupportedException();
    }

    public override int NumDocs
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override int MaxDoc
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override StoredFields GetStoredFields()
    {
        throw new NotSupportedException();
    }

    protected internal override void DoClose()
    {
        throw new NotSupportedException();
    }

    public override ICacheHelper ReaderCacheHelper
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        throw new NotSupportedException();
    }
}
