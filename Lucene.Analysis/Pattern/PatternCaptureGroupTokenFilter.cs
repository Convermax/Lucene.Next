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

namespace Lucene.Analysis.Pattern;
public sealed class PatternCaptureGroupTokenFilter : TokenFilter
{
    private readonly CharTermAttribute charTermAttr;
    private readonly PositionIncrementAttribute posAttr;
    private State state;
    private readonly Matcher[] matchers;
    private readonly CharsRefBuilder spare = new CharsRefBuilder();
    private readonly int[] groupCounts;
    private readonly bool preserveOriginal;
    private int[] currentGroup;
    private int currentMatcher;
    /// <summary>
    /// </summary>
    /// <param name = "input">the input {@link TokenStream}</param>
    /// <param name = "preserveOriginal">set to true to return the original token even if one of the patterns
    ///     matches</param>
    /// <param name = "patterns">an array of {@link Pattern} objects to match against each token</param>
    public PatternCaptureGroupTokenFilter(TokenStream input, bool preserveOriginal, params Regex[] patterns) : base(input)
    {
        charTermAttr = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posAttr = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        this.preserveOriginal = preserveOriginal;
        this.matchers = new Matcher[patterns.Length];
        this.groupCounts = new int[patterns.Length];
        this.currentGroup = new int[patterns.Length];
        for (int i = 0; i < patterns.Length; i++)
        {
            this.matchers[i] = patterns[i].Matcher("");
            this.groupCounts[i] = this.matchers[i].GroupCount();
            this.currentGroup[i] = -1;
        }
    }

    private bool NextCapture()
    {
        int min_offset = int.MaxValue;
        currentMatcher = -1;
        Matcher matcher;
        for (int i = 0; i < matchers.Length; i++)
        {
            matcher = matchers[i];
            if (currentGroup[i] == -1)
            {
                currentGroup[i] = matcher.Find() ? 1 : 0;
            }

            if (currentGroup[i] != 0)
            {
                while (currentGroup[i] < groupCounts[i] + 1)
                {
                    int start = matcher.Start(currentGroup[i]);
                    int end = matcher.End(currentGroup[i]);
                    if (start == end || preserveOriginal && start == 0 && spare.Length() == end)
                    {
                        currentGroup[i]++;
                        continue;
                    }

                    if (start < min_offset)
                    {
                        min_offset = start;
                        currentMatcher = i;
                    }

                    break;
                }

                if (currentGroup[i] == groupCounts[i] + 1)
                {
                    currentGroup[i] = -1;
                    i--;
                }
            }
        }

        return currentMatcher != -1;
    }

    public override bool IncrementToken()
    {
        if (currentMatcher != -1 && NextCapture())
        {
            if (Asserts.Enabled && !(state != null))
                throw new InvalidOperationException("state!=null");
            ClearAttributes();
            RestoreState(state);
            int start = matchers[currentMatcher].Start(currentGroup[currentMatcher]);
            int end = matchers[currentMatcher].End(currentGroup[currentMatcher]);
            posAttr.SetPositionIncrement(0);
            charTermAttr.CopyBuffer(spare.Chars(), start, end - start);
            currentGroup[currentMatcher]++;
            return true;
        }

        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = charTermAttr.Buffer;
        int length = charTermAttr.Length;
        spare.CopyChars(buffer, 0, length);
        state = CaptureState();
        for (int i = 0; i < matchers.Length; i++)
        {
            matchers[i].Reset(spare.Get().ToString());
            currentGroup[i] = -1;
        }

        if (preserveOriginal)
        {
            currentMatcher = 0;
        }
        else if (NextCapture())
        {
            int start = matchers[currentMatcher].Start(currentGroup[currentMatcher]);
            int end = matchers[currentMatcher].End(currentGroup[currentMatcher]);
            // if we start at 0 we can simply set the length and save the copy
            if (start == 0)
            {
                charTermAttr.SetLength(end);
            }
            else
            {
                charTermAttr.CopyBuffer(spare.Chars(), start, end - start);
            }

            currentGroup[currentMatcher]++;
        }

        return true;
    }

    public override void Reset()
    {
        base.Reset();
        state = null;
        currentMatcher = -1;
    }
}