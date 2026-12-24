using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function;

/// <summary>
/// Class exposing static helper methods for generating DoubleValuesSource instances over some
/// IndexReader statistics
/// </summary>
public sealed class IndexReaderFunctions
{
    // non-instantiable class
    private IndexReaderFunctions()
    {
    }

    /// <summary>
    /// Creates a constant value source returning the docFreq of a given term
    /// </summary>
    /// <remarks>See <c>IndexReader.DocFreq(Term)</c></remarks>
    public static DoubleValuesSource DocFreq(Term term)
    {
        return new IndexReaderDoubleValuesSource((r) => (double)r.DocFreq(term), "docFreq(" + term.ToString() + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the index's maxDoc
    /// </summary>
    /// <remarks>See <c>IndexReader.MaxDoc()</c></remarks>
    public static DoubleValuesSource MaxDoc()
    {
        return new IndexReaderDoubleValuesSource(v => v.MaxDoc(), "maxDoc()");
    }

    /// <summary>
    /// Creates a constant value source returning the index's numDocs
    /// </summary>
    /// <remarks>See <c>IndexReader.NumDocs()</c></remarks>
    public static DoubleValuesSource NumDocs()
    {
        return new IndexReaderDoubleValuesSource(v => v.NumDocs(), "numDocs()");
    }

    /// <summary>
    /// Creates a constant value source returning the number of deleted docs in the index
    /// </summary>
    /// <remarks>See <c>IndexReader.NumDeletedDocs()</c></remarks>
    public static DoubleValuesSource NumDeletedDocs()
    {
        return new IndexReaderDoubleValuesSource(v => v.NumDeletedDocs(), "numDeletedDocs()");
    }

    /// <summary>
    /// Creates a constant value source returning the sumTotalTermFreq for a field
    /// </summary>
    /// <remarks>See <c>IndexReader.GetSumTotalTermFreq(string)</c></remarks>
    public static LongValuesSource SumTotalTermFreq(string field)
    {
        return new SumTotalTermFreqValuesSource(field);
    }

    private class SumTotalTermFreqValuesSource : LongValuesSource
    {
        private readonly string field;
        internal SumTotalTermFreqValuesSource(string field)
        {
            this.field = field;
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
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
            SumTotalTermFreqValuesSource that = (SumTotalTermFreqValuesSource)o;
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
        internal NoCacheConstantLongValuesSource(long value, LongValuesSource parent)
        {
            this.value = value;
            this.parent = parent;
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousLongValues(this);
        }

        private sealed class AnonymousLongValues : LongValues
        {
            public override long LongValue()
            {
                return this.pclass.value;
            }

            public override bool AdvanceExact(int doc)
            {
                return true;
            }

            private readonly NoCacheConstantLongValuesSource pclass;
            public AnonymousLongValues(NoCacheConstantLongValuesSource pclass)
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
            if (!(o is NoCacheConstantLongValuesSource that))
                return false;
            return value == that.value && Objects.Equals(parent, that.parent);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(value.GetHashCode(), parent?.GetHashCode() ?? 0);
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
    /// <remarks>See <c>PostingsEnum.Freq()</c></remarks>
    public static DoubleValuesSource TermFreq(Term term)
    {
        return new TermFreqDoubleValuesSource(term);
    }

    private class TermFreqDoubleValuesSource : DoubleValuesSource
    {
        private readonly Term term;
        internal TermFreqDoubleValuesSource(Term term)
        {
            this.term = term;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Terms terms = Terms.GetTerms(ctx.Reader(), term.Field());
            TermsEnum te = terms.GetEnumerator();
            if (te.SeekExact(term.Bytes()) == false)
            {
                return DoubleValues.EMPTY;
            }

            PostingsEnum pe = te.Postings(null);
            if (Asserts.Enabled && !(pe != null))
                throw new InvalidOperationException("pe!=null");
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
            TermFreqDoubleValuesSource that = (TermFreqDoubleValuesSource)o;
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
    /// <remarks>See <c>IndexReader.TotalTermFreq(Term)</c></remarks>
    public static DoubleValuesSource TotalTermFreq(Term term)
    {
        return new IndexReaderDoubleValuesSource((r) => r.TotalTermFreq(term), "totalTermFreq(" + term.ToString() + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the sumDocFreq for a given field
    /// </summary>
    /// <remarks>See <c>IndexReader.GetSumDocFreq(string)</c></remarks>
    public static DoubleValuesSource SumDocFreq(string field)
    {
        return new IndexReaderDoubleValuesSource((r) => r.GetSumDocFreq(field), "sumDocFreq(" + field + ")");
    }

    /// <summary>
    /// Creates a constant value source returning the docCount for a given field
    /// </summary>
    /// <remarks>See <c>IndexReader.GetDocCount(string)</c></remarks>
    public static DoubleValuesSource DocCount(string field)
    {
        return new IndexReaderDoubleValuesSource((r) => r.GetDocCount(field), "docCount(" + field + ")");
    }

    internal delegate double ReaderFunction(IndexReader reader);

    private class IndexReaderDoubleValuesSource : DoubleValuesSource
    {
        private readonly ReaderFunction func;
        private readonly string description;
        internal IndexReaderDoubleValuesSource(ReaderFunction func, string description)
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
            return new NoCacheConstantDoubleValuesSource(func(searcher.GetIndexReader()), this);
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
            IndexReaderDoubleValuesSource that = (IndexReaderDoubleValuesSource)o;
            return Objects.Equals(description, that.description) && Objects.Equals(func, that.func);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(description?.GetHashCode() ?? 0, func?.GetHashCode() ?? 0);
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
        internal NoCacheConstantDoubleValuesSource(double value, DoubleValuesSource parent)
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
            if (!(o is NoCacheConstantDoubleValuesSource that))
                return false;
            return DoubleUtils.Compare(that.value, value) == 0 && Objects.Equals(parent, that.parent);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(value.GetHashCode(), parent?.GetHashCode() ?? 0);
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
