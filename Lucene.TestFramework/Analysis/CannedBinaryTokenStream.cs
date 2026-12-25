using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class CannedBinaryTokenStream : TokenStream
{
    /// <summary>
    /// Represents a binary token.
    /// </summary>
    public sealed class BinaryToken
    {
        internal BytesRef term;
        internal int posInc;
        internal int posLen;
        internal int startOffset;
        internal int endOffset;
        public BinaryToken(BytesRef term)
        {
            this.term = term;
            this.posInc = 1;
            this.posLen = 1;
        }

        public BinaryToken(BytesRef term, int posInc, int posLen)
        {
            this.term = term;
            this.posInc = posInc;
            this.posLen = posLen;
        }
    }

    private readonly BinaryToken[] tokens;
    private int upto = 0;
    private readonly IBytesTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly IPositionLengthAttribute posLengthAtt;
    private readonly IOffsetAttribute offsetAtt;
    public CannedBinaryTokenStream(params BinaryToken[] tokens) : base(Token.TOKEN_ATTRIBUTE_FACTORY)
    {
        this.tokens = tokens;
        if (Asserts.Enabled && !(termAtt == GetAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute))))
            throw new InvalidOperationException("termAtt==GetAttribute(typeof(TermToBytesRefAttribute))");
        termAtt = AddAttribute<IBytesTermAttribute>(typeof(IBytesTermAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLengthAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
    }

    public override bool IncrementToken()
    {
        if (upto < tokens.Length)
        {
            BinaryToken token = tokens[upto++];
            // TODO: can we just capture/restoreState so
            // we get all attrs...?
            ClearAttributes();
            termAtt.SetBytesRef(token.term);
            posIncrAtt.SetPositionIncrement(token.posInc);
            posLengthAtt.SetPositionLength(token.posLen);
            offsetAtt.SetOffset(token.startOffset, token.endOffset);
            return true;
        }
        else
        {
            return false;
        }
    }
}
