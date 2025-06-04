using Lucene.Index;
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

namespace Lucene.Search;
public class PositiveScoresOnlyCollector : FilterCollector
{
    public PositiveScoresOnlyCollector(Collector @in) : base(@in)
    {
    }

    public override LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return ScoreCachingWrappingScorer.Wrap(new AnonymousFilterLeafCollector(base.GetLeafCollector(context)));
    }

    private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
    {
        private Scorable scorer;

        public AnonymousFilterLeafCollector(LeafCollector @in) : base(@in)
        {
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            @in.SetScorer(scorer);
        }

        public override void Collect(int doc)
        {
            if (scorer.Score() > 0)
            {
                @in.Collect(doc);
            }
        }
    }
}