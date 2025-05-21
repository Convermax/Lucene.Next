using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public sealed class MockLowerCaseFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MockLowerCaseFilter(TokenStream @in) : base(@in)
    {
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            CharacterUtils.ToLowerCase(termAtt.Buffer(), 0, termAtt.length());
            return true;
        }
        else
            return false;
    }
}