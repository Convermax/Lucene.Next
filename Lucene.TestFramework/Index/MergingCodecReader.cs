using Lucene.Codecs;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Tests.Index;

public class MergingCodecReader : FilterCodecReader
{
    private readonly CloseableThreadLocal<StoredFieldsReader> fieldsReader;
    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal<StoredFieldsReader>
    {
        protected override StoredFieldsReader InitialValue()
        {
            return this.pclass.@in.GetFieldsReader().GetMergeInstance();
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly CloseableThreadLocal<NormsProducer> normsReader;
    private sealed class AnonymousCloseableThreadLocal1 : CloseableThreadLocal<NormsProducer>
    {
        protected override NormsProducer InitialValue()
        {
            NormsProducer norms = this.pclass.@in.GetNormsReader();
            if (norms == null)
            {
                return null;
            }
            else
            {
                return norms.GetMergeInstance();
            }
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal1(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly CloseableThreadLocal<DocValuesProducer> docValuesReader;
    private sealed class AnonymousCloseableThreadLocal2 : CloseableThreadLocal<DocValuesProducer>
    {
        protected override DocValuesProducer InitialValue()
        {
            DocValuesProducer docValues = this.pclass.@in.GetDocValuesReader();
            if (docValues == null)
            {
                return null;
            }
            else
            {
                return docValues.GetMergeInstance();
            }
        }

        private readonly MergingCodecReader pclass;
        public AnonymousCloseableThreadLocal2(MergingCodecReader pclass)
        {
            this.pclass = pclass;
        }
    }

    // TODO: other formats too
    /// <summary>
    /// Wrap the given instance.
    /// </summary>
    public MergingCodecReader(CodecReader @in) : base(@in)
    {
        fieldsReader = new AnonymousCloseableThreadLocal(this);
        normsReader = new AnonymousCloseableThreadLocal1(this);
        docValuesReader = new AnonymousCloseableThreadLocal2(this);
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        return fieldsReader.Get();
    }

    public override NormsProducer GetNormsReader()
    {
        return normsReader.Get();
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        return docValuesReader.Get();
    }

    public override ICacheHelper GetCoreCacheHelper()
    {
        // same content, we can delegate
        return @in.GetCoreCacheHelper();
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        // same content, we can delegate
        return @in.GetReaderCacheHelper();
    }
}
