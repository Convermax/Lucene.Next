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
public sealed class KeywordRepeatFilter : TokenFilter
{
    private readonly KeywordAttribute keywordAttribute;
    private readonly PositionIncrementAttribute posIncAttr;
    private State state;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    public KeywordRepeatFilter(TokenStream input) : base(input)
    {
        keywordAttribute = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        posIncAttr = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    public override bool IncrementToken()
    {
        if (state != null)
        {
            RestoreState(state);
            posIncAttr.SetPositionIncrement(0);
            keywordAttribute.SetKeyword(false);
            state = null;
            return true;
        }

        if (input.IncrementToken())
        {
            state = CaptureState();
            keywordAttribute.SetKeyword(true);
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        state = null;
    }
}