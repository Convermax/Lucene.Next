using Lucene.Codecs;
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

namespace Lucene.Index;
/// <summary>
/// Exposes only documents in {@code [start, end)} of the wrapped reader, by treating everything
/// outside that range as deleted. Used by {@link IndexWriter} to build one output of a partitioned
/// merge (see {@link MergePolicy.OneMerge#getDocRangePartitions(java.util.List)}).
///
/// <p>Documents outside the range map to {@code -1} in the resulting {@link MergeState.DocMap},
/// which is what lets the existing delete carry-over logic route each concurrently-arriving delete
/// to exactly the one output that owns the document, with no additional bookkeeping.
/// </summary>
internal sealed class DocRangeCodecReader : FilterCodecReader
{
    private readonly Bits liveDocs;
    private readonly int numDocs;
    private readonly int start;
    private readonly int end;

    internal DocRangeCodecReader(CodecReader @in, int start, int end) : base(@in)
    {
        this.start = start;
        this.end = end;
        if (Asserts.Enabled && !(start >= 0 && end <= @in.MaxDoc() && start <= end))
            throw new InvalidOperationException("bad range [" + start + "," + end + ") maxDoc=" + @in.MaxDoc());
        // An output can legitimately own no document in this reader: a key missing here makes two cuts
        // land on the same offset.
        Bits existing = @in.GetLiveDocs();
        this.liveDocs = new RangeLiveDocs(existing, start, end, @in.MaxDoc());
        if (existing == null)
        {
            this.numDocs = end - start;
        }
        else
        {
            int live = 0;
            for (int doc = start; doc < end; doc++)
            {
                if (existing.Get(doc))
                {
                    live++;
                }
            }

            this.numDocs = live;
        }
    }

    /// <summary>
    /// The documents of one output: those of the wrapped reader, restricted to {@code [start, end)}.
    ///
    /// <p>A view rather than a copy. A partitioned merge builds one of these for every input of every
    /// output, and the ranges of one input partition its documents, so materialising a bit per
    /// document would cost the whole segment's worth of bits once per output.
    /// </summary>
    internal sealed class RangeLiveDocs : Bits
    {
        private readonly Bits liveDocs;
        private readonly int start;
        private readonly int end;
        private readonly int maxDoc;

        internal RangeLiveDocs(Bits liveDocs, int start, int end, int maxDoc)
        {
            this.liveDocs = liveDocs;
            this.start = start;
            this.end = end;
            this.maxDoc = maxDoc;
        }

        public bool Get(int index)
        {
            return index >= start && index < end && (liveDocs == null || liveDocs.Get(index));
        }

        public int Length()
        {
            return maxDoc;
        }

        public void ApplyMask(FixedBitSet bitSet, int offset)
        {
            // Clear what the range excludes, then let the reader's own deletions clear the rest. Both
            // ends are clamped into the window, so a window entirely outside the range clears fully.
            int length = bitSet.Length();
            int from = Math.Max(0, Math.Min(length, start - offset));
            if (from > 0)
            {
                bitSet.Clear(0, from);
            }

            int to = Math.Max(0, Math.Min(length, end - offset));
            if (to < length)
            {
                bitSet.Clear(to, length);
            }

            if (liveDocs != null)
            {
                liveDocs.ApplyMask(bitSet, offset);
            }
        }
    }

    /// <summary>
    /// Postings are read through the terms dictionary, which a merge walks in term order and cannot
    /// seek by document, so an output owning no document here would read the whole dictionary to
    /// discard all of it. A null producer is what a reader with no postings looks like, and the merge
    /// already skips those.
    /// </summary>
    public override FieldsProducer GetPostingsReader()
    {
        return start == end ? null : @in.GetPostingsReader();
    }

    /// <summary>
    /// Points are traversed in value order, so the same applies.
    /// </summary>
    public override PointsReader GetPointsReader()
    {
        return start == end ? null : @in.GetPointsReader();
    }

    public override Bits GetLiveDocs()
    {
        return liveDocs;
    }

    public override int NumDocs()
    {
        return numDocs;
    }

    /// <summary>
    /// Doc values restricted to the range rather than merely masked.
    ///
    /// <p>Masking is enough for correctness but not for cost: a merge reads a field's values with
    /// {@link DocValuesIterator#nextDoc()} and discards whatever the document map sends to {@code -1},
    /// having already decoded it. Each output of a partitioned merge would therefore read every
    /// document's values to keep its own share, and k outputs would read the segment k times. Seeking
    /// to the range instead makes the outputs together read it once.
    /// </summary>
    public override DocValuesProducer GetDocValuesReader()
    {
        DocValuesProducer values = @in.GetDocValuesReader();
        if (values == null)
        {
            return null;
        }

        return new DocRangeDocValuesProducer(values, start, end);
    }

    /// <summary>
    /// Norms restricted to the range, for the same reason as the doc values above.
    /// </summary>
    public override NormsProducer GetNormsReader()
    {
        NormsProducer norms = @in.GetNormsReader();
        if (norms == null)
        {
            return null;
        }

        return new DocRangeNormsProducer(norms, start, end);
    }

    /// <summary>
    /// Vector values restricted to the range, for the same reason as the doc values above.
    /// </summary>
    public override KnnVectorsReader GetVectorReader()
    {
        KnnVectorsReader vectors = @in.GetVectorReader();
        if (vectors == null)
        {
            return null;
        }

        return new DocRangeKnnVectorsReader(vectors, start, end);
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return null;
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return null;
    }
}
