using Lucene.Analysis.Charfilter;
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
public class PatternReplaceCharFilter : BaseCharFilter
{
    private readonly Regex pattern;
    private readonly string replacement;
    private System.IO.TextReader transformedInput;
    public PatternReplaceCharFilter(Regex pattern, string replacement, System.IO.TextReader @in) : base(@in)
    {
        this.pattern = Objects.RequireNonNull(pattern, "pattern");
        this.replacement = Objects.RequireNonNull(replacement, "replacement");
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        // Buffer all input on the first call.
        if (transformedInput == null)
        {
            Fill();
        }

        return transformedInput.Read(cbuf, off, len);
    }

    private void Fill()
    {
        StringBuilder buffered = new StringBuilder();
        char[] temp = new char[1024];
        for (int cnt = input.Read(temp); cnt > 0; cnt = input.Read(temp))
        {
            buffered.Append(temp, 0, cnt);
        }

        transformedInput = new System.IO.StringReader(ProcessPattern(buffered).ToString());
    }

    public override int Read()
    {
        if (transformedInput == null)
        {
            Fill();
        }

        return transformedInput.Read();
    }

    protected override int Correct(int currentOff)
    {
        return Math.Max(0, base.Correct(currentOff));
    }

    /// <summary>
    /// Replace pattern in input and mark correction offsets.
    /// </summary>
    internal virtual ICharSequence ProcessPattern(ICharSequence input)
    {
        Matcher m = pattern.Matcher(input);
        StringBuffer cumulativeOutput = new StringBuffer();
        int cumulative = 0;
        int lastMatchEnd = 0;
        while (m.Find())
        {
            int groupSize = m.End() - m.Start();
            int skippedSize = m.Start() - lastMatchEnd;
            lastMatchEnd = m.End();
            int lengthBeforeReplacement = cumulativeOutput.Length() + skippedSize;
            m.AppendReplacement(cumulativeOutput, replacement);
            // Matcher doesn't tell us how many characters have been appended before the replacement.
            // So we need to calculate it. Skipped characters have been added as part of
            // appendReplacement.
            int replacementSize = cumulativeOutput.Length() - lengthBeforeReplacement;
            if (groupSize != replacementSize)
            {
                if (replacementSize < groupSize)
                {
                    // The replacement is smaller.
                    // Add the 'backskip' to the next index after the replacement (this is possibly
                    // after the end of string, but it's fine -- it just means the last character
                    // of the replaced block doesn't reach the end of the original string.
                    cumulative += groupSize - replacementSize;
                    int atIndex = lengthBeforeReplacement + replacementSize;
                    // System.err.println(atIndex + "!" + cumulative);
                    AddOffCorrectMap(atIndex, cumulative);
                }
                else
                {
                    // The replacement is larger. Every new index needs to point to the last
                    // element of the original group (if any).
                    for (int i = groupSize; i < replacementSize; i++)
                    {
                        AddOffCorrectMap(lengthBeforeReplacement + i, --cumulative); // System.err.println((lengthBeforeReplacement + i) + " " + cumulative);
                    }
                }
            }
        }

        // Append the remaining output, no further changes to indices.
        m.AppendTail(cumulativeOutput);
        return cumulativeOutput;
    }
}