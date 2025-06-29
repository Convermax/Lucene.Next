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
public sealed class TrimFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new {@link TrimFilter}.
    /// </summary>
    /// <param name = "in">the stream to consume</param>
    public TrimFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] termBuffer = termAtt.Buffer();
        int len = termAtt.Length;
        // TODO: Is this the right behavior or should we return false?  Currently, "  ", returns true,
        // so I think this should
        // also return true
        if (len == 0)
        {
            return true;
        }

        int start = 0;
        int end = 0;
        // eat the first characters
        for (start = 0; start < len && char.IsWhiteSpace(termBuffer[start]); start++)
        {
        }

        // eat the end characters
        for (end = len; end >= start && char.IsWhiteSpace(termBuffer[end - 1]); end--)
        {
        }

        if (start > 0 || end < len)
        {
            if (start < end)
            {
                termAtt.CopyBuffer(termBuffer, start, (end - start));
            }
            else
            {
                termAtt.SetEmpty();
            }
        }

        return true;
    }
}