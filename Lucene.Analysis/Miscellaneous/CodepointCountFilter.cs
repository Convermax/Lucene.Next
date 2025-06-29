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

namespace Lucene.Analysis.Miscellaneous;
public sealed class CodepointCountFilter : FilteringTokenFilter
{
    private readonly int min;
    private readonly int max;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new {@link CodepointCountFilter}. This will filter out tokens whose {@link
    /// CharTermAttribute} is either too short ({@link Character#codePointCount(char[], int, int)} &lt;
    /// min) or too long ({@link Character#codePointCount(char[], int, int)} &gt; max).
    /// </summary>
    /// <param name = "in">the {@link TokenStream} to consume</param>
    /// <param name = "min">the minimum length</param>
    /// <param name = "max">the maximum length</param>
    public CodepointCountFilter(TokenStream @in, int min, int max) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        if (min < 0)
        {
            throw new ArgumentException("minimum length must be greater than or equal to zero");
        }

        if (min > max)
        {
            throw new ArgumentException("maximum length must not be greater than minimum length");
        }

        this.min = min;
        this.max = max;
    }

    protected override bool Accept()
    {
        int max32 = termAtt.Length;
        int min32 = max32 >> 1;
        if (min32 >= min && max32 <= max)
        {
            // definitely within range
            return true;
        }
        else if (min32 > max || max32 < min)
        {
            // definitely not
            return false;
        }
        else
        {
            // we must count to be sure
            int len = Character.CodePointCount(termAtt.Buffer(), 0, termAtt.Length);
            return (len >= min && len <= max);
        }
    }
}