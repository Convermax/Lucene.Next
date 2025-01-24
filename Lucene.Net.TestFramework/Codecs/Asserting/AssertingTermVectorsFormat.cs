using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class AssertingTermVectorsFormat : TermVectorsFormat
{
    private readonly TermVectorsFormat @in = TestUtil.GetDefaultCodec().TermVectorsFormat();
    public override TermVectorsReader VectorsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Org.Apache.Lucene.Store.IOContext context)
    {
        return new AssertingTermVectorsReader(@in.VectorsReader(directory, segmentInfo, fieldInfos, context));
    }

    public override TermVectorsWriter VectorsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, Org.Apache.Lucene.Store.IOContext context)
    {
        return new AssertingTermVectorsWriter(@in.VectorsWriter(directory, segmentInfo, context));
    }

    internal class AssertingTermVectorsReader : TermVectorsReader
    {
        private readonly TermVectorsReader @in;
        internal AssertingTermVectorsReader(TermVectorsReader @in)
        {
            this.@in = @in;
            // do a few simple checks on init
            if (!(ToString() != null))
                throw new InvalidOperationException();
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override Fields Get(int doc)
        {
            Fields fields = @in[doc];
            return fields == null ? null : new AssertingLeafReader.AssertingFields(fields);
        }

        public override TermVectorsReader Clone()
        {
            return new AssertingTermVectorsReader(@in.Clone());
        }

        public override void CheckIntegrity()
        {
            @in.CheckIntegrity();
        }

        public override TermVectorsReader GetMergeInstance()
        {
            return new AssertingTermVectorsReader(@in.GetMergeInstance());
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }

    internal enum Status
    {
        UNDEFINED,
        STARTED,
        FINISHED
    }

    internal class AssertingTermVectorsWriter : TermVectorsWriter
    {
        private readonly TermVectorsWriter @in;
        private Status docStatus, fieldStatus, termStatus;
        private int docCount, fieldCount, termCount, positionCount;
        internal bool hasPositions;
        internal AssertingTermVectorsWriter(TermVectorsWriter @in)
        {
            this.@in = @in;
            docStatus = Status.UNDEFINED;
            fieldStatus = Status.UNDEFINED;
            termStatus = Status.UNDEFINED;
            fieldCount = termCount = positionCount = 0;
        }

        public override void StartDocument(int numVectorFields)
        {
            if (!(fieldCount == 0))
                throw new InvalidOperationException();
            if (!(docStatus != Status.STARTED))
                throw new InvalidOperationException();
            @in.StartDocument(numVectorFields);
            docStatus = Status.STARTED;
            fieldCount = numVectorFields;
            docCount++;
        }

        public override void FinishDocument()
        {
            if (!(fieldCount == 0))
                throw new InvalidOperationException();
            if (!(docStatus == Status.STARTED))
                throw new InvalidOperationException();
            @in.FinishDocument();
            docStatus = Status.FINISHED;
        }

        public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
        {
            if (!(termCount == 0))
                throw new InvalidOperationException();
            if (!(docStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(fieldStatus != Status.STARTED))
                throw new InvalidOperationException();
            @in.StartField(info, numTerms, positions, offsets, payloads);
            fieldStatus = Status.STARTED;
            termCount = numTerms;
            hasPositions = positions || offsets || payloads;
        }

        public override void FinishField()
        {
            if (!(termCount == 0))
                throw new InvalidOperationException();
            if (!(fieldStatus == Status.STARTED))
                throw new InvalidOperationException();
            @in.FinishField();
            fieldStatus = Status.FINISHED;
            --fieldCount;
        }

        public override void StartTerm(BytesRef term, int freq)
        {
            if (!(docStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(fieldStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(termStatus != Status.STARTED))
                throw new InvalidOperationException();
            @in.StartTerm(term, freq);
            termStatus = Status.STARTED;
            positionCount = hasPositions ? freq : 0;
        }

        public override void FinishTerm()
        {
            if (!(positionCount == 0))
                throw new InvalidOperationException();
            if (!(docStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(fieldStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(termStatus == Status.STARTED))
                throw new InvalidOperationException();
            @in.FinishTerm();
            termStatus = Status.FINISHED;
            --termCount;
        }

        public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
        {
            if (!(docStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(fieldStatus == Status.STARTED))
                throw new InvalidOperationException();
            if (!(termStatus == Status.STARTED))
                throw new InvalidOperationException();
            @in.AddPosition(position, startOffset, endOffset, payload);
            --positionCount;
        }

        public override void Finish(int numDocs)
        {
            if (!(docCount == numDocs))
                throw new InvalidOperationException();
            if (!(docStatus == (numDocs > 0 ? Status.FINISHED : Status.UNDEFINED)))
                throw new InvalidOperationException();
            if (!(fieldStatus != Status.STARTED))
                throw new InvalidOperationException();
            if (!(termStatus != Status.STARTED))
                throw new InvalidOperationException();
            @in.Finish(numDocs);
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override long RamBytesUsed()
        {
            return @in.RamBytesUsed();
        }

        public virtual Collection<Accountable> GetChildResources()
        {
            return Collections.Singleton(@in);
        }
    }
}