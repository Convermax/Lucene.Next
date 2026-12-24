using J2N;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyStoredFieldsFormat : StoredFieldsFormat
{
    internal readonly StoredFieldsFormat @delegate;
    internal readonly Random random;
    internal CrankyStoredFieldsFormat(StoredFieldsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override StoredFieldsReader FieldsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, FieldInfos fn, Lucene.Store.IOContext context)
    {
        return @delegate.FieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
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

        public override void WriteField(FieldInfo info, StoredFieldDataInput value)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from StoredFieldsWriter.writeField()");
            }

            @delegate.WriteField(info, value);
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

        public virtual ICollection<Accountable> GetChildResources()
        {
            return ((Accountable)@delegate).GetChildResources();
        }
    }
}
