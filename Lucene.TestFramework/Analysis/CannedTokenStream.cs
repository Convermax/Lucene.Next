using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Tests.Analysis;

public sealed class CannedTokenStream : TokenStream
{
    private readonly Token[] tokens;
    private int upto = 0;
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly int finalOffset;
    private readonly int finalPosInc;
    public CannedTokenStream(params Token[] tokens) : this(0, 0, tokens)
    {
    }

    /// <summary>
    /// If you want trailing holes, pass a non-zero finalPosInc.
    /// </summary>
    public CannedTokenStream(int finalPosInc, int finalOffset, params Token[] tokens) : base(Token.TOKEN_ATTRIBUTE_FACTORY)
    {
        this.tokens = tokens;
        this.finalOffset = finalOffset;
        this.finalPosInc = finalPosInc;
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(finalPosInc);
        offsetAtt.SetOffset(finalOffset, finalOffset);
    }

    public override void Reset()
    {
        upto = 0;
        base.Reset();
    }

    public override bool IncrementToken()
    {
        if (upto < tokens.Length)
        {
            ClearAttributes();
            // NOTE: this looks weird, casting offsetAtt to Token, but because we are using the Token
            // class's AttributeFactory, all attributes are
            // in fact backed by the Token class, so we just copy the current token into our Token:
            tokens[upto++].CopyTo((Token)offsetAtt);
            return true;
        }
        else
        {
            return false;
        }
    }
}
