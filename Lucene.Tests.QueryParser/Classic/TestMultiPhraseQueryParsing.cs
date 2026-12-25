using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Classic;

public class TestMultiPhraseQueryParsing : LuceneTestCase
{
    private record TokenAndPos(string token, int pos)
    {
    }

    private class CannedAnalyzer : Analyzer
    {
        private readonly TokenAndPos[] tokens;
        public CannedAnalyzer(TokenAndPos[] tokens)
        {
            this.tokens = tokens;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new CannedTokenizer(tokens));
        }
    }

    private class CannedTokenizer : Tokenizer
    {
        private readonly TokenAndPos[] tokens;
        private int upto = 0;
        private int lastPos = 0;
        private readonly ICharTermAttribute termAtt;
        private readonly IPositionIncrementAttribute posIncrAtt;
        public CannedTokenizer(TokenAndPos[] tokens) : base()
        {
            this.tokens = tokens;
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            ClearAttributes();
            if (upto < tokens.Length)
            {
                TokenAndPos token = tokens[upto++];
                termAtt.SetEmpty();
                termAtt.Append(token.token);
                posIncrAtt.SetPositionIncrement(token.pos - lastPos);
                lastPos = token.pos;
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
            this.upto = 0;
            this.lastPos = 0;
        }
    }

    public virtual void DoTestMultiPhraseQueryParsing()
    {
        TokenAndPos[] INCR_0_QUERY_TOKENS_AND = new TokenAndPos[]
        {
            new TokenAndPos("a", 0),
            new TokenAndPos("1", 0),
            new TokenAndPos("b", 1),
            new TokenAndPos("1", 1),
            new TokenAndPos("c", 2)
        };
        QueryParser qp = new QueryParser("field", new CannedAnalyzer(INCR_0_QUERY_TOKENS_AND));
        Query q = qp.Parse("\"this text is actually ignored\"");
        AssertTrue("wrong query type!", q is MultiPhraseQuery);
        MultiPhraseQuery.Builder multiPhraseQueryBuilder = new MultiPhraseQuery.Builder();
        multiPhraseQueryBuilder.Add(new Term[] { new Term("field", "a"), new Term("field", "1") }, -1);
        multiPhraseQueryBuilder.Add(new Term[] { new Term("field", "b"), new Term("field", "1") }, 0);
        multiPhraseQueryBuilder.Add(new Term[] { new Term("field", "c") }, 1);
        AssertEquals(multiPhraseQueryBuilder.Build(), q);
    }
}
