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

namespace Lucene.Analysis.Tr;
public sealed class TurkishLowerCaseFilter : TokenFilter
{
    private const int LATIN_CAPITAL_LETTER_I = 'I';
    private const int LATIN_SMALL_LETTER_I = 'i';
    private const int LATIN_SMALL_LETTER_DOTLESS_I = 'ı';
    private const int COMBINING_DOT_ABOVE = '̇';
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new TurkishLowerCaseFilter, that normalizes Turkish token text to lower case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public TurkishLowerCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        bool iOrAfter = false;
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer();
            int length = termAtt.Length;
            for (int i = 0; i < length;)
            {
                int ch = Character.CodePointAt(buffer, i, length);
                iOrAfter = (ch == LATIN_CAPITAL_LETTER_I || (iOrAfter && Character.GetType(ch) == System.Globalization.UnicodeCategory.NonSpacingMark));
                if (iOrAfter)
                {
                    // all the special I turkish handling happens here.
                    switch (ch)
                    {
                        case COMBINING_DOT_ABOVE:
                            length = Delete(buffer, i, length);
                            continue;
                        case LATIN_CAPITAL_LETTER_I:
                            if (IsBeforeDot(buffer, i + 1, length))
                            {
                                buffer[i] = (char)LATIN_SMALL_LETTER_I;
                            }
                            else
                            {
                                buffer[i] = (char)LATIN_SMALL_LETTER_DOTLESS_I;
                                // below is an optimization. no COMBINING_DOT_ABOVE follows,
                                // so don't waste time calculating Character.getType(), etc
                                iOrAfter = false;
                            }

                            i++;
                            continue;
                    }
                }

                i += Character.ToChars(Character.ToLower(ch), buffer, i);
            }

            termAtt.SetLength(length);
            return true;
        }
        else
            return false;
    }

    /// <summary>
    /// lookahead for a combining dot above. other NSMs may be in between.
    /// </summary>
    private bool IsBeforeDot(char[] s, int pos, int len)
    {
        for (int i = pos; i < len;)
        {
            int ch = Character.CodePointAt(s, i, len);
            if (Character.GetType(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                return false;
            if (ch == COMBINING_DOT_ABOVE)
                return true;
            i += Character.CharCount(ch);
        }

        return false;
    }

    /// <summary>
    /// delete a character in-place. rarely happens, only if COMBINING_DOT_ABOVE is found after an i
    /// </summary>
    private int Delete(char[] s, int pos, int len)
    {
        if (pos < len)
            Array.Copy(s, pos + 1, s, pos, len - pos - 1);
        return len - 1;
    }
}