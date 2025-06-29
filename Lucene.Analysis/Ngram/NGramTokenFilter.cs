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

namespace Lucene.Analysis.Ngram;
public sealed class NGramTokenFilter : TokenFilter
{
    public static readonly bool DEFAULT_PRESERVE_ORIGINAL = false;
    private readonly int minGram;
    private readonly int maxGram;
    private readonly bool preserveOriginal;
    private char[] curTermBuffer;
    private int curTermLength;
    private int curTermCodePointCount;
    private int curGramSize;
    private int curPos;
    private int curPosIncr;
    private State state;
    private readonly CharTermAttribute termAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    /// <summary>
    /// Creates an NGramTokenFilter that, for a given input term, produces all contained n-grams with
    /// lengths &gt;= minGram and &lt;= maxGram. Will optionally preserve the original term when its
    /// length is outside of the defined range.
    /// 
    /// <p>Note: Care must be taken when choosing minGram and maxGram; depending on the input token
    /// size, this filter potentially produces a huge number of terms.
    /// </summary>
    /// <param name = "input">{@link TokenStream} holding the input to be tokenized</param>
    /// <param name = "minGram">the minimum length of the generated n-grams</param>
    /// <param name = "maxGram">the maximum length of the generated n-grams</param>
    /// <param name = "preserveOriginal">Whether or not to keep the original term when it is shorter than
    ///     minGram or longer than maxGram</param>
    public NGramTokenFilter(TokenStream input, int minGram, int maxGram, bool preserveOriginal) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        if (minGram < 1)
        {
            throw new ArgumentException("minGram must be greater than zero");
        }

        if (minGram > maxGram)
        {
            throw new ArgumentException("minGram must not be greater than maxGram");
        }

        this.minGram = minGram;
        this.maxGram = maxGram;
        this.preserveOriginal = preserveOriginal;
    }

    /// <summary>
    /// Creates an NGramTokenFilter that produces n-grams of the indicated size.
    /// </summary>
    /// <param name = "input">{@link TokenStream} holding the input to be tokenized</param>
    /// <param name = "gramSize">the size of n-grams to generate.</param>
    public NGramTokenFilter(TokenStream input, int gramSize) : this(input, gramSize, gramSize, DEFAULT_PRESERVE_ORIGINAL)
    {
    }

    public override bool IncrementToken()
    {
        while (true)
        {
            if (curTermBuffer == null)
            {
                if (!input.IncrementToken())
                {
                    return false;
                }

                state = CaptureState();
                curTermLength = termAtt.Length;
                curTermCodePointCount = Character.CodePointCount(termAtt, 0, termAtt.Length);
                curPosIncr += posIncrAtt.GetPositionIncrement();
                curPos = 0;
                if (preserveOriginal && curTermCodePointCount < minGram)
                {
                    // Token is shorter than minGram, but we'd still like to keep it.
                    posIncrAtt.SetPositionIncrement(curPosIncr);
                    curPosIncr = 0;
                    return true;
                }

                curTermBuffer = (char[])termAtt.Buffer().Clone();
                curGramSize = minGram;
            }

            if (curGramSize > maxGram || (curPos + curGramSize) > curTermCodePointCount)
            {
                ++curPos;
                curGramSize = minGram;
            }

            if ((curPos + curGramSize) <= curTermCodePointCount)
            {
                RestoreState(state);
                int start = Character.OffsetByCodePoints(curTermBuffer, 0, curTermLength, 0, curPos);
                int end = Character.OffsetByCodePoints(curTermBuffer, 0, curTermLength, start, curGramSize);
                termAtt.CopyBuffer(curTermBuffer, start, end - start);
                posIncrAtt.SetPositionIncrement(curPosIncr);
                curPosIncr = 0;
                curGramSize++;
                return true;
            }
            else if (preserveOriginal && curTermCodePointCount > maxGram)
            {
                // Token is longer than maxGram, but we'd still like to keep it.
                RestoreState(state);
                posIncrAtt.SetPositionIncrement(0);
                termAtt.CopyBuffer(curTermBuffer, 0, curTermLength);
                curTermBuffer = null;
                return true;
            }

            // Done with this input token, get next token on next iteration.
            curTermBuffer = null;
        }
    }

    public override void Reset()
    {
        base.Reset();
        curTermBuffer = null;
        curPosIncr = 0;
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(curPosIncr);
    }
}