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

namespace Lucene.Analysis.Miscellaneous;
public sealed class LimitTokenOffsetFilter : TokenFilter
{
    private readonly OffsetAttribute offsetAttrib;
    private int maxStartOffset;
    private readonly bool consumeAllTokens;
    // some day we may limit by end offset too but no need right now
    /// <summary>
    /// Lets all tokens pass through until it sees one with a start offset &lt;= {@code maxStartOffset}
    /// which won't pass and ends the stream. It won't consume any tokens afterwards.
    /// </summary>
    /// <param name = "maxStartOffset">the maximum start offset allowed</param>
    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset) : this(input, maxStartOffset, false)
    {
        offsetAttrib = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
    }

    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset, bool consumeAllTokens) : base(input)
    {
        if (maxStartOffset < 0)
        {
            throw new ArgumentException("maxStartOffset must be >= zero");
        }

        this.maxStartOffset = maxStartOffset;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        if (offsetAttrib.StartOffset() <= maxStartOffset)
        {
            return true;
        }

        if (consumeAllTokens)
        {
            while (input.IncrementToken())
            {
            }
        }

        return false;
    }
}