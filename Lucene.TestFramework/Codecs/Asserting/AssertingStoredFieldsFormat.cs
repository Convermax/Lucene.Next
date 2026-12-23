using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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
public class AssertingStoredFieldsFormat : StoredFieldsFormat
{
    private readonly StoredFieldsFormat @delegate;
    public AssertingStoredFieldsFormat() : this(TestUtil.GetDefaultCodec().StoredFieldsFormat())
    {
    }

    public AssertingStoredFieldsFormat(StoredFieldsFormat @delegate)
    {
        this.@delegate = @delegate;
    }

    public override StoredFieldsReader FieldsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, FieldInfos fn, Lucene.Store.IOContext context)
    {
        return new AssertingStoredFieldsReader(@delegate.FieldsReader(directory, si, fn, context), si.MaxDoc(), false);
    }

    public override StoredFieldsWriter FieldsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        return new AssertingStoredFieldsWriter(@delegate.FieldsWriter(directory, si, context));
    }

    public override string ToString()
    {
        return "AssertingStoredFieldsFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingStoredFieldsReader : StoredFieldsReader
    {
        private readonly StoredFieldsReader @in;
        private readonly int maxDoc;
        private readonly bool merging;
        private readonly ThreadWrapper creationThread;
        internal AssertingStoredFieldsReader(StoredFieldsReader @in, int maxDoc, bool merging)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.merging = merging;
            this.creationThread = Thread.CurrentThread;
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

        public override void Document(int n, StoredFieldVisitor visitor)
        {
            AssertingCodec.AssertThread("StoredFieldsReader", creationThread);
            if (Asserts.Enabled && !(n >= 0 && n < maxDoc))
                throw new InvalidOperationException("n>=0&&n<maxDoc");
            @in.Document(n, visitor);
        }

        public override void Prefetch(int docID)
        {
            AssertingCodec.AssertThread("StoredFieldsReader", creationThread);
            if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                throw new InvalidOperationException("docID>=0&&docID<maxDoc");
            @in.Prefetch(docID);
        }

        public override StoredFieldsReader Clone()
        {
            if (Asserts.Enabled && !(merging == false))
                throw new InvalidOperationException("Merge instances do not support cloning");
            return new AssertingStoredFieldsReader(@in.Clone(), maxDoc, false);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override StoredFieldsReader GetMergeInstance()
        {
            return new AssertingStoredFieldsReader(@in.GetMergeInstance(), maxDoc, true);
        }

        public override void FinishMerge()
        {
            @in.FinishMerge();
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

    internal class AssertingStoredFieldsWriter : StoredFieldsWriter
    {
        private readonly StoredFieldsWriter @in;
        private int numWritten;
        private Status docStatus;
        internal AssertingStoredFieldsWriter(StoredFieldsWriter @in)
        {
            this.@in = @in;
            this.docStatus = Status.UNDEFINED;
        }

        public override void StartDocument()
        {
            if (Asserts.Enabled && !(docStatus != Status.STARTED))
                throw new InvalidOperationException("docStatus!=Status.STARTED");
            @in.StartDocument();
            numWritten++;
            docStatus = Status.STARTED;
        }

        public override void FinishDocument()
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.FinishDocument();
            docStatus = Status.FINISHED;
        }

        public override void WriteField(FieldInfo info, int value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, long value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, float value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, double value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, BytesRef value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, StoredFieldDataInput value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, string value)
        {
            if (Asserts.Enabled && !(docStatus == Status.STARTED))
                throw new InvalidOperationException("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void Finish(int numDocs)
        {
            if (Asserts.Enabled && !(docStatus == (numDocs > 0 ? Status.FINISHED : Status.UNDEFINED)))
                throw new InvalidOperationException("docStatus==(numDocs>0?Status.FINISHED:Status.UNDEFINED)");
            @in.Finish(numDocs);
            if (Asserts.Enabled && !(numDocs == numWritten))
                throw new InvalidOperationException("numDocs==numWritten");
        }

        public override int Merge(MergeState mergeState)
        {
            // note that there's a direct concrete type check in Lucene90CompressingStoredFieldsWriter
            // that this will skip
            if (Asserts.Enabled && !(docStatus == Status.UNDEFINED))
                throw new InvalidOperationException("docStatus==Status.UNDEFINED");
            StoredFieldsReader[] readers = mergeState.storedFieldsReaders;
            for (int i = 0; i < readers.Length; i++)
            {
                if (readers[i] != null && readers[i] is AssertingStoredFieldsReader == false)
                {
                    readers[i] = new AssertingStoredFieldsReader(readers[i], mergeState.maxDocs[i], true);
                }
            }

            return @in.Merge(mergeState);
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
            return ((Accountable)@in).GetChildResources();
        }
    }
}