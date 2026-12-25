using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyTermVectorsFormat : TermVectorsFormat
{
    internal readonly TermVectorsFormat @delegate;
    internal readonly Random random;
    internal CrankyTermVectorsFormat(TermVectorsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override TermVectorsReader VectorsReader(Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, IOContext context)
    {
        return @delegate.VectorsReader(directory, segmentInfo, fieldInfos, context);
    }

    public override TermVectorsWriter VectorsWriter(Directory directory, SegmentInfo segmentInfo, IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from TermVectorsFormat.vectorsWriter()");
        }

        return new CrankyTermVectorsWriter(@delegate.VectorsWriter(directory, segmentInfo, context), random);
    }

    internal class CrankyTermVectorsWriter : TermVectorsWriter
    {
        internal readonly TermVectorsWriter @delegate;
        internal readonly Random random;
        internal CrankyTermVectorsWriter(TermVectorsWriter @delegate, Random random)
        {
            this.@delegate = @delegate;
            this.random = random;
        }

        public override int Merge(MergeState mergeState)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.merge()");
            }

            return base.Merge(mergeState);
        }

        public override void Finish(int numDocs)
        {
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.finish()");
            }

            @delegate.Finish(numDocs);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.close()");
            }
        }

        public override void StartDocument(int numVectorFields)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.startDocument()");
            }

            @delegate.StartDocument(numVectorFields);
        }

        public override void FinishDocument()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.finishDocument()");
            }

            @delegate.FinishDocument();
        }

        public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.startField()");
            }

            @delegate.StartField(info, numTerms, positions, offsets, payloads);
        }

        public override void FinishField()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.finishField()");
            }

            @delegate.FinishField();
        }

        public override void StartTerm(BytesRef term, int freq)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.startTerm()");
            }

            @delegate.StartTerm(term, freq);
        }

        public override void FinishTerm()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.finishTerm()");
            }

            @delegate.FinishTerm();
        }

        public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.addPosition()");
            }

            @delegate.AddPosition(position, startOffset, endOffset, payload);
        }

        public override void AddProx(int numProx, DataInput positions, DataInput offsets)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new IOException("Fake IOException from TermVectorsWriter.addProx()");
            }

            base.AddProx(numProx, positions, offsets);
        }

        public override long RamBytesUsed()
        {
            return @delegate.RamBytesUsed();
        }

        public virtual ICollection<IAccountable> GetChildResources()
        {
            return Collections.Singleton<IAccountable>(@delegate);
        }
    }
}
