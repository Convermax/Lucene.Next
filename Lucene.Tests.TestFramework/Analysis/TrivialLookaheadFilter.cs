using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Tests.Analysis;

public sealed class TrivialLookaheadFilter : LookaheadTokenFilter<TrivialLookaheadFilter.TestPosition>
{
    private readonly ICharTermAttribute termAtt;
    private new readonly IPositionIncrementAttribute posIncAtt;
    private new readonly IOffsetAttribute offsetAtt;
    private int insertUpto;
    public class TestPosition : LookaheadTokenFilter.Position
    {
        private string fact;
        public virtual string GetFact()
        {
            return fact;
        }

        public virtual void SetFact(string fact)
        {
            this.fact = fact;
        }
    }

    internal TrivialLookaheadFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
    }

    protected override TestPosition NewPosition()
    {
        return new TestPosition();
    }

    public override bool IncrementToken()
    {
        // At the outset, getMaxPos is -1. So we'll peek. When we reach the end of the sentence and go
        // to the
        // first token of the next sentence, maxPos will be the prev sentence's end token, and we'll go
        // again.
        if (positions.GetMaxPos() < outputPos)
        {
            PeekSentence();
        }

        return NextToken();
    }

    public override void Reset()
    {
        base.Reset();
        insertUpto = -1;
    }

    protected override void AfterPosition()
    {
        if (insertUpto < outputPos)
        {
            InsertToken();
            // replace term with 'improved' term.
            ClearAttributes();
            termAtt.SetEmpty();
            posIncAtt.SetPositionIncrement(0);
            termAtt.Append(positions[outputPos].GetFact());
            offsetAtt.SetOffset(positions[outputPos].startOffset, positions[outputPos + 1].endOffset);
            insertUpto = outputPos;
        }
    }

    private void PeekSentence()
    {
        IList<string> facts = new List<string>();
        bool haveSentence = false;
        do
        {
            if (PeekToken())
            {
                string term = new string(termAtt.Buffer, 0, termAtt.Length);
                facts.Add(term + "-huh?");
                if (".".Equals(term))
                {
                    haveSentence = true;
                }
            }
            else
            {
                haveSentence = true;
            }
        }
        while (!haveSentence);
        // attach the (now disambiguated) analyzed tokens to the positions.
        for (int x = 0; x < facts.Count; x++)
        {
            // sentenceTokens is just relative to sentence, positions is absolute.
            positions[outputPos + x].SetFact(facts[x]);
        }
    }
}
