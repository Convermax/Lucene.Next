using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public sealed class MockHoleInjectingTokenFilter : TokenFilter
{
    private readonly long randomSeed;
    private Random random;
    private readonly PositionIncrementAttribute posIncAtt = AddAttribute(typeof(PositionIncrementAttribute));
    private readonly PositionLengthAttribute posLenAtt = AddAttribute(typeof(PositionLengthAttribute));
    private int maxPos;
    private int pos;
    public MockHoleInjectingTokenFilter(Random random, TokenStream @in) : base(@in)
    {
        randomSeed = random.NextLong();
    }

    public override void Reset()
    {
        base.Reset();
        random = new Random(randomSeed);
        maxPos = -1;
        pos = -1;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int posInc = posIncAtt.GetPositionIncrement();
            int nextPos = pos + posInc;
            // Carefully inject a hole only where it won't mess up
            // the graph:
            if (posInc > 0 && maxPos <= nextPos && random.NextInt(5) == 3)
            {
                int holeSize = TestUtil.NextInt(random, 1, 5);
                posIncAtt.SetPositionIncrement(posInc + holeSize);
                nextPos += holeSize;
            }

            pos = nextPos;
            maxPos = Math.Max(maxPos, pos + posLenAtt.GetPositionLength());
            return true;
        }
        else
        {
            return false;
        }
    } // TODO: end?
}