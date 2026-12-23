using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Tests.Search;
public class AssertingCollector : FilterCollector
{
    private bool weightSet = false;
    private int maxDoc = -1;
    private int previousLeafMaxDoc = 0;
    // public visibility for drill-sideways testing, since drill-sideways can't directly use
    // AssertingIndexSearcher
    // TODO: this is a pretty hacky workaround. It would be nice to rethink drill-sideways (for
    // multiple reasons) and move this back to pkg-private at some point
    public bool hasFinishedCollectingPreviousLeaf = true;
    /// <summary>
    /// Wrap the given collector in order to add assertions.
    /// </summary>
    public static AssertingCollector Wrap(Collector @in)
    {
        if (@in is AssertingCollector)
        {
            return (AssertingCollector)(@in);
        }

        return new AssertingCollector(@in);
    }

    private AssertingCollector(Collector @in) : base(@in)
    {
    }

    public override LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        if (Asserts.Enabled && !(weightSet))
            throw new InvalidOperationException("Set the weight first");
        if (Asserts.Enabled && !(context.docBase >= previousLeafMaxDoc))
            throw new InvalidOperationException("context.docBase>=previousLeafMaxDoc");
        previousLeafMaxDoc = context.docBase + context.Reader().MaxDoc();
        if (Asserts.Enabled && !(hasFinishedCollectingPreviousLeaf))
            throw new InvalidOperationException("hasFinishedCollectingPreviousLeaf");
        LeafCollector @in = base.GetLeafCollector(context);
        hasFinishedCollectingPreviousLeaf = false;
        int docBase = context.docBase;
        return new AnonymousAssertingLeafCollector(@in, 0, DocIdSetIterator.NO_MORE_DOCS, this, docBase);
    }

    private sealed class AnonymousAssertingLeafCollector : AssertingLeafCollector
    {
        public override void Collect(int doc)
        {
            // check that documents are scored in order globally,
            // not only per segment
            if (Asserts.Enabled && !(docBase + doc >= this.pclass.maxDoc))
                throw new InvalidOperationException("collection is not in order: current doc=" + (docBase + doc) + " while " + this.pclass.maxDoc + " has already been collected");
            base.Collect(doc);
            this.pclass.maxDoc = docBase + doc;
        }

        public override void Finish()
        {
            this.pclass.hasFinishedCollectingPreviousLeaf = true;
            base.Finish();
        }

        private readonly Lucene.Search.LeafCollector @in;
        private readonly int min;
        private readonly int max;
        private readonly AssertingCollector pclass;
        private readonly int docBase;
        public AnonymousAssertingLeafCollector(Lucene.Search.LeafCollector @in, int min, int max, AssertingCollector pclass, int docBase) : base(@in, min, max)
        {
            this.@in = @in;
            this.pclass = pclass;
            this.docBase = docBase;
        }
    }

    public override void SetWeight(Weight weight)
    {
        if (Asserts.Enabled && !(weightSet == false))
            throw new InvalidOperationException("Weight set twice");
        weightSet = true;
        if (Asserts.Enabled && !(weight != null))
            throw new InvalidOperationException("weight!=null");
        @in.SetWeight(weight);
    }
}