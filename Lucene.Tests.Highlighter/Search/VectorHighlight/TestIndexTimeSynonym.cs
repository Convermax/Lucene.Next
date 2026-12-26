using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Util;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;

namespace Lucene.Search.VectorHighlight;

public class TestIndexTimeSynonym : AbstractTestCase
{
    public virtual void TestFieldTermStackIndex1wSearch1term()
    {
        MakeIndex1w();

        FieldQuery fq = new FieldQuery(Tq("Mac"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("Mac(11,20,3)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex1wSearch2terms()
    {
        MakeIndex1w();

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(Tq("Mac"), Occur.Should);
        bq.Add(Tq("MacBook"), Occur.Should);
        FieldQuery fq = new FieldQuery(bq.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        TermInfo ti = stack.Pop();
        AssertEquals("Mac(11,20,3)", ti.ToString());
        AssertEquals("MacBook(11,20,3)", ti.Next.ToString());
        AssertSame(ti, ti.Next.Next);
    }

    public virtual void TestFieldTermStackIndex1w2wSearch1term()
    {
        MakeIndex1w2w();

        FieldQuery fq = new FieldQuery(Tq("pc"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("pc(3,5,1)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex1w2wSearch1phrase()
    {
        MakeIndex1w2w();

        FieldQuery fq = new FieldQuery(PqF("personal", "computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(2, stack.termList.Count);
        AssertEquals("personal(3,5,1)", stack.Pop().ToString());
        AssertEquals("computer(3,5,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex1w2wSearch1partial()
    {
        MakeIndex1w2w();

        FieldQuery fq = new FieldQuery(Tq("computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("computer(3,5,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex1w2wSearch1term1phrase()
    {
        MakeIndex1w2w();

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(Tq("pc"), Occur.Should);
        bq.Add(PqF("personal", "computer"), Occur.Should);
        FieldQuery fq = new FieldQuery(bq.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(2, stack.termList.Count);
        TermInfo ti = stack.Pop();
        AssertEquals("pc(3,5,1)", ti.ToString());
        AssertEquals("personal(3,5,1)", ti.Next.ToString());
        AssertSame(ti, ti.Next.Next);
        AssertEquals("computer(3,5,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex2w1wSearch1term()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(Tq("pc"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("pc(3,20,1)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex2w1wSearch1phrase()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(PqF("personal", "computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(2, stack.termList.Count);
        AssertEquals("personal(3,20,1)", stack.Pop().ToString());
        AssertEquals("computer(3,20,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex2w1wSearch1partial()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(Tq("computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(1, stack.termList.Count);
        AssertEquals("computer(3,20,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldTermStackIndex2w1wSearch1term1phrase()
    {
        MakeIndex2w1w();

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(Tq("pc"), Occur.Should);
        bq.Add(PqF("personal", "computer"), Occur.Should);
        FieldQuery fq = new FieldQuery(bq.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        AssertEquals(2, stack.termList.Count);
        TermInfo ti = stack.Pop();
        AssertEquals("pc(3,20,1)", ti.ToString());
        AssertEquals("personal(3,20,1)", ti.Next.ToString());
        AssertSame(ti, ti.Next.Next);
        AssertEquals("computer(3,20,2)", stack.Pop().ToString());
    }

    public virtual void TestFieldPhraseListIndex1w2wSearch1phrase()
    {
        MakeIndex1w2w();

        FieldQuery fq = new FieldQuery(PqF("personal", "computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("personalcomputer(1.0)((3,5))", fpl.phraseList[0].ToString());
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(5, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex1w2wSearch1partial()
    {
        MakeIndex1w2w();

        FieldQuery fq = new FieldQuery(Tq("computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("computer(1.0)((3,5))", fpl.phraseList[0].ToString());
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(5, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex1w2wSearch1term1phrase()
    {
        MakeIndex1w2w();

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(Tq("pc"), Occur.Should);
        bq.Add(PqF("personal", "computer"), Occur.Should);
        FieldQuery fq = new FieldQuery(bq.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertTrue(fpl.phraseList[0].ToString().IndexOf("(1.0)((3,5))") > 0);
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(5, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex2w1wSearch1term()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(Tq("pc"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("pc(1.0)((3,20))", fpl.phraseList[0].ToString());
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(20, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex2w1wSearch1phrase()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(PqF("personal", "computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("personalcomputer(1.0)((3,20))", fpl.phraseList[0].ToString());
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(20, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex2w1wSearch1partial()
    {
        MakeIndex2w1w();

        FieldQuery fq = new FieldQuery(Tq("computer"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertEquals("computer(1.0)((3,20))", fpl.phraseList[0].ToString());
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(20, fpl.phraseList[0].EndOffset);
    }

    public virtual void TestFieldPhraseListIndex2w1wSearch1term1phrase()
    {
        MakeIndex2w1w();

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(Tq("pc"), Occur.Should);
        bq.Add(PqF("personal", "computer"), Occur.Should);
        FieldQuery fq = new FieldQuery(bq.Build(), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        AssertEquals(1, fpl.phraseList.Count);
        AssertTrue(fpl.phraseList[0].ToString().IndexOf("(1.0)((3,20))") > 0);
        AssertEquals(3, fpl.phraseList[0].StartOffset);
        AssertEquals(20, fpl.phraseList[0].EndOffset);
    }

    private void MakeIndex1w()
    {
        //           11111111112
        // 012345678901234567890
        // I'll buy a Macintosh
        //            Mac
        //            MacBook
        // 0    1   2 3
        MakeSynonymIndex("I'll buy a Macintosh", T("I'll", 0, 4), T("buy", 5, 8), T("a", 9, 10), T("Macintosh", 11, 20), T("Mac", 11, 20, 0), T("MacBook", 11, 20, 0));
    }

    private void MakeIndex1w2w()
    {
        //           1111111
        // 01234567890123456
        // My pc was broken
        //    personal computer
        // 0  1  2   3
        MakeSynonymIndex("My pc was broken", T("My", 0, 2), T("pc", 3, 5), T("personal", 3, 5, 0), T("computer", 3, 5), T("was", 6, 9), T("broken", 10, 16));
    }

    private void MakeIndex2w1w()
    {
        //           1111111111222222222233
        // 01234567890123456789012345678901
        // My personal computer was broken
        //    pc
        // 0  1        2        3   4
        MakeSynonymIndex("My personal computer was broken", T("My", 0, 2), T("personal", 3, 20), T("pc", 3, 20, 0), T("computer", 3, 20), T("was", 21, 24), T("broken", 25, 31));
    }

    internal virtual void MakeSynonymIndex(string value, params Token[] tokens)
    {
        Analyzer analyzer = new TokenArrayAnalyzer(tokens);
        Make1dmfIndex(analyzer, value);
    }

    public static Token T(string text, int startOffset, int endOffset)
    {
        return T(text, startOffset, endOffset, 1);
    }

    public static Token T(string text, int startOffset, int endOffset, int positionIncrement)
    {
        Token token = new Token(text, startOffset, endOffset);
        token.PositionIncrement = positionIncrement;
        return token;
    }

    public sealed class TokenArrayAnalyzer : Analyzer
    {
        internal readonly Token[] tokens;

        public TokenArrayAnalyzer(params Token[] tokens)
        {
            this.tokens = tokens;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer ts = new AnonymousTokenizer(this);
            return new TokenStreamComponents(ts);
        }

        private sealed class AnonymousTokenizer : Tokenizer
        {
            private readonly TokenArrayAnalyzer pclass;
            internal readonly AttributeImpl reusableToken;
            internal int p = 0;

            internal AnonymousTokenizer(TokenArrayAnalyzer pclass) : base(Token.TokenAttributeFactory)
            {
                this.pclass = pclass;
                reusableToken = (AttributeImpl)AddAttribute<ICharTermAttribute>();
            }

            public override bool IncrementToken()
            {
                if (p >= pclass.tokens.Length)
                    return false;
                ClearAttributes();
                pclass.tokens[p++].CopyTo(reusableToken);
                return true;
            }

            public override void Reset()
            {
                base.Reset();
                this.p = 0;
            }
        }
    }
}
