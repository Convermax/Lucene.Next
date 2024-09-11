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

namespace Lucene.Analysis;
public abstract class FilteringTokenFilter : TokenFilter
{
    private readonly PositionIncrementAttribute posIncrAtt;
    private int skippedPositions;
    /// <summary>
    /// Create a new {@link FilteringTokenFilter}.
    /// </summary>
    /// <param name = "in">the {@link TokenStream} to consume</param>
    public FilteringTokenFilter(TokenStream @in) : base(@in)
    {
        posIncrAtt = AddAttribute< PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    /// <summary>
    /// Override this method and return if the current input token should be returned by {@link
    /// #incrementToken}.
    /// </summary>
    protected abstract bool Accept();
    public override bool IncrementToken()
    {
        skippedPositions = 0;
        while (input.IncrementToken())
        {
            if (Accept())
            {
                if (skippedPositions != 0)
                {
                    posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
                }

                return true;
            }

            skippedPositions += posIncrAtt.GetPositionIncrement();
        }

        // reached EOS -- return false
        return false;
    }

    public override void Reset()
    {
        base.Reset();
        skippedPositions = 0;
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
    }
}