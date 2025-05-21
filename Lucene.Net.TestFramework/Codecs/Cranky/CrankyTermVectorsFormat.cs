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
internal class CrankyTermVectorsFormat : TermVectorsFormat
{
    internal readonly TermVectorsFormat @delegate;
    internal readonly Random random;
    internal CrankyTermVectorsFormat(TermVectorsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override TermVectorsReader VectorsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Org.Apache.Lucene.Store.IOContext context)
    {
        return @delegate.VectorsReader(directory, segmentInfo, fieldInfos, context);
    }

    public override TermVectorsWriter VectorsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, Org.Apache.Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from TermVectorsFormat.vectorsWriter()");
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
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.merge()");
            }

            return base.Merge(mergeState);
        }

        public override void Finish(int numDocs)
        {
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.finish()");
            }

            @delegate.Finish(numDocs);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            if (random.NextInt(100) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.close()");
            }
        }

        public override void StartDocument(int numVectorFields)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.startDocument()");
            }

            @delegate.StartDocument(numVectorFields);
        }

        public override void FinishDocument()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.finishDocument()");
            }

            @delegate.FinishDocument();
        }

        public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.startField()");
            }

            @delegate.StartField(info, numTerms, positions, offsets, payloads);
        }

        public override void FinishField()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.finishField()");
            }

            @delegate.FinishField();
        }

        public override void StartTerm(BytesRef term, int freq)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.startTerm()");
            }

            @delegate.StartTerm(term, freq);
        }

        public override void FinishTerm()
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.finishTerm()");
            }

            @delegate.FinishTerm();
        }

        public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.addPosition()");
            }

            @delegate.AddPosition(position, startOffset, endOffset, payload);
        }

        public override void AddProx(int numProx, Org.Apache.Lucene.Store.DataInput positions, Org.Apache.Lucene.Store.DataInput offsets)
        {
            if (random.NextInt(10000) == 0)
            {
                throw new System.IO.IOException("Fake IOException from TermVectorsWriter.addProx()");
            }

            base.AddProx(numProx, positions, offsets);
        }

        public override long RamBytesUsed()
        {
            return @delegate.RamBytesUsed();
        }

        public virtual Collection<Accountable> GetChildResources()
        {
            return Collections.Singleton(@delegate);
        }
    }
}