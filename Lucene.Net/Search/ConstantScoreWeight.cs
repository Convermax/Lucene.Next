using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public abstract class ConstantScoreWeight : Weight
{
    private readonly float score;
    protected ConstantScoreWeight(Query query, float score) : base(query)
    {
        this.score = score;
    }

    /// <summary>
    /// Return the score produced by this {@link Weight}.
    /// </summary>
    protected float Score()
    {
        return score;
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        Scorer s = Scorer(context);
        bool exists;
        if (s == null)
        {
            exists = false;
        }
        else
        {
            TwoPhaseIterator twoPhase = s.TwoPhaseIterator();
            if (twoPhase == null)
            {
                exists = s.GetEnumerator().Advance(doc) == doc;
            }
            else
            {
                exists = twoPhase.Approximation().Advance(doc) == doc && twoPhase.Matches();
            }
        }

        if (exists)
        {
            return Explanation.Match(score, GetQuery().ToString() + (score == 1F ? "" : "^" + score));
        }
        else
        {
            return Explanation.NoMatch(GetQuery().ToString() + " doesn't match id " + doc);
        }
    }
}