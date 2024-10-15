using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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

namespace Lucene.Tests.Analysis;
public sealed class MockPayloadAnalyzer : Analyzer
{
    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer result = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        return new TokenStreamComponents(result, new MockPayloadFilter(result, fieldName));
    }
}

internal sealed class MockPayloadFilter : TokenFilter
{
    internal string fieldName;
    internal int pos;
    internal int i;
    internal readonly PositionIncrementAttribute posIncrAttr;
    internal readonly PayloadAttribute payloadAttr;
    internal readonly CharTermAttribute termAttr;
    public MockPayloadFilter(TokenStream input, string fieldName) : base(input)
    {
        this.fieldName = fieldName;
        pos = 0;
        i = 0;
        posIncrAttr = input.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        payloadAttr = input.AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        termAttr = input.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            payloadAttr.SetPayload(new BytesRef(("pos: " + pos).GetBytes(Encoding.UTF8)));
            int posIncr;
            if (pos == 0 || i % 2 == 1)
            {
                posIncr = 1;
            }
            else
            {
                posIncr = 0;
            }

            posIncrAttr.SetPositionIncrement(posIncr);
            pos += posIncr;
            i++;
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        i = 0;
        pos = 0;
    }
}