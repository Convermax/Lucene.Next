using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Flexible.Standard;

public class TestMultiAnalyzerQPHelper : LuceneTestCase
{
    private int multiToken = 0;
    public virtual void TestMultiAnalyzer()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new MultiAnalyzer());
        // trivial, no multiple tokens:
        AssertEquals("foo", qp.Parse("foo", "").ToString());
        AssertEquals("foo", qp.Parse("\"foo\"", "").ToString());
        AssertEquals("foo foobar", qp.Parse("foo foobar", "").ToString());
        AssertEquals("\"foo foobar\"", qp.Parse("\"foo foobar\"", "").ToString());
        AssertEquals("\"foo foobar blah\"", qp.Parse("\"foo foobar blah\"", "").ToString());
        // two tokens at the same position:
        AssertEquals("(multi multi2) foo", qp.Parse("multi foo", "").ToString());
        AssertEquals("foo (multi multi2)", qp.Parse("foo multi", "").ToString());
        AssertEquals("(multi multi2) (multi multi2)", qp.Parse("multi multi", "").ToString());
        AssertEquals("+(foo (multi multi2)) +(bar (multi multi2))", qp.Parse("+(foo multi) +(bar multi)", "").ToString());
        AssertEquals("+(foo (multi multi2)) field:\"bar (multi multi2)\"", qp.Parse("+(foo multi) field:\"bar multi\"", "").ToString());
        // phrases:
        AssertEquals("\"(multi multi2) foo\"", qp.Parse("\"multi foo\"", "").ToString());
        AssertEquals("\"foo (multi multi2)\"", qp.Parse("\"foo multi\"", "").ToString());
        AssertEquals("\"foo (multi multi2) foobar (multi multi2)\"", qp.Parse("\"foo multi foobar multi\"", "").ToString());
        // fields:
        AssertEquals("(field:multi field:multi2) field:foo", qp.Parse("field:multi field:foo", "").ToString());
        AssertEquals("field:\"(multi multi2) foo\"", qp.Parse("field:\"multi foo\"", "").ToString());
        // three tokens at one position:
        AssertEquals("triplemulti multi3 multi2", qp.Parse("triplemulti", "").ToString());
        AssertEquals("foo (triplemulti multi3 multi2) foobar", qp.Parse("foo triplemulti foobar", "").ToString());
        // phrase with non-default slop:
        AssertEquals("\"(multi multi2) foo\"~10", qp.Parse("\"multi foo\"~10", "").ToString());
        // phrase with non-default boost:
        AssertEquals("(\"(multi multi2) foo\")^2.0", qp.Parse("\"multi foo\"^2", "").ToString());
        // phrase after changing default slop
        qp.SetPhraseSlop(99);
        AssertEquals("\"(multi multi2) foo\"~99 bar", qp.Parse("\"multi foo\" bar", "").ToString());
        AssertEquals("\"(multi multi2) foo\"~99 \"foo bar\"~2", qp.Parse("\"multi foo\" \"foo bar\"~2", "").ToString());
        qp.SetPhraseSlop(0);
        // non-default operator:
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        AssertEquals("+(multi multi2) +foo", qp.Parse("multi foo", "").ToString());
    }

    public virtual void TestPosIncrementAnalyzer()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.SetAnalyzer(new PosIncrementAnalyzer());
        AssertEquals("quick brown", qp.Parse("the quick brown", "").ToString());
        AssertEquals("\"? quick brown\"", qp.Parse("\"the quick brown\"", "").ToString());
        AssertEquals("quick brown fox", qp.Parse("the quick brown fox", "").ToString());
        AssertEquals("\"? quick brown fox\"", qp.Parse("\"the quick brown fox\"", "").ToString());
    }

    /// <summary>
    /// Expands "multi" to "multi" and "multi2", both at the same position, and expands "triplemulti"
    /// to "triplemulti", "multi3", and "multi2".
    /// </summary>
    private class MultiAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(result, new TestFilter(result));
        }
    }

    private sealed class TestFilter : TokenFilter
    {
        private string prevType;
        private int prevStartOffset;
        private int prevEndOffset;
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly PositionIncrementAttribute posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
        private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
        private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
        public TestFilter(TokenStream @in) : base(@in)
        {
        }

        public override bool IncrementToken()
        {
            if (this.pclass.multiToken > 0)
            {
                termAtt.SetEmpty().Append("multi" + (this.pclass.multiToken + 1));
                offsetAtt.SetOffset(prevStartOffset, prevEndOffset);
                typeAtt.SetType(prevType);
                posIncrAtt.SetPositionIncrement(0);
                this.pclass.multiToken--;
                return true;
            }
            else
            {
                bool next = input.IncrementToken();
                if (!next)
                {
                    return false;
                }

                prevType = typeAtt.Type();
                prevStartOffset = offsetAtt.StartOffset();
                prevEndOffset = offsetAtt.EndOffset();
                string text = termAtt.ToString();
                if (text.Equals("triplemulti"))
                {
                    this.pclass.multiToken = 2;
                    return true;
                }
                else if (text.Equals("multi"))
                {
                    this.pclass.multiToken = 1;
                    return true;
                }
                else
                {
                    return true;
                }
            }
        }

        public override void Reset()
        {
            base.Reset();
            this.prevType = null;
            this.prevStartOffset = 0;
            this.prevEndOffset = 0;
        }

        private readonly TestMultiAnalyzerQPHelper pclass;
    }

    /// <summary>
    /// Analyzes "the quick brown" as: quick(incr=2) brown(incr=1). Does not work correctly for input
    /// other than "the quick brown ...".
    /// </summary>
    private class PosIncrementAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(result, new TestPosIncrementFilter(result));
        }
    }

    private class TestPosIncrementFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly PositionIncrementAttribute posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
        public TestPosIncrementFilter(TokenStream @in) : base(@in)
        {
        }

        public override bool IncrementToken()
        {
            while (input.IncrementToken())
            {
                if (termAtt.ToString().Equals("the"))
                {
                }
                else if (termAtt.ToString().Equals("quick"))
                {
                    posIncrAtt.SetPositionIncrement(2);
                    return true;
                }
                else
                {
                    posIncrAtt.SetPositionIncrement(1);
                    return true;
                }
            }

            return false;
        }
    }
}
