using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Search;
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

namespace Lucene.Analysis.Boost;
public class TestDelimitedBoostTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestBoosts()
    {
        string test = "The quick|0.4 red|0.5 fox|0.2 jumped|0.1 over the lazy|0.8 brown|0.9 dogs|0.9";
        DelimitedBoostTokenFilter filter = new DelimitedBoostTokenFilter(WhitespaceMockTokenizer(test), DelimitedBoostTokenFilterFactory.DEFAULT_DELIMITER);
        CharTermAttribute termAtt = filter.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        BoostAttribute boostAtt = filter.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("quick", filter, termAtt, boostAtt, 0.4F);
        AssertTermEquals("red", filter, termAtt, boostAtt, 0.5F);
        AssertTermEquals("fox", filter, termAtt, boostAtt, 0.2F);
        AssertTermEquals("jumped", filter, termAtt, boostAtt, 0.1F);
        AssertTermEquals("over", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("the", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("lazy", filter, termAtt, boostAtt, 0.8F);
        AssertTermEquals("brown", filter, termAtt, boostAtt, 0.9F);
        AssertTermEquals("dogs", filter, termAtt, boostAtt, 0.9F);
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestNext()
    {
        string test = "The quick|0.1 red|0.2 fox|0.3 jumped|0.4 over the lazy|0.5 brown|0.6 dogs|0.6";
        DelimitedBoostTokenFilter filter = new DelimitedBoostTokenFilter(WhitespaceMockTokenizer(test), DelimitedBoostTokenFilterFactory.DEFAULT_DELIMITER);
        filter.Reset();
        AssertTermEquals("The", filter, 1.0F);
        AssertTermEquals("quick", filter, 0.1F);
        AssertTermEquals("red", filter, 0.2F);
        AssertTermEquals("fox", filter, 0.3F);
        AssertTermEquals("jumped", filter, 0.4F);
        AssertTermEquals("over", filter, 1.0F);
        AssertTermEquals("the", filter, 1.0F);
        AssertTermEquals("lazy", filter, 0.5F);
        AssertTermEquals("brown", filter, 0.6F);
        AssertTermEquals("dogs", filter, 0.6F);
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, float expectedBoost)
    {
        CharTermAttribute termAtt = stream.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        BoostAttribute boostAtt = stream.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        float actualBoost = boostAtt.GetBoost();
        AssertTrue(actualBoost + " does not equal: " + expectedBoost, actualBoost == expectedBoost);
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, CharTermAttribute termAtt, BoostAttribute boostAtt, float expectedBoost)
    {
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        float actualBoost = boostAtt.GetBoost();
        AssertTrue(actualBoost + " does not equal: " + expectedBoost, actualBoost == expectedBoost);
    }
}