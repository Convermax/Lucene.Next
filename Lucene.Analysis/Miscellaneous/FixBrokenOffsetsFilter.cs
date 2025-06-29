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

namespace Lucene.Analysis.Miscellaneous;
[Obsolete("Obsolete")]
public sealed class FixBrokenOffsetsFilter : TokenFilter
{
    private int lastStartOffset;
    private readonly OffsetAttribute offsetAtt;
    public FixBrokenOffsetsFilter(TokenStream @in) : base(@in)
    {
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken() == false)
        {
            return false;
        }

        FixOffsets();
        return true;
    }

    public override void End()
    {
        base.End();
        FixOffsets();
    }

    public override void Reset()
    {
        base.Reset();
        lastStartOffset = 0;
    }

    private void FixOffsets()
    {
        int startOffset = offsetAtt.StartOffset();
        int endOffset = offsetAtt.EndOffset();
        if (startOffset < lastStartOffset)
        {
            startOffset = lastStartOffset;
        }

        if (endOffset < startOffset)
        {
            endOffset = startOffset;
        }

        offsetAtt.SetOffset(startOffset, endOffset);
        lastStartOffset = startOffset;
    }
}