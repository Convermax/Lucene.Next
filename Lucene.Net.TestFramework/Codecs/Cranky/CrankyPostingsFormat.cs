using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Cranky;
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