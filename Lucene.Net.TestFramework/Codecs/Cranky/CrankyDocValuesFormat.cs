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
internal class CrankyDocValuesFormat : DocValuesFormat
{
    internal readonly DocValuesFormat @delegate;
    internal readonly Random random;
    internal CrankyDocValuesFormat(DocValuesFormat @delegate, Random random) : base(@delegate.GetName())
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from DocValuesFormat.fieldsConsumer()");
        }

        return new CrankyDocValuesConsumer(@delegate.FieldsConsumer(state), random);
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        return @delegate.FieldsProducer(state);
    }

    internal class CrankyDocValuesConsumer : DocValuesConsumer
    {
        internal readonly DocValuesConsumer @delegate;
        internal readonly Random random;
        internal CrankyDocValuesConsumer(DocValuesConsumer @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.close()");
            }
        }

        public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.addNumericField()");
            }

            @delegate.AddNumericField(field, valuesProducer);
        }

        public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.addBinaryField()");
            }

            @delegate.AddBinaryField(field, valuesProducer);
        }

        public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.addSortedField()");
            }

            @delegate.AddSortedField(field, valuesProducer);
        }

        public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.addSortedNumericField()");
            }

            @delegate.AddSortedNumericField(field, valuesProducer);
        }

        public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from DocValuesConsumer.addSortedSetField()");
            }

            @delegate.AddSortedSetField(field, valuesProducer);
        }
    }
}