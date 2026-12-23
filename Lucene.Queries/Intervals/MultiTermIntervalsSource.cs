using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Intervals;
internal class MultiTermIntervalsSource : IntervalsSource
{
    private readonly CompiledAutomaton automaton;
    private readonly int maxExpansions;
    private readonly string pattern;
    internal MultiTermIntervalsSource(CompiledAutomaton automaton, int maxExpansions, string pattern)
    {
        this.automaton = automaton;
        if (maxExpansions > IndexSearcher.GetMaxClauseCount())
        {
            throw new ArgumentException("maxExpansions [" + maxExpansions + "] cannot be greater than BooleanQuery.getMaxClauseCount [" + IndexSearcher.GetMaxClauseCount() + "]");
        }

        this.maxExpansions = maxExpansions;
        this.pattern = pattern;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        Terms terms = ctx.Reader().Terms(field);
        if (terms == null)
        {
            return null;
        }

        IList<IntervalIterator> subSources = new List<IntervalIterator>();
        Lucene.Index.TermsEnum te = automaton.GetTermsEnum(terms);
        BytesRef term;
        int count = 0;
        while ((term = te.Next()) != null)
        {
            subSources.Add(TermIntervalsSource.Intervals(term, te));
            if (++count > maxExpansions)
            {
                throw TooManyTerms();
            }
        }

        if (subSources.Count == 0)
        {
            return null;
        }

        return new DisjunctionIntervalsSource.DisjunctionIntervalIterator(subSources);
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        Terms terms = ctx.Reader().Terms(field);
        if (terms == null)
        {
            return null;
        }

        IList<MatchesIterator> subMatches = new List<MatchesIterator>();
        Lucene.Index.TermsEnum te = automaton.GetTermsEnum(terms);
        int count = 0;
        while (te.Next() != null)
        {
            // count every expanded term, not just those present in the document, so that
            // the limit (and the work done here) is consistent with intervals()
            if (++count > maxExpansions)
            {
                throw TooManyTerms();
            }

            MatchesIterator submi = TermIntervalsSource.Matches(te, doc, field);
            if (submi != null)
            {
                subMatches.Add(submi);
            }
        }

        MatchesIterator mi = MatchesUtils.Disjunction(subMatches);
        if (mi == null)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(mi);
    }

    private sealed class AnonymousIntervalMatchesIterator : IntervalMatchesIterator
    {
        public int Gaps()
        {
            return 0;
        }

        public int Width()
        {
            return 1;
        }

        public bool Next()
        {
            return mi.Next();
        }

        public int StartPosition()
        {
            return mi.StartPosition();
        }

        public int EndPosition()
        {
            return mi.EndPosition();
        }

        public int StartOffset()
        {
            return mi.StartOffset();
        }

        public int EndOffset()
        {
            return mi.EndOffset();
        }

        public MatchesIterator GetSubMatches()
        {
            return mi.GetSubMatches();
        }

        public Query GetQuery()
        {
            return mi.GetQuery();
        }

        private readonly MatchesIterator mi;
        public AnonymousIntervalMatchesIterator(MatchesIterator mi)
        {
            this.mi = mi;
        }
    }

    private IndexSearcher.TooManyClauses TooManyTerms()
    {
        return new IndexSearcher.TooManyClauses("Automaton [" + pattern + "] expanded to too many terms (limit " + maxExpansions + ")");
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        automaton.Visit(visitor, new IntervalQuery(field, this), field);
    }

    public override int MinExtent()
    {
        return 1;
    }

    public override int MaxExtent()
    {
        return 1;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.SingletonList<IntervalsSource>(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        MultiTermIntervalsSource that = (MultiTermIntervalsSource)(o);
        return maxExpansions == that.maxExpansions && Objects.Equals(automaton, that.automaton) && Objects.Equals(pattern, that.pattern);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(automaton?.GetHashCode() ?? 0, maxExpansions, pattern?.GetHashCode() ?? 0);
    }

    public override string ToString()
    {
        return "MultiTerm(" + pattern + ")";
    }
}