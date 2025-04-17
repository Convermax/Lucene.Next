using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Tests.Analysis;
public sealed class CannedTokenStream : TokenStream
{
    private readonly Token[] tokens;
    private int upto = 0;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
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
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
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
            tokens[upto++].CopyTo((Token)(offsetAtt));
            return true;
        }
        else
        {
            return false;
        }
    }
}