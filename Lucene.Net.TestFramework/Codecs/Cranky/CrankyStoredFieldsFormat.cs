using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
internal class CrankyStoredFieldsFormat : StoredFieldsFormat
{
    internal readonly StoredFieldsFormat @delegate;
    internal readonly Random random;
    internal CrankyStoredFieldsFormat(StoredFieldsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override StoredFieldsReader FieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context)
    {
        return @delegate.FieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from StoredFieldsFormat.fieldsWriter()");
        }

        return new CrankyStoredFieldsWriter(@delegate.FieldsWriter(directory, si, context), random);
    }

    internal class CrankyStoredFieldsWriter : StoredFieldsWriter
    {
        internal readonly StoredFieldsWriter @delegate;
        internal readonly Random random;
        internal CrankyStoredFieldsWriter(StoredFieldsWriter @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override void Finish(int numDocs)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.finish()");
            }

            @delegate.Finish(numDocs);
        }

        public override int Merge(MergeState mergeState)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.merge()");
            }

            return base.Merge(mergeState);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(1000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.close()");
            }
        }

        public override void StartDocument()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.startDocument()");
            }

            @delegate.StartDocument();
        }

        public override void FinishDocument()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.finishDocument()");
            }

            @delegate.FinishDocument();
        }

        public override void WriteField(FieldInfo info, int value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, long value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, float value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, double value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, BytesRef value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, Org.Apache.Lucene.Store.DataInput value, int length)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value, length);
        }

        public override void WriteField(FieldInfo info, string value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
        }

        public override long RamBytesUsed()
        {
            return @delegate.RamBytesUsed();
        }

        public virtual Collection<Accountable> GetChildResources()
        {
            return @delegate.GetChildResources();
        }
    }
}