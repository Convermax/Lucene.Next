using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;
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
    private readonly BytesTermAttribute termAtt;
    private readonly PositionIncrementAttribute posIncrAtt;
    private readonly PositionLengthAttribute posLengthAtt;
    private readonly OffsetAttribute offsetAtt;
    public CannedBinaryTokenStream(params BinaryToken[] tokens) : base(Token.TOKEN_ATTRIBUTE_FACTORY)
    {
        this.tokens = tokens;
        if (Asserts.Enabled && !(termAtt == GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute))))
            throw new InvalidOperationException("termAtt==GetAttribute(typeof(TermToBytesRefAttribute))");
        termAtt = AddAttribute<BytesTermAttribute>(typeof(BytesTermAttribute));
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLengthAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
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