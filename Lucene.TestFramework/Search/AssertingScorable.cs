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

namespace Lucene.Tests.Search;
public class AssertingScorable : FilterScorable
{
    public AssertingScorable(Scorable @in) : base(@in)
    {
    }

    public override float Score()
    {
        float score = @in.Score();
        // Note: score >= 0 returns false for NaN
        if (Asserts.Enabled && !(score >= 0))
            throw new InvalidOperationException("score=" + score + " for in=" + @in);
        return score;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        @in.SetMinCompetitiveScore(minScore);
    }

    public static Scorable Wrap(Scorable @in)
    {
        if (@in is AssertingScorable || @in is AssertingScorer)
        {
            return @in;
        }

        // If `in` is Scorer, we need to wrap it as a Scorer instead of Scorable because
        // NumericComparator uses the iterator cost of a Scorer in sort optimization.
        if (@in is Scorer scorer)
        {
            return AssertingScorer.Wrap(scorer, true, true);
        }
        else
        {
            return new AssertingScorable(@in);
        }
    }
}