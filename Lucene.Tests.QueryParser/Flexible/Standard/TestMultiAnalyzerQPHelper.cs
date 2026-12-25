using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Standard;

public class TestMultiAnalyzerQPHelper : LuceneTestCase
{
    private int multiToken = 0;
    public virtual void TestMultiAnalyzer()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.Analyzer = new MultiAnalyzer(this);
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
        qp.PhraseSlop = 99;
        AssertEquals("\"(multi multi2) foo\"~99 bar", qp.Parse("\"multi foo\" bar", "").ToString());
        AssertEquals("\"(multi multi2) foo\"~99 \"foo bar\"~2", qp.Parse("\"multi foo\" \"foo bar\"~2", "").ToString());
        qp.PhraseSlop = 0;
        // non-default operator:
        qp.DefaultOperator = StandardQueryConfigHandler.Operator.And;
        AssertEquals("+(multi multi2) +foo", qp.Parse("multi foo", "").ToString());
    }

    public virtual void TestPosIncrementAnalyzer()
    {
        StandardQueryParser qp = new StandardQueryParser();
        qp.Analyzer = new PosIncrementAnalyzer();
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
        private readonly TestMultiAnalyzerQPHelper pclass;

        public MultiAnalyzer(TestMultiAnalyzerQPHelper pclass)
        {
            this.pclass = pclass;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Whitespace, true);
            return new TokenStreamComponents(result, new TestFilter(pclass, result));
        }
    }

    private sealed class TestFilter : TokenFilter
    {
        private string prevType;
        private int prevStartOffset;
        private int prevEndOffset;
        private readonly ICharTermAttribute termAtt;
        private readonly IPositionIncrementAttribute posIncrAtt;
        private readonly IOffsetAttribute offsetAtt;
        private readonly ITypeAttribute typeAtt;
        public TestFilter(TestMultiAnalyzerQPHelper pclass, TokenStream @in) : base(@in)
        {
            this.pclass = pclass;
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
            typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        }

        public override bool IncrementToken()
        {
            if (this.pclass.multiToken > 0)
            {
                termAtt.SetEmpty().Append("multi" + (this.pclass.multiToken + 1));
                offsetAtt.SetOffset(prevStartOffset, prevEndOffset);
                typeAtt.Type = prevType;
                posIncrAtt.PositionIncrement = 0;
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

                prevType = typeAtt.Type;
                prevStartOffset = offsetAtt.StartOffset;
                prevEndOffset = offsetAtt.EndOffset;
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
            Tokenizer result = new MockTokenizer(MockTokenizer.Whitespace, true);
            return new TokenStreamComponents(result, new TestPosIncrementFilter(result));
        }
    }

    private class TestPosIncrementFilter : TokenFilter
    {
        private readonly ICharTermAttribute termAtt;
        private readonly IPositionIncrementAttribute posIncrAtt;
        public TestPosIncrementFilter(TokenStream @in) : base(@in)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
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
                    posIncrAtt.PositionIncrement = 2;
                    return true;
                }
                else
                {
                    posIncrAtt.PositionIncrement = 1;
                    return true;
                }
            }

            return false;
        }
    }
}
