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

namespace Lucene.Queries.Spans;
internal class SpanPositionQueue : PriorityQueue<Spans>
{
    internal SpanPositionQueue(int maxSize) : base(maxSize)
    {
    }

    protected override bool LessThan(Spans s1, Spans s2)
    {
        int start1 = s1.StartPosition();
        int start2 = s2.StartPosition();
        return (start1 < start2) ? true : (start1 == start2) ? s1.EndPosition() < s2.EndPosition() : false;
    }
}