using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Search;
internal class AssertingLeafCollector : FilterLeafCollector
{
    private readonly int min;
    private readonly int max;
    private int lastCollected = -1;
    private bool finishCalled;
    internal AssertingLeafCollector(LeafCollector collector, int min, int max) : base(collector)
    {
        this.min = min;
        this.max = max;
    }

    public override void SetScorer(Scorable scorer)
    {
        base.SetScorer(AssertingScorable.Wrap(scorer));
    }

    public virtual void Collect(DocIdStream stream)
    {
        @in.Collect(new AssertingDocIdStream(stream));
    }

    public override void Collect(int doc)
    {
        @in.Collect(doc);
        lastCollected = doc;
    }

    public virtual DocIdSetIterator CompetitiveIterator()
    {
        DocIdSetIterator @in = this.@in.CompetitiveIterator();
        if (@in == null)
        {
            return null;
        }

        return new AnonymousDocIdSetIterator(this);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int NextDoc()
        {
            return this.pclass.@in.NextDoc();
        }

        public override int DocID()
        {
            return this.pclass.@in.DocID();
        }

        public override long Cost()
        {
            return this.pclass.@in.Cost();
        }

        public override int Advance(int target)
        {
            return this.pclass.@in.Advance(target);
        }

        private readonly AssertingLeafCollector pclass;
        public AnonymousDocIdSetIterator(AssertingLeafCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    public override void Finish()
    {
        finishCalled = true;
        base.Finish();
    }

    private class AssertingDocIdStream : DocIdStream
    {
        private readonly DocIdStream stream;
        private bool consumed;
        internal AssertingDocIdStream(DocIdStream stream)
        {
            this.stream = stream;
        }

        public override void ForEach(CheckedIntConsumer<System.IO.IOException> consumer)
        {
            stream.ForEach(((doc) =>
            {
                consumer.Accept(doc);
                lastCollected = doc;
            }));
            consumed = true;
        }

        public override int Count()
        {
            int count = stream.Count();
            consumed = true;
            return count;
        }
    }
}