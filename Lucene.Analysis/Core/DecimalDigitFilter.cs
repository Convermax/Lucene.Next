using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Analysis.Util;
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

namespace Lucene.Analysis.Core;
public sealed class DecimalDigitFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Creates a new DecimalDigitFilter over {@code input}
    /// </summary>
    public DecimalDigitFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                int ch = Character.CodePointAt(buffer, i, length);
                // look for digits outside of basic latin
                if (ch > 0x7F && Character.IsDigit(ch))
                {
                    // replace with equivalent basic latin digit
                    buffer[i] = (char)(('0' + (int)Rune.GetNumericValue(new Rune(ch))));
                    // if the original was supplementary, shrink the string
                    if (ch > 0xFFFF)
                    {
                        length = StemmerUtil.Delete(buffer, i + 1, length);
                        termAtt.SetLength(length);
                    }
                }
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}