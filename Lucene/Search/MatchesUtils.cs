using System.Collections;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Contains static functions that aid the implementation of <see cref="IMatches"/> and <see cref="IMatchesIterator"/> interfaces.
/// </summary>
public sealed class MatchesUtils
{
    // static functions only
    private MatchesUtils()
    {
    }

    /// <summary>
    /// Indicates a match with no term positions, for example on a Point or DocValues field, or a field
    /// indexed as docs and freqs only
    /// </summary>
    public static readonly IMatches MATCH_WITH_NO_TERMS = new AnonymousMatches();
    private sealed class AnonymousMatches : IMatches
    {
        public IMatchesIterator GetMatches(string field)
        {
            return null;
        }

        public ICollection<IMatches> GetSubMatches()
        {
            return Collections.EmptyList<IMatches>();
        }

        public IEnumerator<string> GetEnumerator()
        {
            return Collections.EmptyIterator<string>();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// Amalgamate a collection of <see cref="IMatches"/> into a single object
    /// </summary>
    public static IMatches FromSubMatches(IList<IMatches> subMatches)
    {
        if (subMatches == null || subMatches.IsEmpty())
        {
            return null;
        }

        IList<IMatches> sm = subMatches.Stream().Filter((m) => m != MATCH_WITH_NO_TERMS).ToList();
        if (sm.IsEmpty())
        {
            return MATCH_WITH_NO_TERMS;
        }

        if (sm.Count == 1)
        {
            return sm[0];
        }

        return new AnonymousMatches1(sm, subMatches);
    }

    private sealed class AnonymousMatches1 : IMatches
    {
        public IMatchesIterator GetMatches(string field)
        {
            IList<IMatchesIterator> subIterators = new List<IMatchesIterator>(sm.Count);
            foreach (IMatches m in sm)
            {
                IMatchesIterator it = m.GetMatches(field);
                if (it != null)
                {
                    subIterators.Add(it);
                }
            }

            return DisjunctionMatchesIterator.FromSubIterators(subIterators);
        }

        public IEnumerator<string> GetEnumerator()
        {
            // for each sub-match, iterate its fields (it's an Iterable of the fields), and return the
            // distinct set
            return sm.Stream().FlatMap((m) => StreamSupport.Stream(m.Spliterator(), false)).Distinct().GetEnumerator();
        }

        public ICollection<IMatches> GetSubMatches()
        {
            return subMatches;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly IList<IMatches> sm;
        private readonly IList<IMatches> subMatches;
        public AnonymousMatches1(IList<IMatches> sm, IList<IMatches> subMatches)
        {
            this.sm = sm;
            this.subMatches = subMatches;
        }
    }

    /// <summary>
    /// Create a Matches for a single field
    /// </summary>
    public static IMatches ForField(string field, IOSupplier<IMatchesIterator> mis)
    {
        IMatchesIterator mi = mis();
        if (mi == null)
        {
            return null;
        }

        return new AnonymousMatches2(field, mis, mi);
    }

    private sealed class AnonymousMatches2 : IMatches
    {
        internal bool cached = true;
        public IMatchesIterator GetMatches(string f)
        {
            if (Objects.Equals(field, f) == false)
            {
                return null;
            }

            if (cached == false)
            {
                return mis();
            }

            cached = false;
            return mi;
        }

        public IEnumerator<string> GetEnumerator()
        {
            return Collections.Singleton(field).GetEnumerator();
        }

        public ICollection<IMatches> GetSubMatches()
        {
            return Collections.EmptyList<IMatches>();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly string field;
        private readonly IOSupplier<IMatchesIterator> mis;
        private readonly IMatchesIterator mi;
        public AnonymousMatches2(string field, IOSupplier<IMatchesIterator> mis, IMatchesIterator mi)
        {
            this.field = field;
            this.mis = mis;
            this.mi = mi;
        }
    }

    /// <summary>
    /// Create a MatchesIterator that iterates in order over all matches in a set of subiterators
    /// </summary>
    public static IMatchesIterator Disjunction(IList<IMatchesIterator> subMatches)
    {
        return DisjunctionMatchesIterator.FromSubIterators(subMatches);
    }

    /// <summary>
    /// <para>
    /// Create a MatchesIterator that is a disjunction over a list of terms extracted from a <see cref="IBytesRefIterator"/>.
    /// </para>
    /// <para>
    /// Only terms that have at least one match in the given document will be included
    /// </para>
    /// </summary>
    public static IMatchesIterator Disjunction(LeafReaderContext context, int doc, Query query, string field, IBytesRefIterator terms)
    {
        return DisjunctionMatchesIterator.FromTermsEnum(context, doc, query, field, terms);
    }
}
