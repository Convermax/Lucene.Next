using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
internal sealed class PhraseQueue : PriorityQueue<PhrasePositions>
{
    internal PhraseQueue(int size) : base(size)
    {
    }

    protected override bool LessThan(PhrasePositions pp1, PhrasePositions pp2)
    {
        if (pp1.position == pp2.position)
            // same doc and pp.position, so decide by actual term positions.
            // rely on: pp.position == tp.position - offset.
            if (pp1.offset == pp2.offset)
            {
                return pp1.ord < pp2.ord;
            }
            else
            {
                return pp1.offset < pp2.offset;
            }
        else
        {
            return pp1.position < pp2.position;
        }
    }
}