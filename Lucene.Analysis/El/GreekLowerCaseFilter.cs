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

namespace Lucene.Analysis.El;
public sealed class GreekLowerCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a GreekLowerCaseFilter that normalizes Greek token text.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public GreekLowerCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] chArray = termAtt.Buffer();
            int chLen = termAtt.Length;
            for (int i = 0; i < chLen;)
            {
                i += Character.ToChars(LowerCase(Character.CodePointAt(chArray, i, chLen)), chArray, i);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    private int LowerCase(int codepoint)
    {
        switch (codepoint)
        {
            case 'ς':
                /* small final sigma */
                return 'σ';
            case 'Ά':
            case 'ά':
                /* small alpha with tonos */
                return 'α';
            case 'Έ':
            case 'έ':
                /* small epsilon with tonos */
                return 'ε';
            case 'Ή':
            case 'ή':
                /* small eta with tonos */
                return 'η';
            case 'Ί':
            case 'Ϊ':
            case 'ί':
            case 'ϊ':
            case 'ΐ':
                /* small iota with dialytika and tonos */
                return 'ι';
            case 'Ύ':
            case 'Ϋ':
            case 'ύ':
            case 'ϋ':
            case 'ΰ':
                /* small upsilon with dialytika and tonos */
                return 'υ';
            case 'Ό':
            case 'ό':
                /* small omicron with tonos */
                return 'ο';
            case 'Ώ':
            case 'ώ':
                /* small omega with tonos */
                return 'ω';
            case '\u03a2':
                /* reserved */
                return 'ς';
            default:
                return Character.ToLower(codepoint);
                break;
        }
    }
}