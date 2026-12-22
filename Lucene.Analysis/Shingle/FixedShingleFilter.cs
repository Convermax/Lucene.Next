using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Shingle;
public sealed class FixedShingleFilter : GraphTokenFilter
{
    private static readonly int MAX_SHINGLE_SIZE = 4;
    private readonly int shingleSize;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    private readonly PositionIncrementAttribute incAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly CharTermAttribute termAtt;
    private readonly TypeAttribute typeAtt;
    private readonly CharTermAttribute buffer = new CharTermAttributeImpl();
    /// <summary>
    /// Creates a FixedShingleFilter over an input token stream
    /// </summary>
    /// <param name = "input">the input stream</param>
    /// <param name = "shingleSize">the shingle size</param>
    public FixedShingleFilter(TokenStream input, int shingleSize) : this(input, shingleSize, " ", "_")
    {
    }

    /// <summary>
    /// Creates a FixedShingleFilter over an input token stream
    /// </summary>
    /// <param name = "input">the input tokenstream</param>
    /// <param name = "shingleSize">the shingle size</param>
    /// <param name = "tokenSeparator">a String to use as a token separator</param>
    /// <param name = "fillerToken">a String to use to represent gaps in the input stream (due to eg stopwords)</param>
    public FixedShingleFilter(TokenStream input, int shingleSize, string tokenSeparator, string fillerToken) : base(input)
    {
        incAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        buffer = new CharTermAttributeImpl();
        if (shingleSize <= 1 || shingleSize > MAX_SHINGLE_SIZE)
        {
            throw new ArgumentException("Shingle size must be between 2 and " + MAX_SHINGLE_SIZE + ", got " + shingleSize);
        }

        this.shingleSize = shingleSize;
        this.tokenSeparator = tokenSeparator;
        this.fillerToken = fillerToken;
    }

    public override bool IncrementToken()
    {
        int shinglePosInc, startOffset, endOffset;
            while (true)
            {
                if (IncrementGraph() == false)
                {
                    if (IncrementBaseToken() == false)
                    {
                        return false;
                    }

                    // starting a shingle at a new base position, use base position increment
                    shinglePosInc = incAtt.GetPositionIncrement();
                }
                else
                {
                    // starting a new shingle at the same base with a different graph, use a 0
                    // position increment
                    shinglePosInc = 0;
                }

                startOffset = offsetAtt.StartOffset();
                endOffset = offsetAtt.EndOffset();
                this.buffer.SetEmpty();
                this.buffer.Append(termAtt);
                // build the shingle by iterating over the current graph, adding
                // filler tokens if we encounter gaps
                for (int i = 1; i < shingleSize; i++)
                {
                    if (IncrementGraphToken() == false)
                    {
                        // we've reached the end of the token stream, check for trailing
                        // positions and add fillers if necessary
                        int trailingPositions = GetTrailingPositions();
                        if (i + trailingPositions < shingleSize)
                        {
                            // not enough trailing positions to make a full shingle
                            // start again at a different graph
                            goto continueOuter;
                        }

                        while (i < shingleSize)
                        {
                            this.buffer.Append(tokenSeparator).Append(fillerToken);
                            i++;
                        }

                        break;
                    }

                    int posInc = incAtt.GetPositionIncrement();
                    if (posInc > 1)
                    {
                        // if we have a posInc > 1, we need to fill in the gaps
                        if (i + posInc > shingleSize)
                        {
                            // if the posInc is greater than the shingle size, we need to add fillers
                            // up to the shingle size but no further
                            while (i < shingleSize)
                            {
                                this.buffer.Append(tokenSeparator).Append(fillerToken);
                                i++;
                            }

                            break;
                        }

                        // otherwise just add them in as far as we need
                        while (posInc > 1)
                        {
                            this.buffer.Append(tokenSeparator).Append(fillerToken);
                            posInc--;
                            i++;
                        }
                    }

                    this.buffer.Append(tokenSeparator).Append(termAtt);
                    endOffset = offsetAtt.EndOffset();
                }

                break;
            continueOuter:;
            }

        ClearAttributes();
        this.offsetAtt.SetOffset(startOffset, endOffset);
        this.incAtt.SetPositionIncrement(shinglePosInc);
        this.termAtt.SetEmpty().Append(buffer);
        this.typeAtt.SetType("shingle");
        return true;
    }
}