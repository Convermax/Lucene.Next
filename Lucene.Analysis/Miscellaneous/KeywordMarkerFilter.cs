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
public abstract class KeywordMarkerFilter : TokenFilter
{
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new {@link KeywordMarkerFilter}
    /// </summary>
    /// <param name = "in">the input stream</param>
    protected KeywordMarkerFilter(TokenStream @in) : base(@in)
    {
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (IsKeyword())
            {
                keywordAttr.SetKeyword(true);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    protected abstract bool IsKeyword();
}