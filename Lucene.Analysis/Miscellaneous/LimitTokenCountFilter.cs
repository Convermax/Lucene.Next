using Lucene.Analysis;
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
public sealed class LimitTokenCountFilter : TokenFilter
{
    private readonly int maxTokenCount;
    private readonly bool consumeAllTokens;
    private int tokenCount = 0;
    private bool exhausted = false;
    /// <summary>
    /// Build a filter that only accepts tokens up to a maximum number. This filter will not consume
    /// any tokens beyond the maxTokenCount limit
    /// </summary>
    /// <remarks>@see#LimitTokenCountFilter(TokenStream,int,boolean)</remarks>
    public LimitTokenCountFilter(TokenStream @in, int maxTokenCount) : this(@in, maxTokenCount, false)
    {
    }

    /// <summary>
    /// Build an filter that limits the maximum number of tokens per field.
    /// </summary>
    /// <param name = "in">the stream to wrap</param>
    /// <param name = "maxTokenCount">max number of tokens to produce</param>
    /// <param name = "consumeAllTokens">whether all tokens from the input must be consumed even if
    ///     maxTokenCount is reached.</param>
    public LimitTokenCountFilter(TokenStream @in, int maxTokenCount, bool consumeAllTokens) : base(@in)
    {
        if (maxTokenCount < 1)
        {
            throw new ArgumentException("maxTokenCount must be greater than zero");
        }

        this.maxTokenCount = maxTokenCount;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (exhausted)
        {
            return false;
        }
        else if (tokenCount < maxTokenCount)
        {
            if (input.IncrementToken())
            {
                tokenCount++;
                return true;
            }
            else
            {
                exhausted = true;
                return false;
            }
        }
        else
        {
            while (consumeAllTokens && input.IncrementToken())
            {
            }

            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        tokenCount = 0;
        exhausted = false;
    }
}