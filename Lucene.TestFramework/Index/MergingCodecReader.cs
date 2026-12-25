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
            return this.pclass.@in.FieldsReader.GetMergeInstance();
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
            NormsProducer norms = this.pclass.@in.NormsReader;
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
            DocValuesProducer docValues = this.pclass.@in.DocValuesReader;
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

    public override StoredFieldsReader FieldsReader => fieldsReader.Get();

    public override NormsProducer NormsReader => normsReader.Get();

    public override DocValuesProducer DocValuesReader => docValuesReader.Get();

    public override ICacheHelper CoreCacheHelper
    {
        get
        {
            // same content, we can delegate
            return @in.CoreCacheHelper;
        }
    }

    public override ICacheHelper ReaderCacheHelper
    {
        get
        {
            // same content, we can delegate
            return @in.ReaderCacheHelper;
        }
    }
}
