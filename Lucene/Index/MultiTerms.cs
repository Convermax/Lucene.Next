using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Index;

/// <summary>
/// Exposes flex API, merged from flex API of sub-segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class MultiTerms : Terms
{
    private readonly Terms[] subs;
    private readonly ReaderSlice[] subSlices;
    private readonly bool hasFreqs;
    private readonly bool hasOffsets;
    private readonly bool hasPositions;
    private readonly bool hasPayloads;
    /// <summary>
    /// Sole constructor. Use <see cref="GetTerms(IndexReader, string)"/> instead if possible.
    /// </summary>
    /// <param name="subs">The <see cref="Terms"/> instances of all sub-readers.</param>
    /// <param name="subSlices">A parallel array (matching <c>subs</c>) describing the sub-reader slices.</param>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public MultiTerms(Terms[] subs, ReaderSlice[] subSlices)
    {
        // TODO make private?
        this.subs = subs;
        this.subSlices = subSlices;
        if (Asserts.Enabled && !(subs.Length > 0))
            throw new InvalidOperationException("inefficient: don't use MultiTerms over one sub");
        bool _hasFreqs = true;
        bool _hasOffsets = true;
        bool _hasPositions = true;
        bool _hasPayloads = false;
        for (int i = 0; i < subs.Length; i++)
        {
            _hasFreqs &= subs[i].HasFreqs;
            _hasOffsets &= subs[i].HasOffsets;
            _hasPositions &= subs[i].HasPositions;
            _hasPayloads |= subs[i].HasPayloads;
        }

        hasFreqs = _hasFreqs;
        hasOffsets = _hasOffsets;
        hasPositions = _hasPositions;
        hasPayloads = hasPositions && _hasPayloads; // if all subs have pos, and at least one has payloads.
    }

    /// <summary>
    /// This method may return null if the field does not exist or if it has no terms.
    /// </summary>
    public static Terms GetTerms(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        if (leaves.Count == 1)
        {
            return leaves[0].Reader.GetTerms(field);
        }

        IList<Terms> termsPerLeaf = new List<Terms>(leaves.Count);
        IList<ReaderSlice> slicePerLeaf = new List<ReaderSlice>(leaves.Count);
        for (int leafIdx = 0; leafIdx < leaves.Count; leafIdx++)
        {
            LeafReaderContext ctx = leaves[leafIdx];
            Terms subTerms = ctx.Reader.GetTerms(field);
            if (subTerms != null)
            {
                termsPerLeaf.Add(subTerms);
                slicePerLeaf.Add(new ReaderSlice(ctx.DocBase, r.MaxDoc, leafIdx));
            }
        }

        if (termsPerLeaf.Count == 0)
        {
            return null;
        }
        else
        {
            return new MultiTerms(termsPerLeaf.ToArray(), slicePerLeaf.ToArray());
        }
    }

    /// <summary>
    /// Returns <see cref="PostingsEnum"/> for the specified field and term. This will return null if the
    /// field or term does not exist or positions were not indexed.
    /// </summary>
    /// <seealso cref="GetTermPostingsEnum(IndexReader, string, BytesRef, int)"/>
    public static PostingsEnum GetTermPostingsEnum(IndexReader r, string field, BytesRef term)
    {
        return GetTermPostingsEnum(r, field, term, PostingsEnum.All);
    }

    /// <summary>
    /// Returns <see cref="PostingsEnum"/> for the specified field and term, with control over whether freqs,
    /// positions, offsets or payloads are required. Some codecs may be able to optimize their
    /// implementation when offsets and/or payloads are not required. This will return null if the
    /// field or term does not exist. See <see cref="TermsEnum.GetPostings(PostingsEnum, int)"/>.
    /// </summary>
    public static PostingsEnum GetTermPostingsEnum(IndexReader r, string field, BytesRef term, int flags)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        if (Asserts.Enabled && !(term != null))
            throw new InvalidOperationException("term!=null");
        Terms terms = GetTerms(r, field);
        if (terms != null)
        {
            TermsEnum termsEnum = terms.GetIterator();
            if (termsEnum.SeekExact(term))
            {
                return termsEnum.GetPostings(null, flags);
            }
        }

        return null;
    }

    /// <summary>
    /// Expert: returns the Terms being merged.
    /// </summary>
    public Terms[] SubTerms => subs;

    /// <summary>
    /// Expert: returns pointers to the sub-readers corresponding to the Terms being merged.
    /// </summary>
    public ReaderSlice[] SubSlices => subSlices;

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        return Intersect(compiled, startTerm, null);
    }

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
    {
        IList<TermsEnumIndex> termsEnums = new List<TermsEnumIndex>();
        for (int i = 0; i < subs.Length; i++)
        {
            TermsEnum termsEnum = subs[i].Intersect(compiled, startTerm, queryTimeout);
            if (termsEnum != null)
            {
                termsEnums.Add(new TermsEnumIndex(termsEnum, i));
            }
        }

        if (termsEnums.Count > 0)
        {
            return new MultiTermsEnum(subSlices).Reset(termsEnums.ToArray());
        }
        else
        {
            return TermsEnum.Empty;
        }
    }

    public override BytesRef Min
    {
        get
        {
            BytesRef minTerm = null;
            foreach (Terms terms in subs)
            {
                BytesRef term = terms.Min;
                if (minTerm == null || term.CompareTo(minTerm) < 0)
                {
                    minTerm = term;
                }
            }

            return minTerm;
        }
    }

    public override BytesRef Max
    {
        get
        {
            BytesRef maxTerm = null;
            foreach (Terms terms in subs)
            {
                BytesRef term = terms.Max;
                if (maxTerm == null || term.CompareTo(maxTerm) > 0)
                {
                    maxTerm = term;
                }
            }

            return maxTerm;
        }
    }

    public override TermsEnum GetIterator()
    {
        IList<TermsEnumIndex> termsEnums = new List<TermsEnumIndex>();
        for (int i = 0; i < subs.Length; i++)
        {
            TermsEnum termsEnum = subs[i].GetIterator();
            if (termsEnum != null)
            {
                termsEnums.Add(new TermsEnumIndex(termsEnum, i));
            }
        }

        if (termsEnums.Count > 0)
        {
            return new MultiTermsEnum(subSlices).Reset(termsEnums.ToArray());
        }
        else
        {
            return TermsEnum.Empty;
        }
    }

    public override long Count => -1;

    public override long SumTotalTermFreq
    {
        get
        {
            long sum = 0;
            foreach (Terms terms in subs)
            {
                long v = terms.SumTotalTermFreq;
                if (Asserts.Enabled && !(v != -1))
                    throw new InvalidOperationException("v!=-1");
                sum += v;
            }

            return sum;
        }
    }

    public override long SumDocFreq
    {
        get
        {
            long sum = 0;
            foreach (Terms terms in subs)
            {
                long v = terms.SumDocFreq;
                if (Asserts.Enabled && !(v != -1))
                    throw new InvalidOperationException("v!=-1");
                sum += v;
            }

            return sum;
        }
    }

    public override int DocCount
    {
        get
        {
            int sum = 0;
            foreach (Terms terms in subs)
            {
                int v = terms.DocCount;
                if (Asserts.Enabled && !(v != -1))
                    throw new InvalidOperationException("v!=-1");
                sum += v;
            }

            return sum;
        }
    }

    public override bool HasFreqs => hasFreqs;

    public override bool HasOffsets => hasOffsets;

    public override bool HasPositions => hasPositions;

    public override bool HasPayloads => hasPayloads;
}
