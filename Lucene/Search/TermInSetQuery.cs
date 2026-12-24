using System.Text;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Specialization for a disjunction over many terms that, by default, behaves like a <see cref="ConstantScoreQuery"/> over a <see cref="BooleanQuery"/> containing only <c>Lucene.Search.BooleanClause.Occur.SHOULD</c> clauses.
/// </para>
/// <para>
/// For instance in the following example, both <c>q1</c> and <c>q2</c> would yield the same
/// scores:
/// </para>
/// <code>
/// Query q1 = new TermInSetQuery("field", new BytesRef("foo"), new BytesRef("bar"));
///
/// BooleanQuery bq = new BooleanQuery();
/// bq.add(new TermQuery(new Term("field", "foo")), Occur.SHOULD);
/// bq.add(new TermQuery(new Term("field", "bar")), Occur.SHOULD);
/// Query q2 = new ConstantScoreQuery(bq);
/// </code>
/// <para>
/// Unless a custom <see cref="Lucene.Search.MultiTermQuery.RewriteMethod"/> is provided, this query executes like a
/// regular disjunction where there are few terms. However, when there are many terms, instead of
/// merging iterators on the fly, it will populate a bit set with matching docs for the least-costly
/// terms and maintain a size-limited set of more costly iterators that are merged on the fly. For
/// more details, see <see cref="MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE"/>.
/// </para>
/// <para>
/// Users may also provide a custom <see cref="Lucene.Search.MultiTermQuery.RewriteMethod"/> to define different
/// execution behavior, such as relying on doc values (see: <see cref="MultiTermQuery.DOC_VALUES_REWRITE"/>), or if scores are required (see: <see cref="MultiTermQuery.SCORING_BOOLEAN_REWRITE"/>). See <see cref="MultiTermQuery"/> documentation for more
/// rewrite options.
/// </para>
/// <para>
/// NOTE: This query produces scores that are equal to its boost
/// </para>
/// </summary>
public class TermInSetQuery : MultiTermQuery, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermInSetQuery));
    private new readonly string field;
    private readonly PrefixCodedTerms termData;
    // cached hashcode of termData
    private readonly int termDataHashCode;
    public TermInSetQuery(string field, ICollection<BytesRef> terms) : this(field, PackTerms(field, terms))
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Search.TermInSetQuery"/> from the given collection of terms.
    /// </summary>
    public TermInSetQuery(MultiTermQuery.RewriteMethod rewriteMethod, string field, ICollection<BytesRef> terms) : base(field, rewriteMethod)
    {
        this.field = field;
        this.termData = PackTerms(field, terms);
        termDataHashCode = termData.GetHashCode();
    }

    /// <summary>
    /// Creates a new <see cref="IndexOrDocValuesQuery"/> combining two <see cref="Lucene.Search.TermInSetQuery"/> with the same
    /// terms allowing to pack them only once that's faster. Doc Values query always uses <see cref="MultiTermQuery.DOC_VALUES_REWRITE"/>.
    /// </summary>
    /// <param name="field">field name for indexed and doc values queries.</param>
    /// <param name="indexRewriteMethod">rewrite method used for indexed query.</param>
    /// <param name="terms">collection of <see cref="BytesRef"/>. Note: passing <see cref="SortedSet{T}"/> with default
    ///     comparator let to bypass terms sorting.</param>
    public static IndexOrDocValuesQuery NewIndexOrDocValuesQuery(MultiTermQuery.RewriteMethod indexRewriteMethod, string field, ICollection<BytesRef> terms)
    {
        PrefixCodedTerms packed = PackTerms(field, terms);
        Query indexQuery = new TermInSetQuery(indexRewriteMethod, field, packed);
        Query dvQuery = new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, field, packed);
        return new IndexOrDocValuesQuery(indexQuery, dvQuery);
    }

    private TermInSetQuery(string field, PrefixCodedTerms termData) : this(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, field, termData)
    {
    }

    private TermInSetQuery(MultiTermQuery.RewriteMethod rewrite, string field, PrefixCodedTerms termData) : base(field, rewrite)
    {
        this.field = field;
        this.termData = termData;
        termDataHashCode = termData.GetHashCode();
    }

    private static PrefixCodedTerms PackTerms(string field, ICollection<BytesRef> terms)
    {
        BytesRef[] sortedTerms = terms.ToArray();
        // already sorted if we are a SortedSet with natural order
        bool sorted = terms is SortedSet<BytesRef> && ((SortedSet<BytesRef>)terms).Comparer == null;
        if (sorted == false)
        {
            new AnonymousStringSorter(BytesRefComparator.NATURAL, sortedTerms).Sort(0, sortedTerms.Length);
        }

        PrefixCodedTerms.Builder builder = new PrefixCodedTerms.Builder();
        BytesRefBuilder previous = null;
        foreach (BytesRef term in sortedTerms)
        {
            if (previous == null)
            {
                previous = new BytesRefBuilder();
            }
            else if (previous.Get().Equals(term))
            {
                // deduplicate
                continue;
            }

            builder.Add(field, term);
            previous.CopyBytes(term);
        }

        return builder.Finish();
    }

    private sealed class AnonymousStringSorter : StringSorter
    {
        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            BytesRef term = sortedTerms[i];
            result.length = term.length;
            result.offset = term.offset;
            result.bytes = term.bytes;
        }

        protected override void Swap(int i, int j)
        {
            BytesRef b = sortedTerms[i];
            sortedTerms[i] = sortedTerms[j];
            sortedTerms[j] = b;
        }

        private readonly BytesRef[] sortedTerms;
        public AnonymousStringSorter(IComparer<BytesRef> cmp, BytesRef[] sortedTerms) : base(cmp)
        {
            this.sortedTerms = sortedTerms;
        }
    }

    public override long GetTermsCount()
    {
        return termData.Size();
    }

    /// <summary>
    /// Get an iterator over the encoded terms for query inspection.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual BytesRefIterator GetBytesRefIterator()
    {
        PrefixCodedTerms.TermIterator iterator = this.termData.GetEnumerator();
        return BytesRefIterator.Create(() => iterator.Next());
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field) == false)
        {
            return;
        }

        if (termData.Size() == 1)
        {
            visitor.ConsumeTerms(this, new Term(field, termData.GetEnumerator().Next()));
        }

        if (termData.Size() > 1)
        {
            visitor.ConsumeTermsMatching(this, field, this.AsByteRunAutomaton);
        }
    }

    // TODO: This is pretty heavy-weight. If we have TermInSetQuery directly extend AutomatonQuery
    // we won't have to do this (see GH#12176).
    private ByteRunAutomaton AsByteRunAutomaton()
    {
        try
        {
            Automaton a = Automata.MakeBinaryStringUnion(termData.GetEnumerator());
            return new ByteRunAutomaton(a, true);
        }
        catch (IOException e)
        {
            // Shouldn't happen since termData.iterator() provides an iterator implementation that
            // never throws:
            throw new IOException(nameof(IOException), e);
        }
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((TermInSetQuery)other);
    }

    private bool EqualsTo(TermInSetQuery other)
    {
        // no need to check 'field' explicitly since it is encoded in 'termData'
        // termData might be heavy to compare so check the hash code first
        return termDataHashCode == other.termDataHashCode && termData.Equals(other.termData);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + termDataHashCode;
    }

    public override string ToString(string defaultField)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append(field);
        builder.Append(":(");
        PrefixCodedTerms.TermIterator iterator = termData.GetEnumerator();
        bool first = true;
        for (BytesRef term = iterator.Next(); term != null; term = iterator.Next())
        {
            if (!first)
            {
                builder.Append(' ');
            }

            first = false;
            builder.Append(Term.ToString(term));
        }

        builder.Append(')');
        return builder.ToString();
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + termData.RamBytesUsed();
    }

    public virtual ICollection<Accountable> GetChildResources()
    {
        return Collections.EmptyList<Accountable>();
    }

    protected override TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
    {
        return new SetEnum(this, terms.GetEnumerator());
    }

    /// <summary>
    /// Like a baby <c>lucene.index.AutomatonTermsEnum</c>, ping-pong intersects the terms
    /// dict against our encoded query terms.
    /// </summary>
    private class SetEnum : FilteredTermsEnum
    {
        private readonly PrefixCodedTerms.TermIterator iterator;
        private BytesRef seekTerm;
        internal SetEnum(TermInSetQuery pclass, TermsEnum termsEnum) : base(termsEnum)
        {
            this.pclass = pclass;
            iterator = this.pclass.termData.GetEnumerator();
            seekTerm = iterator.Next();
        }

        protected override AcceptStatus Accept(BytesRef term)
        {
            // next() our iterator until it is >= the incoming term
            // if it matches exactly, it's a hit, otherwise it's a miss
            int cmp = 0;
            while (seekTerm != null && (cmp = seekTerm.CompareTo(term)) < 0)
            {
                seekTerm = iterator.Next();
            }

            if (seekTerm == null)
            {
                return AcceptStatus.END;
            }
            else if (cmp == 0)
            {
                return AcceptStatus.YES_AND_SEEK;
            }
            else
            {
                return AcceptStatus.NO_AND_SEEK;
            }
        }

        protected override BytesRef NextSeekTerm(BytesRef currentTerm)
        {
            // next() our iterator until it is > the currentTerm, must always make progress.
            if (currentTerm == null)
            {
                return seekTerm;
            }

            while (seekTerm != null && seekTerm.CompareTo(currentTerm) <= 0)
            {
                seekTerm = iterator.Next();
            }

            return seekTerm;
        }

        private readonly TermInSetQuery pclass;
    }
}
