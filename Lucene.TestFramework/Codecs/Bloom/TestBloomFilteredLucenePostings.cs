using Lucene.Codecs;
using Lucene.Codecs.Bloom;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Tests.Codecs.Bloom;

public sealed class TestBloomFilteredLucenePostings : PostingsFormat
{
    private BloomFilteringPostingsFormat @delegate;
    // Special class used to avoid OOM exceptions where Junit tests create many
    // fields.
    internal class LowMemoryBloomFactory : BloomFilterFactory
    {
        public override FuzzySet GetSetForField(SegmentWriteState state, FieldInfo info)
        {
            return FuzzySet.CreateSetBasedOnMaxMemory(1024);
        }

        public override bool IsSaturated(FuzzySet bloomFilter, FieldInfo fieldInfo)
        {
            // For test purposes always maintain the BloomFilter - even past the point
            // of usefulness when all bits are set
            return false;
        }
    }

    public TestBloomFilteredLucenePostings() : base("TestBloomFilteredLucenePostings")
    {
        @delegate = new BloomFilteringPostingsFormat(TestUtil.GetDefaultPostingsFormat(), new LowMemoryBloomFactory());
    }

    public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
    {
        return @delegate.GetFieldsConsumer(state);
    }

    public override FieldsProducer GetFieldsProducer(SegmentReadState state)
    {
        return @delegate.GetFieldsProducer(state);
    }

    public override string ToString()
    {
        return "TestBloomFilteredLucenePostings(" + @delegate + ")";
    }
}
