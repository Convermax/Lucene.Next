using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Util;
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
using static Org.Apache.Lucene.Tests.Analysis.LookaheadTokenFilter;

namespace Lucene.Tests.Analysis;
public sealed class MockGraphTokenFilter : LookaheadTokenFilter<LookaheadTokenFilter.Position>
{
    private static readonly bool DEBUG = false;
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly long seed;
    private Random random;
    public MockGraphTokenFilter(Random random, TokenStream input) : base(input)
    {
        seed = random.NextLong();
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    protected override Position NewPosition()
    {
        return new Position();
    }

    protected override void AfterPosition()
    {
        if (DEBUG)
        {
            DummySystem.@out.Println("MockGraphTF.afterPos");
        }

        if (random.NextInt(7) == 5)
        {
            int posLength = TestUtil.NextInt(random, 1, 5);
            if (DEBUG)
            {
                DummySystem.@out.Println("  do insert! posLen=" + posLength);
            }

            Position posEndData = positions[outputPos + posLength];
            // Look ahead as needed until we figure out the right
            // endOffset:
            while (!end && posEndData.endOffset == -1 && inputPos <= (outputPos + posLength))
            {
                if (!PeekToken())
                {
                    break;
                }
            }

            if (posEndData.endOffset != -1)
            {
                // Notify super class that we are injecting a token:
                InsertToken();
                ClearAttributes();
                posLenAtt.SetPositionLength(posLength);
                termAtt.Append(TestUtil.RandomUnicodeString(random));
                posIncAtt.SetPositionIncrement(0);
                offsetAtt.SetOffset(positions[outputPos].startOffset, posEndData.endOffset);
                if (DEBUG)
                {
                    DummySystem.@out.Println("  inject: outputPos=" + outputPos + " startOffset=" + offsetAtt.StartOffset() + " endOffset=" + offsetAtt.EndOffset() + " posLength=" + posLenAtt.GetPositionLength());
                } // TODO: set TypeAtt too?
            }
            else
            {
            }
        }
    }

    public override void Reset()
    {
        base.Reset();
        // NOTE: must be "deterministically random" because
        // BaseTokenStreamTestCase pulls tokens twice on the
        // same input and asserts they are the same:
        this.random = new Random((int)seed);
    }

    public override void Dispose()
    {
        base.Dispose();
        this.random = null;
    }

    public override bool IncrementToken()
    {
        if (DEBUG)
        {
            DummySystem.@out.Println("MockGraphTF.incr inputPos=" + inputPos + " outputPos=" + outputPos);
        }

        if (random == null)
        {
            throw new InvalidOperationException("incrementToken called in wrong state!");
        }

        return NextToken();
    }
}