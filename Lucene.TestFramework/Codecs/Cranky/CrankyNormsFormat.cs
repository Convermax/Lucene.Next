using J2N;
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

    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from NormsFormat.normsConsumer()");
        }

        return new CrankyNormsConsumer(@delegate.NormsConsumer(state), random);
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        return @delegate.NormsProducer(state);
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
                throw new System.IO.IOException("Fake IOException from NormsConsumer.close()");
            }
        }

        public override void AddNormsField(FieldInfo field, NormsProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from NormsConsumer.addNormsField()");
            }

            @delegate.AddNormsField(field, valuesProducer);
        }
    }
}
