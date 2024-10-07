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
            @in.Document(n, visitor);
        }

        public override StoredFieldsReader Clone()
        {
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
            @in.StartDocument();
            numWritten++;
            docStatus = Status.STARTED;
        }

        public override void FinishDocument()
        {
            @in.FinishDocument();
            docStatus = Status.FINISHED;
        }

        public override void WriteField(FieldInfo info, int value)
        {
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, long value)
        {
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, float value)
        {
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, double value)
        {
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, BytesRef value)
        {
            @in.WriteField(info, value);
        }

        public override void WriteField(FieldInfo info, Org.Apache.Lucene.Store.DataInput value, int length)
        {
            @in.WriteField(info, value, length);
        }

        public override void WriteField(FieldInfo info, string value)
        {
            @in.WriteField(info, value);
        }

        public override void Finish(int numDocs)
        {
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
            return @in.GetChildResources();
        }
    }
}