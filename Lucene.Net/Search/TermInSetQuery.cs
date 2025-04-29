using Lucene.Index;
using static Lucene.Index.PrefixCodedTerms;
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
using Org.Apache.Lucene.Util;

namespace Lucene.Search;
public class TermInSetQuery : MultiTermQuery, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermInSetQuery));
    private readonly string field;
    private readonly PrefixCodedTerms termData;
    // cached hashcode of termData
    private readonly int termDataHashCode;
    public TermInSetQuery(string field, ICollection<BytesRef> terms) : this(field, PackTerms(field, terms))
    {
    }

    /// <summary>
    /// Creates a new {@link TermInSetQuery} from the given collection of terms.
    /// </summary>
    public TermInSetQuery(Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod, string field, ICollection<BytesRef> terms) : base(field, rewriteMethod)
    {
        this.field = field;
        this.termData = PackTerms(field, terms);
        termDataHashCode = termData.GetHashCode();
    }

    /// <summary>
    /// Creates a new {@link IndexOrDocValuesQuery} combining two {@link TermInSetQuery} with the same
    /// terms allowing to pack them only once that's faster. Doc Values query always uses {@link
    /// MultiTermQuery#DOC_VALUES_REWRITE}.
    /// </summary>
    /// <param name = "field">field name for indexed and doc values queries.</param>
    /// <param name = "indexRewriteMethod">rewrite method used for indexed query.</param>
    /// <param name = "terms">collection of {@link BytesRef}. Note: passing {@link SortedSet} with default
    ///     comparator let to bypass terms sorting.</param>
    public static IndexOrDocValuesQuery NewIndexOrDocValuesQuery(Lucene.Search.MultiTermQuery.RewriteMethod indexRewriteMethod, string field, Collection<BytesRef> terms)
    {
        PrefixCodedTerms packed = PackTerms(field, terms);
        Query indexQuery = new TermInSetQuery(indexRewriteMethod, field, packed);
        Query dvQuery = new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, field, packed);
        return new IndexOrDocValuesQuery(indexQuery, dvQuery);
    }

    private TermInSetQuery(string field, PrefixCodedTerms termData) : this(MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, field, termData)
    {
    }

    private TermInSetQuery(Lucene.Search.MultiTermQuery.RewriteMethod rewrite, string field, PrefixCodedTerms termData) : base(field, rewrite)
    {
        this.field = field;
        this.termData = termData;
        termDataHashCode = termData.GetHashCode();
    }

    private static PrefixCodedTerms PackTerms(string field, ICollection<BytesRef> terms)
    {
        BytesRef[] sortedTerms = terms.ToArray<BytesRef[]>();
        // already sorted if we are a SortedSet with natural order
        bool sorted = terms is SortedSet<BytesRef> && ((SortedSet<BytesRef>)(terms)).Comparer == null;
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

        private readonly System.Collections.Generic.IComparer<Lucene.Util.BytesRef> cmp;
        private readonly BytesRef[] sortedTerms;
        public AnonymousStringSorter(System.Collections.Generic.IComparer<Lucene.Util.BytesRef> cmp, BytesRef[] sortedTerms) : base(cmp)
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
    /// <remarks>@lucene.experimental</remarks>
    public virtual BytesRefIterator GetBytesRefIterator()
    {
        Lucene.Index.PrefixCodedTerms.TermIterator iterator = this.termData.GetEnumerator();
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
            Lucene.Util.Automaton.Automaton a = Automata.MakeBinaryStringUnion(termData.GetEnumerator());
            return new ByteRunAutomaton(a, true);
        }
        catch (System.IO.IOException e)
        {
            // Shouldn't happen since termData.iterator() provides an iterator implementation that
            // never throws:
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<TermInSetQuery>(other));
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
        Lucene.Index.PrefixCodedTerms.TermIterator iterator = termData.GetEnumerator();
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

    protected override Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
    {
        return new SetEnum(this, terms.GetEnumerator());
    }

    /// <summary>
    /// Like a baby {@link org.apache.lucene.index.AutomatonTermsEnum}, ping-pong intersects the terms
    /// dict against our encoded query terms.
    /// </summary>
    private class SetEnum : FilteredTermsEnum
    {
        private readonly Lucene.Index.PrefixCodedTerms.TermIterator iterator;
        private BytesRef seekTerm;
        internal SetEnum(TermInSetQuery pclass, Lucene.Index.TermsEnum termsEnum) : base(termsEnum)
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
