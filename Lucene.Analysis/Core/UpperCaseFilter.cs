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

namespace Lucene.Analysis.Core;
public sealed class UpperCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new UpperCaseFilter, that normalizes token text to upper case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public UpperCaseFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.ToUpperCase(termAtt.Buffer(), 0, termAtt.Length);
            return true;
        }
        else
        {
            return false;
        }
    }
}