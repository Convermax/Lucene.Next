using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Function;
public sealed class IndexReaderFunctions
{
    // non-instantiable class
    private IndexReaderFunctions()
    {
    }

    /// <summary>
    /// Creates a constant value source returning the docFreq of a given term
    /// </summary>
    /// <remarks>@seeIndexReader#docFreq(Term)</remarks>
    public static DoubleValuesSource DocFreq(Term term)
    {
        return new IndexReaderDoubleValuesSource(((r) => (double)(r.DocFreq(term))), "docFreq(" + term.ToString() + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the index's maxDoc
    /// </summary>
    /// <remarks>@seeIndexReader#maxDoc()</remarks>
    public static DoubleValuesSource MaxDoc()
    {
        return new IndexReaderDoubleValuesSource(IndexReader.MaxDoc(), "maxDoc()");
    }

    /// <summary>
    /// Creates a constant value source returning the index's numDocs
    /// </summary>
    /// <remarks>@seeIndexReader#numDocs()</remarks>
    public static DoubleValuesSource NumDocs()
    {
        return new IndexReaderDoubleValuesSource(IndexReader.NumDocs(), "numDocs()");
    }

    /// <summary>
    /// Creates a constant value source returning the number of deleted docs in the index
    /// </summary>
    /// <remarks>@seeIndexReader#numDeletedDocs()</remarks>
    public static DoubleValuesSource NumDeletedDocs()
    {
        return new IndexReaderDoubleValuesSource(IndexReader.NumDeletedDocs(), "numDeletedDocs()");
    }

    /// <summary>
    /// Creates a constant value source returning the sumTotalTermFreq for a field
    /// </summary>
    /// <remarks>@seeIndexReader#getSumTotalTermFreq(String)</remarks>
    public static LongValuesSource SumTotalTermFreq(string field)
    {
        return new SumTotalTermFreqValuesSource(field);
    }

    private class SumTotalTermFreqValuesSource : LongValuesSource
    {
        private readonly string field;
        private SumTotalTermFreqValuesSource(string field)
        {
            this.field = field;
        }

        public override Lucene.Util.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            throw new NotSupportedException("IndexReaderFunction must be rewritten before use");
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SumTotalTermFreqValuesSource that = (SumTotalTermFreqValuesSource)(o);
            return Objects.Equals(field, that.field);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(field);
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return new NoCacheConstantLongValuesSource(searcher.GetIndexReader().GetSumTotalTermFreq(field), this);
        }

        public override string ToString()
        {
            return "sumTotalTermFreq(" + field + ")";
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    private class NoCacheConstantLongValuesSource : LongValuesSource
    {
        internal readonly long value;
        internal readonly LongValuesSource parent;
        private NoCacheConstantLongValuesSource(long value, LongValuesSource parent)
        {
            this.value = value;
            this.parent = parent;
        }

        public override Lucene.Util.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousLuceneUtilLongValues(this);
        }

        private sealed class AnonymousLuceneUtilLongValues : Lucene.Util.LongValues
        {
            public long LongValue()
            {
                return this.pclass.value;
            }

            public bool AdvanceExact(int doc)
            {
                return true;
            }

            public override long Get(long index)
            {
                throw new NotImplementedException();
            }

            private readonly NoCacheConstantLongValuesSource pclass;
            public AnonymousLuceneUtilLongValues(NoCacheConstantLongValuesSource pclass)
            {
                this.pclass = pclass;
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override LongValuesSource Rewrite(IndexSearcher reader)
        {
            return this;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (!(o is NoCacheConstantLongValuesSource))
                return false;
            NoCacheConstantLongValuesSource that = (NoCacheConstantLongValuesSource)(o);
            return value == that.value && Objects.Equals(parent, that.parent);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(value, parent);
        }

        public override string ToString()
        {
            return parent.ToString();
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    /// <summary>
    /// Creates a value source that returns the term freq of a given term for each document
    /// </summary>
    /// <remarks>@seePostingsEnum#freq()</remarks>
    public static DoubleValuesSource TermFreq(Term term)
    {
        return new TermFreqDoubleValuesSource(term);
    }

    private class TermFreqDoubleValuesSource : DoubleValuesSource
    {
        private readonly Term term;
        private TermFreqDoubleValuesSource(Term term)
        {
            this.term = term;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Terms terms = Terms.GetTerms(ctx.Reader(), term.Field());
            Lucene.Index.TermsEnum te = terms.GetEnumerator();
            if (te.SeekExact(term.Bytes()) == false)
            {
                return DoubleValues.EMPTY;
            }

            PostingsEnum pe = te.Postings(null);
            if (!(pe != null))
                Debug.Fail("pe!=null");
            return new AnonymousDoubleValues(pe);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return pe.Freq();
            }

            public override bool AdvanceExact(int doc)
            {
                if (pe.DocID() > doc)
                {
                    return false;
                }

                return pe.DocID() == doc || pe.Advance(doc) == doc;
            }

            private readonly PostingsEnum pe;
            public AnonymousDoubleValues(PostingsEnum pe)
            {
                this.pe = pe;
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        public override string ToString()
        {
            return "termFreq(" + term.ToString() + ")";
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            TermFreqDoubleValuesSource that = (TermFreqDoubleValuesSource)(o);
            return Objects.Equals(term, that.term);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(term);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }
    }

    /// <summary>
    /// Creates a constant value source returning the totalTermFreq for a given term
    /// </summary>
    /// <remarks>@seeIndexReader#totalTermFreq(Term)</remarks>
    public static DoubleValuesSource TotalTermFreq(Term term)
    {
        return new IndexReaderDoubleValuesSource(((r) => r.TotalTermFreq(term)), "totalTermFreq(" + term.ToString() + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the sumDocFreq for a given field
    /// </summary>
    /// <remarks>@seeIndexReader#getSumDocFreq(String)</remarks>
    public static DoubleValuesSource SumDocFreq(string field)
    {
        return new IndexReaderDoubleValuesSource(((r) => r.GetSumDocFreq(field)), "sumDocFreq(" + field + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the docCount for a given field
    /// </summary>
    /// <remarks>@seeIndexReader#getDocCount(String)</remarks>
    public static DoubleValuesSource DocCount(string field)
    {
        return new IndexReaderDoubleValuesSource(((r) => r.GetDocCount(field)), "docCount(" + field + ")");
    }

    private interface ReaderFunction
    {
        double Apply(IndexReader reader);
    }

    private class IndexReaderDoubleValuesSource : DoubleValuesSource
    {
        private readonly ReaderFunction func;
        private readonly string description;
        private IndexReaderDoubleValuesSource(ReaderFunction func, string description)
        {
            this.func = func;
            this.description = description;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            throw new NotSupportedException("IndexReaderFunction must be rewritten before use");
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return new NoCacheConstantDoubleValuesSource(func.Apply(searcher.GetIndexReader()), this);
        }

        public override string ToString()
        {
            return description;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            IndexReaderDoubleValuesSource that = (IndexReaderDoubleValuesSource)(o);
            return Objects.Equals(description, that.description) && Objects.Equals(func, that.func);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(description, func);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    private class NoCacheConstantDoubleValuesSource : DoubleValuesSource
    {
        internal readonly double value;
        internal readonly DoubleValuesSource parent;
        private NoCacheConstantDoubleValuesSource(double value, DoubleValuesSource parent)
        {
            this.value = value;
            this.parent = parent;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousDoubleValues1(this);
        }

        private sealed class AnonymousDoubleValues1 : DoubleValues
        {
            public override double DoubleValue()
            {
                return this.pclass.value;
            }

            public override bool AdvanceExact(int doc)
            {
                return true;
            }

            private readonly NoCacheConstantDoubleValuesSource pclass;
            public AnonymousDoubleValues1(NoCacheConstantDoubleValuesSource pclass)
            {
                this.pclass = pclass;
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher reader)
        {
            return this;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (!(o is NoCacheConstantDoubleValuesSource))
                return false;
            NoCacheConstantDoubleValuesSource that = (NoCacheConstantDoubleValuesSource)(o);
            return Double.Compare(that.value, value) == 0 && Objects.Equals(parent, that.parent);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(value, parent);
        }

        public override string ToString()
        {
            return parent.ToString();
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }
}