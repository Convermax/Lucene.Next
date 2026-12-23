using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Search;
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

namespace Lucene.Tests.Search;
internal class AssertingLeafCollector : FilterLeafCollector
{
    private readonly int min;
    private readonly int max;
    private int lastCollected = -1;
    private bool finishCalled;
    private int[] docBuffer;
    private int batchCollectionDepth;
    private int streamGeneration;

    internal AssertingLeafCollector(LeafCollector collector, int min, int max) : base(collector)
    {
        this.min = min;
        this.max = max;
    }

    public override void SetScorer(Scorable scorer)
    {
        Scorable wrappedScorer = AssertingScorable.Wrap(scorer);
        if (wrappedScorer is Scorer wrappedScorerAsScorer)
        {
            base.SetScorer(new AnonymousFilterScorer(this, wrappedScorerAsScorer));
        }
        else
        {
            // Some bulk scorers install synthetic Scorables that are deliberately safe to score during
            // batching, so only iterator-backed Scorers get the batch-position assertion above.
            base.SetScorer(wrappedScorer);
        }
    }

    private sealed class AnonymousFilterScorer : FilterScorer
    {
        private readonly AssertingLeafCollector pclass;

        public AnonymousFilterScorer(AssertingLeafCollector pclass, Scorer @in) : base(@in)
        {
            this.pclass = pclass;
        }

        public override float Score()
        {
            if (Asserts.Enabled && !(this.pclass.batchCollectionDepth == 0))
                throw new InvalidOperationException("Scorable.score() must not be called inside collect(DocIdStream) or " + "collectRange() since the scorer is not positioned on individual " + "documents during batch collection");
            return base.Score();
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            @in.SetMinCompetitiveScore(minScore);
        }

        public override float GetMaxScore(int upTo)
        {
            return @in.GetMaxScore(upTo);
        }

        public override int AdvanceShallow(int target)
        {
            return @in.AdvanceShallow(target);
        }
    }

    public virtual void Collect(DocIdStream stream)
    {
        if (Lucene.Tests.Util.LuceneTestCase.Rarely())
        {
            if (docBuffer == null)
            {
                docBuffer = new int[32];
            }

            for (int count = stream.IntoArray(docBuffer); count != 0; count = stream.IntoArray(docBuffer))
            {
                for (int i = 0; i < count; ++i)
                {
                    Collect(docBuffer[i]);
                }
            }
        }
        else
        {
            batchCollectionDepth++;
            try
            {
                @in.Collect(new AssertingDocIdStream(this, stream, -1, lastCollected));
            }
            finally
            {
                batchCollectionDepth--;
                // The stream and its forks are no longer valid
                streamGeneration++;
            }
        }
    }

    public virtual void CollectRange(int min, int max)
    {
        if (Asserts.Enabled && !(min > lastCollected))
            throw new InvalidOperationException("min>lastCollected");
        if (Asserts.Enabled && !(max > min))
            throw new InvalidOperationException("max>min");
        if (Asserts.Enabled && !(min >= this.min))
            throw new InvalidOperationException("Out of range: " + min + " < " + this.min);
        if (Asserts.Enabled && !(max <= this.max))
            throw new InvalidOperationException("Out of range: " + (max - 1) + " >= " + this.max);
        batchCollectionDepth++;
        try
        {
            @in.CollectRange(min, max);
        }
        finally
        {
            batchCollectionDepth--;
        }

        lastCollected = max - 1;
    }

    public override void Collect(int doc)
    {
        if (Asserts.Enabled && !(doc > lastCollected))
            throw new InvalidOperationException("Out of order : " + lastCollected + " " + doc);
        if (Asserts.Enabled && !(doc >= min))
            throw new InvalidOperationException("Out of range: " + doc + " < " + min);
        if (Asserts.Enabled && !(doc < max))
            throw new InvalidOperationException("Out of range: " + doc + " >= " + max);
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

        return new AnonymousFilterDocIdSetIterator(@in, this);
    }

