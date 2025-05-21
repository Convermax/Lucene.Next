using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class AssertingStoredFieldsFormat : StoredFieldsFormat
{
    private readonly StoredFieldsFormat @in = TestUtil.GetDefaultCodec().StoredFieldsFormat();
    public override StoredFieldsReader FieldsReader(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, FieldInfos fn, Org.Apache.Lucene.Store.IOContext context)
    {
        return new AssertingStoredFieldsReader(@in.FieldsReader(directory, si, fn, context), si.MaxDoc(), false);
    }

    public override StoredFieldsWriter FieldsWriter(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        return new AssertingStoredFieldsWriter(@in.FieldsWriter(directory, si, context));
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
            this.creationThread = Thread.CurrentThread();
            // do a few simple checks on init
            if (!(ToString() != null))
                Debug.Fail("ToString()!=null");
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
            if (!(n >= 0 && n < maxDoc))
                Debug.Fail("n>=0&&n<maxDoc");
            @in.Document(n, visitor);
        }

        public override StoredFieldsReader Clone()
        {
            if (!(merging == false))
                Debug.Fail("Merge instances do not support cloning");
            return new AssertingStoredFieldsReader(@in.Clone(), maxDoc, false);
        }

        public override void CheckIntegrity()
        {
            @in.CheckIntegrity();
        }

        public override StoredFieldsReader GetMergeInstance()
        {
            return new AssertingStoredFieldsReader(@in.GetMergeInstance(), maxDoc, true);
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
            if (!(docStatus != Status.STARTED))
                Debug.Fail("docStatus!=Status.STARTED");
            @in.StartDocument();
            numWritten++;
            docStatus = Status.STARTED;
        }

        public override void FinishDocument()
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.FinishDocument();
            docStatus = Status.FINISHED;
        }

        public override void WriteField(FieldInfo info, int value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, long value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, float value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, double value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, BytesRef value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, Org.Apache.Lucene.Store.DataInput value, int length)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value, length);
        }

        public override void WriteField(FieldInfo info, string value)
        {
            if (!(docStatus == Status.STARTED))
                Debug.Fail("docStatus==Status.STARTED");
            @in.WriteField(info, value);
        }

        public override void Finish(int numDocs)
        {
            if (!(docStatus == (numDocs > 0 ? Status.FINISHED : Status.UNDEFINED)))
                Debug.Fail("docStatus==(numDocs>0?Status.FINISHED:Status.UNDEFINED)");
            @in.Finish(numDocs);
            if (!(numDocs == numWritten))
                Debug.Fail("numDocs==numWritten");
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
            return @in.GetChildResources();
        }
    }
}