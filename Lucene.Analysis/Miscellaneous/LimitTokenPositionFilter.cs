using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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

namespace Lucene.Analysis.Miscellaneous;
public sealed class LimitTokenPositionFilter : TokenFilter
{
    private readonly int maxTokenPosition;
    private readonly bool consumeAllTokens;
    private int tokenPosition = 0;
    private bool exhausted = false;
    private readonly PositionIncrementAttribute posIncAtt;
    /// <summary>
    /// Build a filter that only accepts tokens up to and including the given maximum position. This
    /// filter will not consume any tokens with position greater than the maxTokenPosition limit.
    /// </summary>
    /// <param name = "in">the stream to wrap</param>
    /// <param name = "maxTokenPosition">max position of tokens to produce (1st token always has position 1)</param>
    /// <remarks>@see#LimitTokenPositionFilter(TokenStream,int,boolean)</remarks>
    public LimitTokenPositionFilter(TokenStream @in, int maxTokenPosition) : this(@in, maxTokenPosition, false)
    {
    }

    /// <summary>
    /// Build a filter that limits the maximum position of tokens to emit.
    /// </summary>
    /// <param name = "in">the stream to wrap</param>
    /// <param name = "maxTokenPosition">max position of tokens to produce (1st token always has position 1)</param>
    /// <param name = "consumeAllTokens">whether all tokens from the wrapped input stream must be consumed even
    ///     if maxTokenPosition is exceeded.</param>
    public LimitTokenPositionFilter(TokenStream @in, int maxTokenPosition, bool consumeAllTokens) : base(@in)
    {
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        if (maxTokenPosition < 1)
        {
            throw new ArgumentException("maxTokenPosition must be greater than zero");
        }

        this.maxTokenPosition = maxTokenPosition;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (exhausted)
        {
            return false;
        }

        if (input.IncrementToken())
        {
            tokenPosition += posIncAtt.GetPositionIncrement();
            if (tokenPosition <= maxTokenPosition)
            {
                return true;
            }
            else
            {
                while (consumeAllTokens && input.IncrementToken())
                {
                }

                exhausted = true;
                return false;
            }
        }
        else
        {
            exhausted = true;
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        tokenPosition = 0;
        exhausted = false;
    }
}