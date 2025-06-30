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

namespace Lucene.Queries.Spans;
internal abstract class ContainSpans : ConjunctionSpans
{
    internal Spans sourceSpans;
    internal Spans bigSpans;
    internal Spans littleSpans;
    internal ContainSpans(Spans bigSpans, Spans littleSpans, Spans sourceSpans) : base(DummyArrays.AsList(bigSpans, littleSpans))
    {
        this.bigSpans = Objects.RequireNonNull(bigSpans);
        this.littleSpans = Objects.RequireNonNull(littleSpans);
        this.sourceSpans = Objects.RequireNonNull(sourceSpans);
    }

    public override int StartPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : sourceSpans.StartPosition();
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : sourceSpans.EndPosition();
    }

    public override int Width()
    {
        return sourceSpans.Width();
    }

    public override void Collect(SpanCollector collector)
    {
        bigSpans.Collect(collector);
        littleSpans.Collect(collector);
    }
}