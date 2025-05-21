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