    private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
    {
        public override int NextDoc()
        {
            if (Asserts.Enabled && !(@in.DocID() < this.pclass.max))
                throw new InvalidOperationException("advancing beyond the end of the scored window: docID=" + @in.DocID() + ", max=" + this.pclass.max);
            return @in.NextDoc();
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(target <= this.pclass.max))
                throw new InvalidOperationException("advancing beyond the end of the scored window: target=" + target + ", max=" + this.pclass.max);
            return @in.Advance(target);
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(upTo <= this.pclass.max))
                throw new InvalidOperationException("advancing beyond the end of the scored window: upTo=" + upTo + ", max=" + this.pclass.max);
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(@in.DocID() >= upTo))
                throw new InvalidOperationException("@in.DocID()>=upTo");
        }

        public override int DocIDRunEnd()
        {
            if (Asserts.Enabled && !(DocID() != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(DocID() != NO_MORE_DOCS))
                throw new InvalidOperationException("DocID()!=NO_MORE_DOCS");
            int nextNonMatchingDocID = @in.DocIDRunEnd();
            if (Asserts.Enabled && !(nextNonMatchingDocID > DocID()))
                throw new InvalidOperationException("docIDRunEnd=" + nextNonMatchingDocID + ", docID=" + DocID());
            return nextNonMatchingDocID;
        }

        private readonly Lucene.Search.DocIdSetIterator @in;
        private readonly AssertingLeafCollector pclass;
        public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator @in, AssertingLeafCollector pclass) : base(@in)
        {
            this.pclass = pclass;
            this.@in = @in;
        }
    }

    public override void Finish()
    {
        if (Asserts.Enabled && !(finishCalled == false))
            throw new InvalidOperationException("finishCalled==false");
        finishCalled = true;
        base.Finish();
    }

    private class AssertingDocIdStream : DocIdStream
    {
        private readonly AssertingLeafCollector pclass;
        private readonly DocIdStream stream;
        private readonly int generation;
        private int lastUpTo;
        // Last doc returned by this stream. Tracked per stream rather than via lastCollected, since
        // forks return the same doc IDs as the stream they were forked from.
        private int lastDoc;

        internal AssertingDocIdStream(AssertingLeafCollector pclass, DocIdStream stream, int lastUpTo, int lastDoc)
        {
            this.pclass = pclass;
            this.stream = stream;
            this.generation = pclass.streamGeneration;
            this.lastUpTo = lastUpTo;
            this.lastDoc = lastDoc;
        }

        private void AssertValid()
        {
            if (Asserts.Enabled && !(generation == pclass.streamGeneration))
                throw new InvalidOperationException("DocIdStream used after the call to collect(DocIdStream) returned");
        }

        private void OnDoc(int doc)
        {
            if (Asserts.Enabled && !(doc > lastDoc))
                throw new InvalidOperationException("Out of order : " + lastDoc + " " + doc);
            if (Asserts.Enabled && !(doc >= pclass.min))
                throw new InvalidOperationException("Out of range: " + doc + " < " + pclass.min);
            if (Asserts.Enabled && !(doc < pclass.max))
                throw new InvalidOperationException("Out of range: " + doc + " >= " + pclass.max);
            lastDoc = doc;
            pclass.lastCollected = Math.Max(pclass.lastCollected, doc);
        }

        public override DocIdStream Fork()
        {
            AssertValid();
            if (Lucene.Tests.Util.LuceneTestCase.Rarely())
            {
                // Forking is optional, exercise callers' fallback path.
                return null;
            }

            DocIdStream fork = stream.Fork();
            if (fork == null)
            {
                return null;
            }

            return new AssertingDocIdStream(pclass, fork, lastUpTo, lastDoc);
        }

        public override void ForEach(IOIntConsumer consumer)
        {
            AssertValid();
            if (Asserts.Enabled && !(lastUpTo != DocIdSetIterator.NO_MORE_DOCS))
                throw new InvalidOperationException("exhausted");
            stream.ForEach(((doc) =>
            {
                OnDoc(doc);
                consumer(doc);
            }));
            lastUpTo = DocIdSetIterator.NO_MORE_DOCS;
            if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                throw new InvalidOperationException("stream.MayHaveRemaining()==false");
        }

        public override void ForEach(int upTo, IOIntConsumer consumer)
        {
            AssertValid();
            if (Asserts.Enabled && !(lastUpTo < upTo))
                throw new InvalidOperationException("upTo=" + upTo + " but previous upTo=" + lastUpTo);
            stream.ForEach(upTo, doc =>
            {
                if (Asserts.Enabled && !(doc < upTo))
                    throw new InvalidOperationException("Out of range: " + doc + " >= upTo=" + upTo);
                OnDoc(doc);
                consumer(doc);
            });
            lastUpTo = upTo;
            if (upTo == DocIdSetIterator.NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                    throw new InvalidOperationException("stream.MayHaveRemaining()==false");
            }
        }

        public override int Count()
        {
            AssertValid();
            if (Asserts.Enabled && !(lastUpTo != DocIdSetIterator.NO_MORE_DOCS))
                throw new InvalidOperationException("exhausted");
            int count = stream.Count();
            lastUpTo = DocIdSetIterator.NO_MORE_DOCS;
            if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                throw new InvalidOperationException("stream.MayHaveRemaining()==false");
            return count;
        }

        public override int Count(int upTo)
        {
            AssertValid();
            if (Asserts.Enabled && !(lastUpTo < upTo))
                throw new InvalidOperationException("upTo=" + upTo + " but previous upTo=" + lastUpTo);
            int count = stream.Count(upTo);
            lastUpTo = upTo;
            if (upTo == DocIdSetIterator.NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                    throw new InvalidOperationException("stream.MayHaveRemaining()==false");
            }

            return count;
        }

        public override int IntoArray(int[] array)
        {
            AssertValid();
            if (Asserts.Enabled && !(array.Length > 0))
                throw new InvalidOperationException("array.length>0");
            int count = stream.IntoArray(array);
            if (Asserts.Enabled && !(lastUpTo != DocIdSetIterator.NO_MORE_DOCS || count == 0))
                throw new InvalidOperationException("lastUpTo!=DocIdSetIterator.NO_MORE_DOCS||count==0");
            for (int i = 0; i < count; ++i)
            {
                OnDoc(array[i]);
            }

            if (count < array.Length)
            {
                lastUpTo = DocIdSetIterator.NO_MORE_DOCS;
                if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                    throw new InvalidOperationException("stream.MayHaveRemaining()==false");
            }
            else
            {
                lastUpTo = array[array.Length - 1] + 1;
            }

            return count;
        }

        public override int IntoArray(int upTo, int[] array)
        {
            AssertValid();
            if (Asserts.Enabled && !(array.Length > 0))
                throw new InvalidOperationException("array.length>0");
            if (Asserts.Enabled && !(lastUpTo <= upTo))
                throw new InvalidOperationException("upTo=" + upTo + " but previous upTo=" + lastUpTo);
            int count = stream.IntoArray(upTo, array);
            if (Asserts.Enabled && !(lastUpTo != upTo || count == 0))
                throw new InvalidOperationException("lastUpTo!=upTo||count==0");
            if (count != 0)
            {
                if (Asserts.Enabled && !(array[count - 1] < upTo))
                    throw new InvalidOperationException("array[count-1]<upTo");
            }

            for (int i = 0; i < count; ++i)
            {
                OnDoc(array[i]);
            }

            if (count < array.Length)
            {
                lastUpTo = upTo;
            }
            else
            {
                lastUpTo = array[array.Length - 1] + 1;
            }

            if (upTo == DocIdSetIterator.NO_MORE_DOCS && count < array.Length)
            {
                if (Asserts.Enabled && !(stream.MayHaveRemaining() == false))
                    throw new InvalidOperationException("stream.MayHaveRemaining()==false");
            }

            return count;
        }

        public override bool MayHaveRemaining()
        {
            AssertValid();
            bool mayHaveRemaining = stream.MayHaveRemaining();
            if (lastUpTo == DocIdSetIterator.NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(mayHaveRemaining == false))
                    throw new InvalidOperationException("mayHaveRemaining==false");
            }

            return mayHaveRemaining;
        }
    }
}