using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Payloads;
public class TestTypeAsPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        TypeAsPayloadTokenFilter nptf = new TypeAsPayloadTokenFilter(new WordTokenFilter(WhitespaceMockTokenizer(test)));
        int count = 0;
        CharTermAttribute termAtt = nptf.GetAttribute(typeof(CharTermAttribute));
        TypeAttribute typeAtt = nptf.GetAttribute(typeof(TypeAttribute));
        PayloadAttribute payloadAtt = nptf.GetAttribute(typeof(PayloadAttribute));
        nptf.Reset();
        while (nptf.IncrementToken())
        {
            AssertTrue(typeAtt.Type() + " is not null and it should be", typeAtt.Type().Equals(String.ValueOf(Character.ToUpperCase(termAtt.Buffer()[0]))));
            AssertTrue("nextToken.getPayload() is null and it shouldn't be", payloadAtt.GetPayload() != null);
            string type = payloadAtt.GetPayload().Utf8ToString();
            AssertTrue(type + " is not equal to " + typeAtt.Type(), type.Equals(typeAtt.Type()));
            count++;
        }

        AssertTrue(count + " does not equal: " + 10, count == 10);
    }

    private sealed class WordTokenFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
        private WordTokenFilter(TokenStream input) : base(input)
        {
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                typeAtt.SetType(String.ValueOf(Character.ToUpperCase(termAtt.Buffer()[0])));
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}