using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Tests.Search;
public class AssertingScorable : FilterScorable
{
    public AssertingScorable(Scorable @in) : base(@in)
    {
    }

    public override float Score()
    {
        float score = @in.Score();
        if (!(!Float.IsNaN(score)))
            Debug.Fail("NaN score for in=" + @in);
        return score;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        @in.SetMinCompetitiveScore(minScore);
    }

    public static Scorable Wrap(Scorable @in)
    {
        if (@in is AssertingScorable)
        {
            return @in;
        }

        // If `in` is Scorer, we need to wrap it as a Scorer instead of Scorable because
        // NumericComparator uses the iterator cost of a Scorer in sort optimization.
        if (@in is Scorer)
        {
            return new WrappedScorer((Scorer)(@in));
        }
        else
        {
            return new AssertingScorable(@in);
        }
    }

    private class WrappedScorer : FilterScorer
    {
        internal WrappedScorer(Scorer @in) : base(@in)
        {
        }

        public override float Score()
        {
            return new AssertingScorable(@in).Score();
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            @in.SetMinCompetitiveScore(minScore);
        }

        public override float GetMaxScore(int upTo)
        {
            return @in.GetMaxScore(upTo);
        }
    }

    public static Scorable Unwrap(Scorable @in)
    {
        while (true)
        {
            if (@in is AssertingScorable)
                @in = ((AssertingScorable)(@in)).@in;
            else if (@in is AssertingScorer)
                @in = ((AssertingScorer)(@in)).@in;
            else if (@in is WrappedScorer)
                @in = ((WrappedScorer)(@in)).Unwrap();
            else
                return @in;
        }
    }
}