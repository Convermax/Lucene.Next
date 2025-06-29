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
[IgnoreRandomChains(reason: "TODO: doesn't handle graph inputs (or even look at positionIncrement)")]
public sealed class HyphenatedWordsFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute;
    private readonly OffsetAttribute offsetAttribute;
    private readonly StringBuilder hyphenated = new StringBuilder();
    private State savedState;
    private bool exhausted = false;
    private int lastEndOffset = 0;
    /// <summary>
    /// Creates a new HyphenatedWordsFilter
    /// </summary>
    /// <param name = "in">TokenStream that will be filtered</param>
    public HyphenatedWordsFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAttribute = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
    }

    public override bool IncrementToken()
    {
        while (!exhausted && input.IncrementToken())
        {
            char[] term = termAttribute.Buffer();
            int termLength = termAttribute.Length;
            lastEndOffset = offsetAttribute.EndOffset();
            if (termLength > 0 && term[termLength - 1] == '-')
            {
                // a hyphenated word
                // capture the state of the first token only
                if (savedState == null)
                {
                    savedState = CaptureState();
                }

                hyphenated.Append(term, 0, termLength - 1);
            }
            else if (savedState == null)
            {
                // not part of a hyphenated word.
                return true;
            }
            else
            {
                // the final portion of a hyphenated word
                hyphenated.Append(term, 0, termLength);
                Unhyphenate();
                return true;
            }
        }

        exhausted = true;
        if (savedState != null)
        {
            // the final term ends with a hyphen
            // add back the hyphen, for backwards compatibility.
            hyphenated.Append('-');
            Unhyphenate();
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        hyphenated.SetLength(0);
        savedState = null;
        exhausted = false;
        lastEndOffset = 0;
    }

    /// <summary>
    /// Writes the joined unhyphenated term
    /// </summary>
    private void Unhyphenate()
    {
        RestoreState(savedState);
        savedState = null;
        char[] term = termAttribute.Buffer();
        int length = hyphenated.Length;
        if (length > termAttribute.Length)
        {
            term = termAttribute.ResizeBuffer(length);
        }

        hyphenated.GetChars(0, length, term, 0);
        termAttribute.SetLength(length);
        offsetAttribute.SetOffset(offsetAttribute.StartOffset(), lastEndOffset);
        hyphenated.SetLength(0);
    }
}