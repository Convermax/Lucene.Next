using J2N;
using Lucene.Codecs;
using Lucene.Index;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyPostingsFormat : PostingsFormat
{
    internal readonly PostingsFormat @delegate;
    internal readonly Random random;
    internal CrankyPostingsFormat(PostingsFormat @delegate, Random random) : base(@delegate.GetName())
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from PostingsFormat.fieldsConsumer()");
        }

        return new CrankyFieldsConsumer(@delegate.FieldsConsumer(state), random);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return @delegate.FieldsProducer(state);
    }

    internal class CrankyFieldsConsumer : FieldsConsumer
    {
        internal readonly FieldsConsumer @delegate;
        internal readonly Random random;
        internal CrankyFieldsConsumer(FieldsConsumer @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from FieldsConsumer.write()");
            }

            @delegate.Write(fields, norms);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from FieldsConsumer.close()");
            }
        }
    }
}
