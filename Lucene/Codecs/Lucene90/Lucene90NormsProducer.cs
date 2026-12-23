using static Lucene.Codecs.Lucene90.Lucene90NormsFormat;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene90;
internal sealed class Lucene90NormsProducer : NormsProducer, ICloneable
{
    // metadata maps (just file pointers and minimal stuff)
    private readonly IntObjectHashMap<NormsEntry> norms = new IntObjectHashMap<NormsEntry>();
    private readonly int maxDoc;
    private IndexInput data;
    private bool merging;
    private IntObjectHashMap<IndexInput> disiInputs;
    private IntObjectHashMap<RandomAccessInput> disiJumpTables;
    private IntObjectHashMap<RandomAccessInput> dataInputs;
    internal Lucene90NormsProducer(SegmentReadState state, string dataCodec, string dataExtension, string metaCodec, string metaExtension)
    {
        maxDoc = state.segmentInfo.MaxDoc();
        string metaName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, metaExtension);
        int version = -1;
        // read in the entries from the metadata file.
        using (Lucene.Store.ChecksumIndexInput @in = state.directory.OpenChecksumInput(metaName))
        {
            Exception priorE = null;
            try
            {
                version = CodecUtil.CheckIndexHeader(@in, metaCodec, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                ReadFields(@in, state.fieldInfos);
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(@in, priorE);
            }
        }

        string dataName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dataExtension);
        // Norms have a forward-only access pattern
        data = state.directory.OpenInput(dataName, state.context.WithHints(FileTypeHint.DATA));
        try
        {
            int version2 = CodecUtil.CheckIndexHeader(data, dataCodec, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (version != version2)
            {
                throw new Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + version + ",data=" + version2, data);
            }

            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(data);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this.data);
            throw;
        }
    }

    public override NormsProducer GetMergeInstance()
    {
        Lucene90NormsProducer clone;
        try
        {
            clone = (Lucene90NormsProducer)(base.MemberwiseClone());
        }
        catch (CloneNotSupportedException e)
        {
            // cannot happen
            throw new Exception(nameof(CloneNotSupportedException), e);
        }

        clone.data = data.Clone();
        clone.disiInputs = new IntObjectHashMap<IndexInput>();
        clone.disiJumpTables = new IntObjectHashMap<RandomAccessInput>();
        clone.dataInputs = new IntObjectHashMap<RandomAccessInput>();
        clone.merging = true;
        return clone;
    }

    internal class NormsEntry
    {
        internal byte denseRankPower;
        internal byte bytesPerNorm;
        internal long docsWithFieldOffset;
        internal long docsWithFieldLength;
        internal short jumpTableEntryCount;
        internal int numDocsWithField;
        internal long normsOffset;
    }

    internal abstract class DenseNormsIterator : NumericDocValues
    {
        internal readonly int maxDoc;
        internal int doc = -1;
        internal DenseNormsIterator(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override bool AdvanceExact(int target)
        {
            this.doc = target;
            return true;
        }

        public override long Cost()
        {
            return maxDoc;
        }
    }

    internal abstract class SparseNormsIterator : NumericDocValues
    {
        internal readonly IndexedDISI disi;
        internal SparseNormsIterator(IndexedDISI disi)
        {
            this.disi = disi;
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return disi.AdvanceExact(target);
        }

        public override long Cost()
        {
            return disi.Cost();
        }
    }

    private void ReadFields(IndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }
            else if (!info.HasNorms())
            {
                throw new Lucene.Index.CorruptIndexException("Invalid field: " + info.name, meta);
            }

            NormsEntry entry = new NormsEntry();
            entry.docsWithFieldOffset = meta.ReadLong();
            entry.docsWithFieldLength = meta.ReadLong();
            entry.jumpTableEntryCount = meta.ReadShort();
            entry.denseRankPower = meta.ReadByte();
            entry.numDocsWithField = meta.ReadInt();
            entry.bytesPerNorm = meta.ReadByte();
            switch (entry.bytesPerNorm)
            {
                case 0:
                case 1:
                case 2:
                case 4:
                case 8:
                    break;
                default:
                    throw new Lucene.Index.CorruptIndexException("Invalid bytesPerValue: " + entry.bytesPerNorm + ", field: " + info.name, meta);
                    break;
            }

            entry.normsOffset = meta.ReadLong();
            norms.Put(info.number, entry);
        }
    }

    private RandomAccessInput GetDataInput(FieldInfo field, NormsEntry entry)
    {
        RandomAccessInput slice = null;
        if (merging)
        {
            slice = dataInputs[field.number];
        }

        if (slice == null)
        {
            slice = data.RandomAccessSlice(entry.normsOffset, entry.numDocsWithField * (long)(entry.bytesPerNorm));
            if (merging)
            {
                dataInputs.Put(field.number, slice);
            }

            // Prefetch the first page of data. Following pages are expected to get prefetched through
            // read-ahead.
            if (slice.Length() > 0)
            {
                slice.Prefetch(0, 1);
            }
        }

        return slice;
    }

    private IndexInput GetDisiInput(FieldInfo field, NormsEntry entry)
    {
        if (merging == false)
        {
            return IndexedDISI.CreateBlockSlice(data, "docs", entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount);
        }

        IndexInput @in = disiInputs[field.number];
        if (@in == null)
        {
            @in = IndexedDISI.CreateBlockSlice(data, "docs", entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount);
            disiInputs.Put(field.number, @in);
        }

        // same as in but final
        IndexInput inF = @in;
        // Wrap so that reads can be interleaved from the same thread if two
        // norms instances are pulled and consumed in parallel. Merging usually
        // doesn't need this feature but CheckIndex might, plus we need merge
        // instances to behave well and not be trappy.
        return new AnonymousIndexInput("docs", inF);
    }

    private sealed class AnonymousIndexInput : IndexInput
    {
        internal long offset = 0;
        public override void ReadBytes(byte[] b, int off, int len)
        {
            inF.Seek(offset);
            offset += len;
            inF.ReadBytes(b, off, len);
        }

        public override byte ReadByte()
        {
            throw new NotSupportedException("Unused by IndexedDISI");
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            throw new NotSupportedException("Unused by IndexedDISI");
        }

        public override short ReadShort()
        {
            inF.Seek(offset);
            offset += sizeof(short);
            return inF.ReadShort();
        }

        public override long ReadLong()
        {
            inF.Seek(offset);
            offset += sizeof(long);
            return inF.ReadLong();
        }

        public override void Seek(long pos)
        {
            offset = pos;
        }

        public override long Length()
        {
            return inF.Length();
        }

        public override long GetFilePointer()
        {
            return offset;
        }

        public override void Dispose()
        {
            throw new NotSupportedException("Unused by IndexedDISI");
        }

        public override bool Prefetch(long offset, long length)
        {
            // Not delegating to the wrapped instance on purpose. This is only used for merging.
            return false;
        }

        private readonly string resourceDescription;
        private readonly // same as in but final
        IndexInput inF;
        public AnonymousIndexInput(string resourceDescription, // same as in but final
        IndexInput inF) : base(resourceDescription)
        {
            this.inF = inF;
        }
    }

    private RandomAccessInput GetDisiJumpTable(FieldInfo field, NormsEntry entry)
    {
        RandomAccessInput jumpTable = null;
        if (merging)
        {
            jumpTable = disiJumpTables[field.number];
        }

        if (jumpTable == null)
        {
            jumpTable = IndexedDISI.CreateJumpTable(data, entry.docsWithFieldOffset, entry.docsWithFieldLength, entry.jumpTableEntryCount);
            if (merging)
            {
                disiJumpTables.Put(field.number, jumpTable);
            }
        }

        return jumpTable;
    }

    public override NumericDocValues GetNorms(FieldInfo field)
    {
        NormsEntry entry = norms[field.number];
        if (entry.docsWithFieldOffset == -2)
        {
            // empty
            return DocValues.EmptyNumeric();
        }
        else if (entry.docsWithFieldOffset == -1)
        {
            // dense
            if (entry.bytesPerNorm == 0)
            {
                return new AnonymousDenseNormsIterator(maxDoc, entry);
            }

            RandomAccessInput slice = GetDataInput(field, entry);
            switch (entry.bytesPerNorm)
            {
                case 1:
                    return new AnonymousDenseNormsIterator1(maxDoc, slice);
                case 2:
                    return new AnonymousDenseNormsIterator2(maxDoc, slice);
                case 4:
                    return new AnonymousDenseNormsIterator3(maxDoc, slice);
                case 8:
                    return new AnonymousDenseNormsIterator4(maxDoc, slice);
                default:
                    // should not happen, we already validate bytesPerNorm in readFields
                    throw new InvalidOperationException();
                    break;
            }
        }
        else
        {
            // sparse
            IndexInput disiInput = GetDisiInput(field, entry);
            RandomAccessInput disiJumpTable = GetDisiJumpTable(field, entry);
            IndexedDISI disi = new IndexedDISI(disiInput, disiJumpTable, entry.jumpTableEntryCount, entry.denseRankPower, entry.numDocsWithField);
            if (entry.bytesPerNorm == 0)
            {
                return new AnonymousSparseNormsIterator(disi, entry);
            }

            RandomAccessInput slice = GetDataInput(field, entry);
            switch (entry.bytesPerNorm)
            {
                case 1:
                    return new AnonymousSparseNormsIterator1(disi, slice);
                case 2:
                    return new AnonymousSparseNormsIterator2(disi, slice);
                case 4:
                    return new AnonymousSparseNormsIterator3(disi, slice);
                case 8:
                    return new AnonymousSparseNormsIterator4(disi, slice);
                default:
                    // should not happen, we already validate bytesPerNorm in readFields
                    throw new InvalidOperationException();
                    break;
            }
        }
    }

    private sealed class AnonymousDenseNormsIterator : DenseNormsIterator
    {
        public override long LongValue()
        {
            return entry.normsOffset;
        }

        private readonly int maxDoc;
        private readonly NormsEntry entry;
        public AnonymousDenseNormsIterator(int maxDoc, NormsEntry entry) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.entry = entry;
        }
    }

    private sealed class AnonymousDenseNormsIterator1 : DenseNormsIterator
    {
        // HotSpot inlines the read of a single byte, .NET does not: fetch the ones that follow too.
        private readonly byte[] ahead = new byte[128];
        private int aheadStart;
        private int aheadLength;

        public override long LongValue()
        {
            int i = doc - aheadStart;
            if ((uint)i >= (uint)aheadLength)
            {
                aheadStart = doc;
                aheadLength = Math.Min(ahead.Length, maxDoc - doc);
                slice.ReadBytes(doc, ahead, 0, aheadLength);
                i = 0;
            }

            return ahead[i];
        }

        public override void LongValues(int size, int[] docs, long[] values, long defaultValue)
        {
            for (int i = 0; i < size; i++)
            {
                doc = docs[i];
                values[i] = LongValue();
            }
        }

        private readonly int maxDoc;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNormsIterator1(int maxDoc, RandomAccessInput slice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.slice = slice;
        }
    }

    private sealed class AnonymousDenseNormsIterator2 : DenseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadShort(((long)(doc)) << 1);
        }

        private readonly int maxDoc;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNormsIterator2(int maxDoc, RandomAccessInput slice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.slice = slice;
        }
    }

    private sealed class AnonymousDenseNormsIterator3 : DenseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadInt(((long)(doc)) << 2);
        }

        private readonly int maxDoc;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNormsIterator3(int maxDoc, RandomAccessInput slice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.slice = slice;
        }
    }

    private sealed class AnonymousDenseNormsIterator4 : DenseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadLong(((long)(doc)) << 3);
        }

        private readonly int maxDoc;
        private readonly RandomAccessInput slice;
        public AnonymousDenseNormsIterator4(int maxDoc, RandomAccessInput slice) : base(maxDoc)
        {
            this.maxDoc = maxDoc;
            this.slice = slice;
        }
    }

    private sealed class AnonymousSparseNormsIterator : SparseNormsIterator
    {
        public override long LongValue()
        {
            return entry.normsOffset;
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly NormsEntry entry;
        public AnonymousSparseNormsIterator(Lucene.Codecs.Lucene90.IndexedDISI disi, NormsEntry entry) : base(disi)
        {
            this.disi = disi;
            this.entry = entry;
        }
    }

    private sealed class AnonymousSparseNormsIterator1 : SparseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadByte(disi.Index());
        }

        public override void LongValues(int size, int[] docs, long[] values, long defaultValue)
        {
            // Delegate to help performance: when the super call inlines, calls to
            // #advanceExact/#longValue become monomorphic.
            base.LongValues(size, docs, values, defaultValue);
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNormsIterator1(Lucene.Codecs.Lucene90.IndexedDISI disi, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.slice = slice;
        }
    }

    private sealed class AnonymousSparseNormsIterator2 : SparseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadShort(((long)(disi.Index())) << 1);
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNormsIterator2(Lucene.Codecs.Lucene90.IndexedDISI disi, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.slice = slice;
        }
    }

    private sealed class AnonymousSparseNormsIterator3 : SparseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadInt(((long)(disi.Index())) << 2);
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNormsIterator3(Lucene.Codecs.Lucene90.IndexedDISI disi, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.slice = slice;
        }
    }

    private sealed class AnonymousSparseNormsIterator4 : SparseNormsIterator
    {
        public override long LongValue()
        {
            return slice.ReadLong(((long)(disi.Index())) << 3);
        }

        private readonly Lucene.Codecs.Lucene90.IndexedDISI disi;
        private readonly RandomAccessInput slice;
        public AnonymousSparseNormsIterator4(Lucene.Codecs.Lucene90.IndexedDISI disi, RandomAccessInput slice) : base(disi)
        {
            this.disi = disi;
            this.slice = slice;
        }
    }

    public override void Dispose()
    {
        data.Dispose();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        CodecUtil.ChecksumEntireFile(data, merge);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + norms.Size() + ")";
    }

    public object Clone()
    {
        throw new NotImplementedException();
    }
}