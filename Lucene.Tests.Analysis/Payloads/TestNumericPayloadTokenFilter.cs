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
public class TestNumericPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        MockTokenizer input = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        input.SetReader(new System.IO.StringReader(test));
        NumericPayloadTokenFilter nptf = new NumericPayloadTokenFilter(new WordTokenFilter(input), 3, "D");
        bool seenDogs = false;
        CharTermAttribute termAtt = nptf.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        TypeAttribute typeAtt = nptf.GetAttribute<TypeAttribute>(typeof(TypeAttribute));
        PayloadAttribute payloadAtt = nptf.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        nptf.Reset();
        while (nptf.IncrementToken())
        {
            if (termAtt.ToString().Equals("dogs"))
            {
                seenDogs = true;
                AssertTrue(typeAtt.Type() + " is not equal to " + "D", typeAtt.Type().Equals("D") == true);
                AssertTrue("payloadAtt.getPayload() is null and it shouldn't be", payloadAtt.GetPayload() != null);
                byte[] bytes = payloadAtt.GetPayload().bytes; // safe here to just use the bytes, otherwise we should use offset, length
                AssertTrue(bytes.Length + " does not equal: " + payloadAtt.GetPayload().length, bytes.Length == payloadAtt.GetPayload().length);
                AssertTrue(payloadAtt.GetPayload().offset + " does not equal: " + 0, payloadAtt.GetPayload().offset == 0);
                float pay = PayloadHelper.DecodeFloat(bytes);
                AssertTrue(pay + " does not equal: " + 3, pay == 3);
            }
            else
            {
                AssertTrue(typeAtt.Type() + " is not null and it should be", typeAtt.Type().Equals("word"));
            }
        }

        AssertTrue(seenDogs + " does not equal: " + true, seenDogs == true);
    }

    private sealed class WordTokenFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt;
        private readonly TypeAttribute typeAtt;
        internal WordTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (termAtt.ToString().Equals("dogs"))
                    typeAtt.SetType("D");
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}