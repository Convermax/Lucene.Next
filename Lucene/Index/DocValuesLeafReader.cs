using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

internal abstract class DocValuesLeafReader : LeafReader
{
    public override ICacheHelper GetCoreCacheHelper()
    {
        throw new NotSupportedException();
    }

    public override Terms Terms(string field)
    {
        throw new NotSupportedException();
    }

    public override NumericDocValues GetNormValues(string field)
    {
        throw new NotSupportedException();
    }

    public override IBits GetLiveDocs()
    {
        throw new NotSupportedException();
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

    public override LeafMetaData GetMetaData()
    {
        throw new NotSupportedException();
    }

    public override TermVectors TermVectors()
    {
        throw new NotSupportedException();
    }

    public override int NumDocs()
    {
        throw new NotSupportedException();
    }

    public override int MaxDoc()
    {
        throw new NotSupportedException();
    }

    public override StoredFields StoredFields()
    {
        throw new NotSupportedException();
    }

    protected internal override void DoClose()
    {
        throw new NotSupportedException();
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        throw new NotSupportedException();
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        throw new NotSupportedException();
    }
}
