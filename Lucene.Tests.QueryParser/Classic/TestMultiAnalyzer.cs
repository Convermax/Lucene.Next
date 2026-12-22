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

namespace Lucene.Queryparser.Classic;
public class TestMultiAnalyzer : BaseTokenStreamTestCase
{
    private int multiToken = 0;
    public virtual void DoTestMultiAnalyzer()
    {
        QueryParser qp = new QueryParser("", new MultiAnalyzer(this));
        // trivial, no multiple tokens:
        AssertEquals("foo", qp.Parse("foo").ToString());
        AssertEquals("foo", qp.Parse("\"foo\"").ToString());
        AssertEquals("foo foobar", qp.Parse("foo foobar").ToString());
        AssertEquals("\"foo foobar\"", qp.Parse("\"foo foobar\"").ToString());
        AssertEquals("\"foo foobar blah\"", qp.Parse("\"foo foobar blah\"").ToString());
        // two tokens at the same position:
        AssertEquals("Synonym(multi multi2) foo", qp.Parse("multi foo").ToString());
        AssertEquals("foo Synonym(multi multi2)", qp.Parse("foo multi").ToString());
        AssertEquals("Synonym(multi multi2) Synonym(multi multi2)", qp.Parse("multi multi").ToString());
        AssertEquals("+(foo Synonym(multi multi2)) +(bar Synonym(multi multi2))", qp.Parse("+(foo multi) +(bar multi)").ToString());
        AssertEquals("+(foo Synonym(multi multi2)) field:\"bar (multi multi2)\"", qp.Parse("+(foo multi) field:\"bar multi\"").ToString());
        // phrases:
        AssertEquals("\"(multi multi2) foo\"", qp.Parse("\"multi foo\"").ToString());
        AssertEquals("\"foo (multi multi2)\"", qp.Parse("\"foo multi\"").ToString());
        AssertEquals("\"foo (multi multi2) foobar (multi multi2)\"", qp.Parse("\"foo multi foobar multi\"").ToString());
        // fields:
        AssertEquals("Synonym(field:multi field:multi2) field:foo", qp.Parse("field:multi field:foo").ToString());
        AssertEquals("field:\"(multi multi2) foo\"", qp.Parse("field:\"multi foo\"").ToString());
        // three tokens at one position:
        AssertEquals("Synonym(multi2 multi3 triplemulti)", qp.Parse("triplemulti").ToString());
        AssertEquals("foo Synonym(multi2 multi3 triplemulti) foobar", qp.Parse("foo triplemulti foobar").ToString());
        // phrase with non-default slop:
        AssertEquals("\"(multi multi2) foo\"~10", qp.Parse("\"multi foo\"~10").ToString());
        // phrase with non-default boost:
        AssertEquals("(\"(multi multi2) foo\")^2.0", qp.Parse("\"multi foo\"^2").ToString());
        // phrase after changing default slop
        qp.SetPhraseSlop(99);
        AssertEquals("\"(multi multi2) foo\"~99 bar", qp.Parse("\"multi foo\" bar").ToString());
        AssertEquals("\"(multi multi2) foo\"~99 \"foo bar\"~2", qp.Parse("\"multi foo\" \"foo bar\"~2").ToString());
        qp.SetPhraseSlop(0);
        // non-default operator:
        qp.SetDefaultOperator(QueryParserBase.AND_OPERATOR);
        AssertEquals("+Synonym(multi multi2) +foo", qp.Parse("multi foo").ToString());
    }

    public virtual void TestMultiAnalyzerWithSubclassOfQueryParser()
    {
        DumbQueryParser qp = new DumbQueryParser("", new MultiAnalyzer(this));
        // modified default slop
        qp.SetPhraseSlop(99);
        // direct call to (super's) getFieldQuery to demonstrate difference
        // between phrase and multiphrase with modified default slop
        AssertEquals("\"foo bar\"~99", qp.GetSuperFieldQuery("", "foo bar", true).ToString());
        AssertEquals("\"(multi multi2) bar\"~99", qp.GetSuperFieldQuery("", "multi bar", true).ToString());
        // ask subclass to parse phrase with modified default slop
        AssertEquals("\"(multi multi2) foo\"~99 bar", qp.Parse("\"multi foo\" bar").ToString());
    }

    public virtual void TestPosIncrementAnalyzer()
    {
        QueryParser qp = new QueryParser("", new PosIncrementAnalyzer());
        AssertEquals("quick brown", qp.Parse("the quick brown").ToString());
        AssertEquals("quick brown fox", qp.Parse("the quick brown fox").ToString());
    }

    /// <summary>
    /// Expands "multi" to "multi" and "multi2", both at the same position, and expands "triplemulti"
    /// to "triplemulti", "multi3", and "multi2".
    /// </summary>
    private class MultiAnalyzer : Analyzer
    {
        private readonly TestMultiAnalyzer pclass;
        public MultiAnalyzer(TestMultiAnalyzer pclass)
        {
            this.pclass = pclass;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(result, new TestFilter(pclass, result));
        }
    }

    private sealed class TestFilter : TokenFilter
    {
        private string prevType;
        private int prevStartOffset;
        private int prevEndOffset;
        private readonly CharTermAttribute termAtt;
        private readonly PositionIncrementAttribute posIncrAtt;
        private readonly OffsetAttribute offsetAtt;
        private readonly TypeAttribute typeAtt;
        private readonly TestMultiAnalyzer pclass;
        public TestFilter(TestMultiAnalyzer pclass, TokenStream @in) : base(@in)
        {
            this.pclass = pclass;
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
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

    private sealed class TestPosIncrementFilter : TokenFilter
    {
        internal CharTermAttribute termAtt;
        internal PositionIncrementAttribute posIncrAtt;
        public TestPosIncrementFilter(TokenStream @in) : base(@in)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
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

    /// <summary>
    /// a very simple subclass of QueryParser
    /// </summary>
    private sealed class DumbQueryParser : QueryParser
    {
        public DumbQueryParser(string f, Analyzer a) : base(f, a)
        {
        }

        /// <summary>
        /// expose super's version
        /// </summary>
        public Query GetSuperFieldQuery(string f, string t, bool quoted)
        {
            return base.GetFieldQuery(f, t, quoted);
        }

        /// <summary>
        /// wrap super's version
        /// </summary>
        protected override Query GetFieldQuery(string f, string t, bool quoted)
        {
            return new DumbQueryWrapper(GetSuperFieldQuery(f, t, quoted));
        }
    }

    /// <summary>
    /// A very simple wrapper to prevent instanceof checks but uses the toString of the query it wraps.
    /// </summary>
    private sealed class DumbQueryWrapper : Query
    {
        private Query q;
        public DumbQueryWrapper(Query q)
        {
            this.q = Objects.RequireNonNull(q);
        }

        public override string ToString(string f)
        {
            return q.ToString(f);
        }

        public override void Visit(QueryVisitor visitor)
        {
            q.Visit(visitor);
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && Objects.Equals(q, ((DumbQueryWrapper)(other)).q);
        }

        public override int GetHashCode()
        {
            return ClassHash() & q.GetHashCode();
        }
    }
}