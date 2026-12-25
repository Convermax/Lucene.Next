using Lucene.Codecs;
using Lucene.Index;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyNormsFormat : NormsFormat
{
    internal readonly NormsFormat @delegate;
    internal readonly Random random;
    internal CrankyNormsFormat(NormsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override NormsConsumer GetNormsConsumer(SegmentWriteState state)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from NormsFormat.normsConsumer()");
        }

        return new CrankyNormsConsumer(@delegate.GetNormsConsumer(state), random);
    }

    public override NormsProducer GetNormsProducer(SegmentReadState state)
    {
        return @delegate.GetNormsProducer(state);
    }

    internal class CrankyNormsConsumer : NormsConsumer
    {
        internal readonly NormsConsumer @delegate;
        internal readonly Random random;
        internal CrankyNormsConsumer(NormsConsumer @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException from NormsConsumer.close()");
            }
        }

        public override void AddNormsField(FieldInfo field, NormsProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException from NormsConsumer.addNormsField()");
            }

            @delegate.AddNormsField(field, valuesProducer);
        }
    }
}
