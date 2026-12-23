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

namespace Lucene.Analysis.Ga;
public sealed class IrishLowerCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create an IrishLowerCaseFilter that normalises Irish token text.
    /// </summary>
    public IrishLowerCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] chArray = termAtt.Buffer;
            int chLen = termAtt.Length;
            int idx = 0;
            if (chLen > 1 && (chArray[0] == 'n' || chArray[0] == 't') && IsUpperVowel(chArray[1]))
            {
                chArray = termAtt.ResizeBuffer(chLen + 1);
                for (int i = chLen; i > 1; i--)
                {
                    chArray[i] = chArray[i - 1];
                }

                chArray[1] = '-';
                termAtt.SetLength(chLen + 1);
                idx = 2;
                chLen = chLen + 1;
            }

            for (int i = idx; i < chLen;)
            {
                i += Character.ToChars(CharUtils.ToLower(chArray[i]), chArray, i);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    private bool IsUpperVowel(int v)
    {
        switch (v)
        {
            case 'A':
            case 'E':
            case 'I':
            case 'O':
            case 'U':
            case 'Á':
            case 'É':
            case 'Í':
            case 'Ó':
            case 'Ú':
                return true;
            default:
                return false;
                break;
        }
    }
}