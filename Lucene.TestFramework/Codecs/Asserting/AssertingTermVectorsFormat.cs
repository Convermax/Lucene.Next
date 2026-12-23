using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Tests.Codecs.Asserting;
public class AssertingTermVectorsFormat : TermVectorsFormat
{
    private readonly TermVectorsFormat @delegate;
    public AssertingTermVectorsFormat() : this(TestUtil.GetDefaultCodec().TermVectorsFormat())
    {
    }

    public AssertingTermVectorsFormat(TermVectorsFormat @delegate)
    {
        this.@delegate = @delegate;
    }

    public override TermVectorsReader VectorsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Lucene.Store.IOContext context)
    {
        return new AssertingTermVectorsReader(@delegate.VectorsReader(directory, segmentInfo, fieldInfos, context), segmentInfo.MaxDoc());
    }

    public override TermVectorsWriter VectorsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, Lucene.Store.IOContext context)
    {
        return new AssertingTermVectorsWriter(@delegate.VectorsWriter(directory, segmentInfo, context));
    }

    public override string ToString()
    {
        return "AssertingTermVectorsFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingTermVectorsReader : TermVectorsReader
    {
        private readonly TermVectorsReader @in;
        private readonly int maxDoc;

        internal AssertingTermVectorsReader(TermVectorsReader @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            // do a few simple checks on init
            if (Asserts.Enabled && !(ToString() != null))
                throw new InvalidOperationException("ToString()!=null");
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override void Prefetch(int docID)
        {
            if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                throw new InvalidOperationException("docID>=0&&docID<maxDoc");
            @in.Prefetch(docID);
        }

        public override Fields Get(int doc)
        {
            Fields fields = @in[doc];
            return fields == null ? null : new AssertingLeafReader.AssertingFields(fields);
        }

        public override TermVectorsReader Clone()
        {
            return new AssertingTermVectorsReader(@in.Clone(), maxDoc);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override TermVectorsReader GetMergeInstance()
        {
            return new AssertingTermVectorsReader(@in.GetMergeInstance(), maxDoc);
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
            if (Asserts.Enabled && !(fieldCount == 0))
                throw new InvalidOperationException("fieldCount==0");
            if (Asserts.Enabled && !(docStatus != Status.STARTED))
                throw new InvalidOperationException("docStatus!=Status.STARTED");
            @in.StartDocument(numVectorFields);
            docStatus = Status.STARTED;
            fieldCount = numVectorFields;
            docCount++;
        }

        public override void FinishDocument()
        {
            if (Asserts.Enabled && !(fieldCount == 0))
                throw new InvalidOperationException("fieldCount==0");
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.FinishDocument();
            docStatus = Status.FINISHED;
        }

        public override void StartField(FieldInfo info, int numTerms, bool positions, bool offsets, bool payloads)
        {
            if (Asserts.Enabled && !(termCount == 0))
                throw new InvalidOperationException("termCount==0");
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            if (Asserts.Enabled && !(fieldStatus != Status.STARTED))
                throw new InvalidOperationException("fieldStatus!=Status.STARTED");
            @in.StartField(info, numTerms, positions, offsets, payloads);
            fieldStatus = Status.STARTED;
            termCount = numTerms;
            hasPositions = positions || offsets || payloads;
        }

        public override void FinishField()
        {
            if (Asserts.Enabled && !(termCount == 0))
                throw new InvalidOperationException("termCount==0");
            if (Asserts.Enabled && !(fieldStatus == Status.STARTED))
                throw new InvalidOperationException("fieldStatus==Status.STARTED");
            @in.FinishField();
            fieldStatus = Status.FINISHED;
            --fieldCount;
        }

        public override void StartTerm(BytesRef term, int freq)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            if (Asserts.Enabled && !(fieldStatus == Status.STARTED))
                throw new InvalidOperationException("fieldStatus==Status.STARTED");
            if (Asserts.Enabled && !(termStatus != Status.STARTED))
                throw new InvalidOperationException("termStatus!=Status.STARTED");
            @in.StartTerm(term, freq);
            termStatus = Status.STARTED;
            positionCount = hasPositions ? freq : 0;
        }

        public override void FinishTerm()
        {
            if (Asserts.Enabled && !(positionCount == 0))
                throw new InvalidOperationException("positionCount==0");
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            if (Asserts.Enabled && !(fieldStatus == Status.STARTED))
                throw new InvalidOperationException("fieldStatus==Status.STARTED");
            if (Asserts.Enabled && !(termStatus == Status.STARTED))
                throw new InvalidOperationException("termStatus==Status.STARTED");
            @in.FinishTerm();
            termStatus = Status.FINISHED;
            --termCount;
        }

        public override void AddPosition(int position, int startOffset, int endOffset, BytesRef payload)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            if (Asserts.Enabled && !(fieldStatus == Status.STARTED))
                throw new InvalidOperationException("fieldStatus==Status.STARTED");
            if (Asserts.Enabled && !(termStatus == Status.STARTED))
                throw new InvalidOperationException("termStatus==Status.STARTED");
            @in.AddPosition(position, startOffset, endOffset, payload);
            --positionCount;
        }

        public override int Merge(MergeState mergeState)
        {
            // note that there's a direct concrete type check in Lucene90CompressingTermVectorsWriter
            // that this will skip
            if (Asserts.Enabled && !(docStatus == Status.UNDEFINED))
                throw new InvalidOperationException("docStatus==Status.UNDEFINED");
            TermVectorsReader[] readers = mergeState.termVectorsReaders;
            for (int i = 0; i < readers.Length; i++)
            {
                if (readers[i] != null && readers[i] is AssertingTermVectorsReader == false)
                {
                    readers[i] = new AssertingTermVectorsReader(readers[i], mergeState.maxDocs[i]);
                }
            }

            return @in.Merge(mergeState);
        }

        public override void Finish(int numDocs)
        {
            if (Asserts.Enabled && !(docCount == numDocs))
                throw new InvalidOperationException("docCount==numDocs");
            if (Asserts.Enabled && !(docStatus == (numDocs > 0 ? Status.FINISHED : Status.UNDEFINED)))
                throw new InvalidOperationException("docStatus==(numDocs>0?Status.FINISHED:Status.UNDEFINED)");
            if (Asserts.Enabled && !(fieldStatus != Status.STARTED))
                throw new InvalidOperationException("fieldStatus!=Status.STARTED");
            if (Asserts.Enabled && !(termStatus != Status.STARTED))
                throw new InvalidOperationException("termStatus!=Status.STARTED");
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

        public virtual ICollection<Accountable> GetChildResources()
        {
            return Collections.Singleton<Accountable>(@in);
        }
    }
}