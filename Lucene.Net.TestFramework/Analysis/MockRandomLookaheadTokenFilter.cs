using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Tests.Analysis;
public sealed class MockRandomLookaheadTokenFilter : LookaheadTokenFilter<LookaheadTokenFilter<MockRandomLookaheadTokenFilter>.Position>
{
    private static readonly bool DEBUG = false;
    private readonly CharTermAttribute termAtt;
    private readonly Random random;
    private readonly long seed;
    public MockRandomLookaheadTokenFilter(Random random, TokenStream @in) : base(@in)
    {
        this.seed = random.NextLong();
        this.random = new Random(seed);
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override Position NewPosition()
    {
        return new Position();
    }

    protected override void AfterPosition()
    {
        if (!end && random.NextInt(4) == 2)
        {
            PeekToken();
        }
    }

    public override bool IncrementToken()
    {
        if (DEBUG)
        {
            System.@out.Println("\n" + Thread.CurrentThread().GetName() + ": MRLTF.incrToken");
        }

        if (!end)
        {
            while (true)
            {
                if (random.NextInt(3) == 1)
                {
                    if (!PeekToken())
                    {
                        if (DEBUG)
                        {
                            System.@out.Println("  peek; inputPos=" + inputPos + " END");
                        }

                        break;
                    }

                    if (DEBUG)
                    {
                        System.@out.Println("  peek; inputPos=" + inputPos + " token=" + termAtt);
                    }
                }
                else
                {
                    if (DEBUG)
                    {
                        System.@out.Println("  done peek");
                    }

                    break;
                }
            }
        }

        bool result = NextToken();
        if (result)
        {
            if (DEBUG)
            {
                System.@out.Println("  return nextToken token=" + termAtt);
            }
        }
        else
        {
            if (DEBUG)
            {
                System.@out.Println("  return nextToken END");
            }
        }

        return result;
    }

    public override void Reset()
    {
        base.Reset();
        random.SetSeed(seed);
    }
}