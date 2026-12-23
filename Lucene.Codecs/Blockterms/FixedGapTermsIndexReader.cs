using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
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

namespace Lucene.Codecs.Blockterms;
public class FixedGapTermsIndexReader : TermsIndexReaderBase
{
    // NOTE: long is overkill here, but we use this in a
    // number of places to multiply out the actual ord, and we
    // will overflow int during those multiplies.  So to avoid
    // having to upgrade each multiple to long in multiple
    // places (error-prone), we use long here:
    private readonly long indexInterval;
    private readonly int packedIntsVersion;
    private readonly int blocksize;
    private static readonly int PAGED_BYTES_BITS = 15;
    // all fields share this single logical byte[]
    private readonly PagedBytes.Reader termBytesReader;
    internal readonly Dictionary<string, FieldIndexData> fields = new Dictionary<string, FieldIndexData>();
    public FixedGapTermsIndexReader(SegmentReadState state)
    {
        PagedBytes termBytes = new PagedBytes(PAGED_BYTES_BITS);
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, FixedGapTermsIndexWriter.TERMS_INDEX_EXTENSION);
        try
        {
            using (IndexInput @in = state.directory.OpenInput(fileName, state.context))
            {
                CodecUtil.CheckIndexHeader(@in, FixedGapTermsIndexWriter.CODEC_NAME, FixedGapTermsIndexWriter.VERSION_CURRENT, FixedGapTermsIndexWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                CodecUtil.ChecksumEntireFile(@in);
                indexInterval = @in.ReadVInt();
                if (indexInterval < 1)
                {
                    throw new Lucene.Index.CorruptIndexException("invalid indexInterval: " + indexInterval, @in);
                }

                packedIntsVersion = @in.ReadVInt();
                blocksize = @in.ReadVInt();
                SeekDir(@in);
                // Read directory
                int numFields = @in.ReadVInt();
                if (numFields < 0)
                {
                    throw new Lucene.Index.CorruptIndexException("invalid numFields: " + numFields, @in);
                }

                // System.out.println("FGR: init seg=" + segment + " div=" + indexDivisor + " nF=" +
                // numFields);
                for (int i = 0; i < numFields; i++)
                {
                    int field = @in.ReadVInt();
                    long numIndexTerms = @in.ReadVInt(); // TODO: change this to a vLong if we fix writer to support > 2B index
                    // terms
                    if (numIndexTerms < 0)
                    {
                        throw new Lucene.Index.CorruptIndexException("invalid numIndexTerms: " + numIndexTerms, @in);
                    }

                    long termsStart = @in.ReadVLong();
                    long indexStart = @in.ReadVLong();
                    long packedIndexStart = @in.ReadVLong();
                    long packedOffsetsStart = @in.ReadVLong();
                    if (packedIndexStart < indexStart)
                    {
                        throw new Lucene.Index.CorruptIndexException("invalid packedIndexStart: " + packedIndexStart + " indexStart: " + indexStart + " numIndexTerms: " + numIndexTerms, @in);
                    }

                    FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                    FieldIndexData previous = fields.Put(fieldInfo.name, new FieldIndexData(@in, termBytes, indexStart, termsStart, packedIndexStart, packedOffsetsStart, numIndexTerms, this));
                    if (previous != null)
                    {
                        throw new Lucene.Index.CorruptIndexException("duplicate field: " + fieldInfo.name, @in);
                    }
                }
            }
        }
        finally
        {
            termBytesReader = termBytes.Freeze(true);
        }
    }

    private class IndexEnum : FieldIndexEnum
    {
        private readonly FieldIndexData fieldIndex;
        private readonly BytesRef term = new BytesRef();
        private long ord;
        public IndexEnum(FieldIndexData fieldIndex, FixedGapTermsIndexReader pclass)
        {
            this.pclass = pclass;
            this.fieldIndex = fieldIndex;
        }

        public override BytesRef Term()
        {
            return term;
        }

        public override long Seek(BytesRef target)
        {
            // binary search
            long lo = 0;
            long hi = fieldIndex.numIndexTerms - 1;
            while (hi >= lo)
            {
                long mid = (lo + hi) >>> 1;
                long offset = fieldIndex.termOffsets[mid];
                int length = (int)((fieldIndex.termOffsets[1 + mid] - offset));
                this.pclass.termBytesReader.FillSlice(term, fieldIndex.termBytesStart + offset, length);
                int delta = target.CompareTo(term);
                if (delta < 0)
                {
                    hi = mid - 1;
                }
                else if (delta > 0)
                {
                    lo = mid + 1;
                }
                else
                {
                    if (Asserts.Enabled && !(mid >= 0))
                        throw new InvalidOperationException("mid>=0");
                    ord = mid * this.pclass.indexInterval;
                    return fieldIndex.termsStart + fieldIndex.termsDictOffsets[mid];
                }
            }

            if (hi < 0)
            {
                if (Asserts.Enabled && !(hi == -1))
                    throw new InvalidOperationException("hi==-1");
                hi = 0;
            }
            {
                long offset = fieldIndex.termOffsets[hi];
                int length = (int)((fieldIndex.termOffsets[1 + hi] - offset));
                this.pclass.termBytesReader.FillSlice(term, fieldIndex.termBytesStart + offset, length);
                ord = hi * this.pclass.indexInterval;
                return fieldIndex.termsStart + fieldIndex.termsDictOffsets[hi];
            }
        }

