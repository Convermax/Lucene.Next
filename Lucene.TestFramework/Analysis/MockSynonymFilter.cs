using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public class MockSynonymFilter : TokenFilter
{
    internal CharTermAttribute termAtt;
    internal PositionIncrementAttribute posIncAtt;
    internal OffsetAttribute offsetAtt;
    internal PositionLengthAttribute posLenAtt;
    internal TypeAttribute typeAtt;
    internal IList<AttributeSource> tokenQueue = new List<AttributeSource>();
    internal bool endOfInput = false;
    public MockSynonymFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posLenAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
    }

    public override void Reset()
    {
        base.Reset();
        tokenQueue.Clear();
        endOfInput = false;
    }

    public override bool IncrementToken()
    {
        if (tokenQueue.Count > 0)
        {
            tokenQueue.Remove(0).CopyTo(this);
            return true;
        }

        if (endOfInput == false && input.IncrementToken())
        {
            if (termAtt.ToString().Equals("dogs"))
            {
                AddSynonymAndRestoreOrigToken("dog", 1, offsetAtt.EndOffset());
            }
            else if (termAtt.ToString().Equals("guinea"))
            {
                AttributeSource firstSavedToken = CloneAttributes();
                if (input.IncrementToken())
                {
                    if (termAtt.ToString().Equals("pig"))
                    {
                        AttributeSource secondSavedToken = CloneAttributes();
                        int secondEndOffset = offsetAtt.EndOffset();
                        firstSavedToken.CopyTo(this);
                        AddSynonym("cavy", 2, secondEndOffset);
                        tokenQueue.Add(secondSavedToken);
                    }
                    else if (termAtt.ToString().Equals("dogs"))
                    {
                        tokenQueue.Add(CloneAttributes());
                        AddSynonym("dog", 1, offsetAtt.EndOffset());
                    }
                }
                else
                {
                    endOfInput = true;
                }

                firstSavedToken.CopyTo(this);
            }

            return true;
        }
        else
        {
            endOfInput = true;
            return false;
        }
    }

    private void AddSynonym(string synonymText, int posLen, int endOffset)
    {
        termAtt.SetEmpty().Append(synonymText);
        posIncAtt.SetPositionIncrement(0);
        posLenAtt.SetPositionLength(posLen);
        offsetAtt.SetOffset(offsetAtt.StartOffset(), endOffset);
        typeAtt.SetType("SYNONYM");
        tokenQueue.Add(CloneAttributes());
    }

    private void AddSynonymAndRestoreOrigToken(string synonymText, int posLen, int endOffset)
    {
        AttributeSource origToken = CloneAttributes();
        AddSynonym(synonymText, posLen, endOffset);
        origToken.CopyTo(this);
    }
}
