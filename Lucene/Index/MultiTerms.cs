using Lucene.Util;
using Lucene.Util.Automaton;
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
public sealed class MultiTerms : Terms
{
    private readonly Terms[] subs;
    private readonly ReaderSlice[] subSlices;
    private readonly bool hasFreqs;
    private readonly bool hasOffsets;
    private readonly bool hasPositions;
    private readonly bool hasPayloads;
    /// <summary>
    /// Sole constructor. Use {@link #getTerms(IndexReader, String)} instead if possible.
    /// </summary>
    /// <param name = "subs">The {@link Terms} instances of all sub-readers.</param>
    /// <param name = "subSlices">A parallel array (matching {@code subs}) describing the sub-reader slices.</param>
    /// <remarks>@lucene.internal</remarks>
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
            _hasFreqs &= subs[i].HasFreqs();
            _hasOffsets &= subs[i].HasOffsets();
            _hasPositions &= subs[i].HasPositions();
            _hasPayloads |= subs[i].HasPayloads();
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
        IList<LeafReaderContext> leaves = r.Leaves();
        if (leaves.Count == 1)
        {
            return leaves[0].Reader().Terms(field);
        }

        IList<Terms> termsPerLeaf = new List<Terms>(leaves.Count);
        IList<ReaderSlice> slicePerLeaf = new List<ReaderSlice>(leaves.Count);
        for (int leafIdx = 0; leafIdx < leaves.Count; leafIdx++)
        {
            LeafReaderContext ctx = leaves[leafIdx];
            Terms subTerms = ctx.Reader().Terms(field);
            if (subTerms != null)
            {
                termsPerLeaf.Add(subTerms);
                slicePerLeaf.Add(new ReaderSlice(ctx.docBase, r.MaxDoc(), leafIdx));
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
    /// Returns {@link PostingsEnum} for the specified field and term. This will return null if the
    /// field or term does not exist or positions were not indexed.
    /// </summary>
    /// <remarks>@see#getTermPostingsEnum(IndexReader, String, BytesRef, int)</remarks>
    public static PostingsEnum GetTermPostingsEnum(IndexReader r, string field, BytesRef term)
    {
        return GetTermPostingsEnum(r, field, term, PostingsEnum.ALL);
    }

    /// <summary>
    /// Returns {@link PostingsEnum} for the specified field and term, with control over whether freqs,
    /// positions, offsets or payloads are required. Some codecs may be able to optimize their
    /// implementation when offsets and/or payloads are not required. This will return null if the
    /// field or term does not exist. See {@link TermsEnum#postings(PostingsEnum,int)}.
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
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            if (termsEnum.SeekExact(term))
            {
                return termsEnum.Postings(null, flags);
            }
        }

        return null;
    }

    /// <summary>
    /// Expert: returns the Terms being merged.
    /// </summary>
    public Terms[] GetSubTerms()
    {
        return subs;
    }

    /// <summary>
    /// Expert: returns pointers to the sub-readers corresponding to the Terms being merged.
    /// </summary>
    public ReaderSlice[] GetSubSlices()
    {
        return subSlices;
    }

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        return Intersect(compiled, startTerm, null);
    }

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm, QueryTimeout queryTimeout)
    {
        IList<TermsEnumIndex> termsEnums = new List<TermsEnumIndex>();
        for (int i = 0; i < subs.Length; i++)
        {
            Lucene.Index.TermsEnum termsEnum = subs[i].Intersect(compiled, startTerm, queryTimeout);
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
            return TermsEnum.EMPTY;
        }
    }

    public override BytesRef GetMin()
    {
        BytesRef minTerm = null;
        foreach (Terms terms in subs)
        {
            BytesRef term = terms.GetMin();
            if (minTerm == null || term.CompareTo(minTerm) < 0)
            {
                minTerm = term;
            }
        }

        return minTerm;
    }

    public override BytesRef GetMax()
    {
        BytesRef maxTerm = null;
        foreach (Terms terms in subs)
        {
            BytesRef term = terms.GetMax();
            if (maxTerm == null || term.CompareTo(maxTerm) > 0)
            {
                maxTerm = term;
            }
        }

        return maxTerm;
    }

    public override Lucene.Index.TermsEnum GetEnumerator()
    {
        IList<TermsEnumIndex> termsEnums = new List<TermsEnumIndex>();
        for (int i = 0; i < subs.Length; i++)
        {
            Lucene.Index.TermsEnum termsEnum = subs[i].GetEnumerator();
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
            return TermsEnum.EMPTY;
        }
    }

    public override long Size()
    {
        return -1;
    }

    public override long GetSumTotalTermFreq()
    {
        long sum = 0;
        foreach (Terms terms in subs)
        {
            long v = terms.GetSumTotalTermFreq();
            if (Asserts.Enabled && !(v != -1))
                throw new InvalidOperationException("v!=-1");
            sum += v;
        }

        return sum;
    }

    public override long GetSumDocFreq()
    {
        long sum = 0;
        foreach (Terms terms in subs)
        {
            long v = terms.GetSumDocFreq();
            if (Asserts.Enabled && !(v != -1))
                throw new InvalidOperationException("v!=-1");
            sum += v;
        }

        return sum;
    }

    public override int GetDocCount()
    {
        int sum = 0;
        foreach (Terms terms in subs)
        {
            int v = terms.GetDocCount();
            if (Asserts.Enabled && !(v != -1))
                throw new InvalidOperationException("v!=-1");
            sum += v;
        }

        return sum;
    }

    public override bool HasFreqs()
    {
        return hasFreqs;
    }

    public override bool HasOffsets()
    {
        return hasOffsets;
    }

    public override bool HasPositions()
    {
        return hasPositions;
    }

    public override bool HasPayloads()
    {
        return hasPayloads;
    }
}