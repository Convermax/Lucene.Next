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

namespace Lucene.Analysis.De;
public sealed class GermanNormalizationFilter : TokenFilter
{
    // FSM with 3 states:
    private static readonly int N = 0;
    /* ordinary state */
    private static readonly int V = 1;
    /* stops 'u' from entering umlaut state */
    private static readonly int U = 2;
    private readonly CharTermAttribute termAtt;
    public GermanNormalizationFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int state = N;
            char[] buffer = termAtt.Buffer();
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                char c = buffer[i];
                switch (c)
                {
                    case 'a':
                    case 'o':
                        state = U;
                        break;
                    case 'u':
                        state = (state == N) ? U : V;
                        break;
                    case 'e':
                        if (state == U)
                            length = StemmerUtil.Delete(buffer, i--, length);
                        state = V;
                        break;
                    case 'i':
                    case 'q':
                    case 'y':
                        state = V;
                        break;
                    case 'ä':
                        buffer[i] = 'a';
                        state = V;
                        break;
                    case 'ö':
                        buffer[i] = 'o';
                        state = V;
                        break;
                    case 'ü':
                        buffer[i] = 'u';
                        state = V;
                        break;
                    case 'ß':
                        buffer[i++] = 's';
                        buffer = termAtt.ResizeBuffer(1 + length);
                        if (i < length)
                            Array.Copy(buffer, i, buffer, i + 1, (length - i));
                        buffer[i] = 's';
                        length++;
                        state = N;
                        break;
                    default:
                        state = N;
                        break;
                }
            }

            termAtt.SetLength(length);
            return true;
        }
        else
        {
            return false;
        }
    }
}