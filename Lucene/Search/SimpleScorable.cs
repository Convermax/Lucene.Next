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

namespace Lucene.Search;
internal sealed class SimpleScorable : Scorable
{
    internal float score;
    internal float minCompetitiveScore;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SimpleScorable()
    {
    }

    public override float Score()
    {
        return score;
    }

    /// <summary>
    /// Set the score.
    /// </summary>
    public void SetScore(float score)
    {
        this.score = score;
    }

    /// <summary>
    /// Get the min competitive score.
    /// </summary>
    public float MinCompetitiveScore()
    {
        return minCompetitiveScore;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        minCompetitiveScore = minScore;
    }
}