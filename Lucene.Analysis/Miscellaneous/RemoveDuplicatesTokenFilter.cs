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
public sealed class RemoveDuplicatesTokenFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute;
    private readonly PositionIncrementAttribute posIncAttribute;
    private readonly CharArraySet previous = new CharArraySet(8, false);
    /// <summary>
    /// Creates a new RemoveDuplicatesTokenFilter
    /// </summary>
    /// <param name = "in">TokenStream that will be filtered</param>
    public RemoveDuplicatesTokenFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncAttribute = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    public override bool IncrementToken()
    {
        while (input.IncrementToken())
        {
            char[] term = termAttribute.Buffer();
            int length = termAttribute.Length;
            int posIncrement = posIncAttribute.GetPositionIncrement();
            if (posIncrement > 0)
            {
                previous.Clear();
            }

            bool duplicate = (posIncrement == 0 && previous.Contains(term, 0, length));
            // clone the term, and add to the set of seen terms.
            char[] saved = new char[length];
            Array.Copy(term, 0, saved, 0, length);
            previous.Add(saved);
            if (!duplicate)
            {
                return true;
            }
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        previous.Clear();
    }
}