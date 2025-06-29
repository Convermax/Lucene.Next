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
public sealed class ApostropheFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    public ApostropheFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] buffer = termAtt.Buffer();
        int length = termAtt.Length;
        for (int i = 0; i < length; i++)
            if (buffer[i] == '\'' || buffer[i] == '’')
            {
                termAtt.SetLength(i);
                return true;
            }

        return true;
    }
}