        public override long Next()
        {
            long idx = 1 + (ord / this.pclass.indexInterval);
            if (idx >= fieldIndex.numIndexTerms)
            {
                return -1;
            }

            ord += this.pclass.indexInterval;
            long offset = fieldIndex.termOffsets[idx];
            int length = (int)((fieldIndex.termOffsets[1 + idx] - offset));
            this.pclass.termBytesReader.FillSlice(term, fieldIndex.termBytesStart + offset, length);
            return fieldIndex.termsStart + fieldIndex.termsDictOffsets[idx];
        }

        public override long Ord()
        {
            return ord;
        }

        public override long Seek(long ord)
        {
            long idx = ord / this.pclass.indexInterval;
            // caller must ensure ord is in bounds
            if (Asserts.Enabled && !(idx < fieldIndex.numIndexTerms))
                throw new InvalidOperationException("idx<fieldIndex.numIndexTerms");
            long offset = fieldIndex.termOffsets[idx];
            int length = (int)((fieldIndex.termOffsets[1 + idx] - offset));
            this.pclass.termBytesReader.FillSlice(term, fieldIndex.termBytesStart + offset, length);
            this.ord = idx * this.pclass.indexInterval;
            return fieldIndex.termsStart + fieldIndex.termsDictOffsets[idx];
        }

        private readonly FixedGapTermsIndexReader pclass;
    }

    public override bool SupportsOrd()
    {
        return true;
    }

    internal sealed class FieldIndexData : Accountable
    {
        // where this field's terms begin in the packed byte[]
        // data
        internal readonly long termBytesStart;
        // offset into index termBytes
        internal readonly MonotonicBlockPackedReader termOffsets;
        // index pointers into main terms dict
        internal readonly MonotonicBlockPackedReader termsDictOffsets;
        internal readonly long numIndexTerms;
        internal readonly long termsStart;
        public FieldIndexData(IndexInput @in, PagedBytes termBytes, long indexStart, long termsStart, long packedIndexStart, long packedOffsetsStart, long numIndexTerms, FixedGapTermsIndexReader pclass)
        {
            this.pclass = pclass;
            this.termsStart = termsStart;
            termBytesStart = termBytes.GetPointer();
            IndexInput clone = @in.Clone();
            clone.Seek(indexStart);
            this.numIndexTerms = numIndexTerms;
            if (Asserts.Enabled && !(this.numIndexTerms > 0))
                throw new InvalidOperationException("numIndexTerms=" + numIndexTerms);
            using (clone)
            {
                long numTermBytes = packedIndexStart - indexStart;
                termBytes.Copy(clone, numTermBytes);
                // records offsets into main terms dict file
                termsDictOffsets = MonotonicBlockPackedReader.Of(clone, this.pclass.packedIntsVersion, this.pclass.blocksize, numIndexTerms);
                // records offsets into byte[] term data
                termOffsets = MonotonicBlockPackedReader.Of(clone, this.pclass.packedIntsVersion, this.pclass.blocksize, 1 + numIndexTerms);
            }
        }

        public long RamBytesUsed()
        {
            return ((termOffsets != null) ? termOffsets.RamBytesUsed() : 0) + ((termsDictOffsets != null) ? termsDictOffsets.RamBytesUsed() : 0);
        }

        public ICollection<Accountable> GetChildResources()
        {
            List<Accountable> resources = new List<Accountable>();
            if (termOffsets != null)
            {
                resources.Add(Accountables.NamedAccountable("term lengths", termOffsets));
            }

            if (termsDictOffsets != null)
            {
                resources.Add(Accountables.NamedAccountable("offsets", termsDictOffsets));
            }

            return Collections.UnmodifiableList<Accountable>(resources);
        }

        public override string ToString()
        {
            return "FixedGapTermIndex(indexterms=" + numIndexTerms + ")";
        }

        private readonly FixedGapTermsIndexReader pclass;
    }

    public override FieldIndexEnum GetFieldEnum(FieldInfo fieldInfo)
    {
        return new IndexEnum(fields[fieldInfo.name], this);
    }

    public override void Dispose()
    {
    }

    private void SeekDir(IndexInput input)
    {
        input.Seek(input.Length() - CodecUtil.FooterLength() - 8);
        long dirOffset = input.ReadLong();
        input.Seek(dirOffset);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ",interval=" + indexInterval + ")";
    }
}