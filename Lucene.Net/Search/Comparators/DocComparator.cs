using Org.Apache.Lucene.Index;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Comparators;
public class DocComparator : FieldComparator<int>
{
    private readonly int[] docIDs;
    // if skipping functionality should be enabled
    private readonly bool enableSkipping;
    private int bottom;
    private int topValue;
    private bool topValueSet;
    private bool bottomValueSet;
    private bool hitsThresholdReached;
    /// <summary>
    /// Creates a new comparator based on document ids for {@code numHits}
    /// </summary>
    public DocComparator(int numHits, bool reverse, Pruning pruning)
    {
        this.docIDs = new int[numHits];
        // skipping functionality is enabled if we are sorting by _doc in asc order as a primary sort
        this.enableSkipping = (reverse == false && pruning != Pruning.NONE);
    }

    public override int Compare(int slot1, int slot2)
    {
        // No overflow risk because docIDs are non-negative
        return docIDs[slot1] - docIDs[slot2];
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        // TODO: can we "map" our docIDs to the current
        // reader? saves having to then subtract on every
        // compare call
        return new DocLeafComparator(context);
    }

    public override void SetTopValue(int value)
    {
        topValue = value;
        topValueSet = true;
    }

    public override int Value(int slot)
    {
        return Integer.ValueOf(docIDs[slot]);
    }

    /// <summary>
    /// DocLeafComparator with skipping functionality. When sort by _doc asc, after collecting top N
    /// matches and enough hits, the comparator can skip all the following documents. When sort by _doc
    /// asc and "top" document is set after which search should start, the comparator provides an
    /// iterator that can quickly skip to the desired "top" document.
    /// </summary>
    private class DocLeafComparator : LeafFieldComparator
    {
        private readonly int docBase;
        private readonly int minDoc;
        private readonly int maxDoc;
        // iterator that starts from topValue
        private DocIdSetIterator competitiveIterator;
        public DocLeafComparator(LeafReaderContext context)
        {
            this.docBase = context.docBase;
            if (this.pclass.enableSkipping)
            {
                // Skip docs before topValue, but include docs starting with topValue.
                // Including topValue is necessary when doing sort on [_doc, other fields]
                // in a distributed search where there are docs from different indices
                // with the same docID.
                this.minDoc = this.pclass.topValue;
                this.maxDoc = context.Reader().MaxDoc();
                this.competitiveIterator = DocIdSetIterator.All(maxDoc);
            }
            else
            {
                this.minDoc = -1;
                this.maxDoc = -1;
                this.competitiveIterator = null;
            }
        }

        public virtual void SetBottom(int slot)
        {
            this.pclass.bottom = this.pclass.docIDs[slot];
            this.pclass.bottomValueSet = true;
            UpdateIterator();
        }

        public virtual int CompareBottom(int doc)
        {
            // No overflow risk because docIDs are non-negative
            return this.pclass.bottom - (docBase + doc);
        }

        public virtual int CompareTop(int doc)
        {
            int docValue = docBase + doc;
            return Integer.Compare(this.pclass.topValue, docValue);
        }

        public virtual void Copy(int slot, int doc)
        {
            this.pclass.docIDs[slot] = docBase + doc;
        }

        public virtual void SetScorer(Scorable scorer)
        {
            // update an iterator on a new segment
            UpdateIterator();
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            if (this.pclass.enableSkipping == false)
            {
                return null;
            }
            else
            {
                return new AnonymousDocIdSetIterator(this);
            }
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            private int docID = this.pclass.competitiveIterator.DocID();
            public override int NextDoc()
            {
                return Advance(docID + 1);
            }

            public override int DocID()
            {
                return docID;
            }

            public override long Cost()
            {
                return this.pclass.competitiveIterator.Cost();
            }

            public override int Advance(int target)
            {
                return docID = this.pclass.competitiveIterator.Advance(target);
            }

            private readonly DocLeafComparator pclass;
            public AnonymousDocIdSetIterator(DocLeafComparator pclass)
            {
                this.pclass = pclass;
            }
        }

        public virtual void SetHitsThresholdReached()
        {
            this.pclass.hitsThresholdReached = true;
            UpdateIterator();
        }

        private void UpdateIterator()
        {
            if (this.pclass.enableSkipping == false || this.pclass.hitsThresholdReached == false)
                return;
            if (this.pclass.bottomValueSet)
            {
                // since we've collected top N matches, we can early terminate
                // Currently early termination on _doc is also implemented in TopFieldCollector, but this
                // will be removed
                // once all bulk scores uses collectors' iterators
                competitiveIterator = DocIdSetIterator.Empty();
            }
            else if (this.pclass.topValueSet)
            {
                // skip to the desired top doc
                if (docBase + maxDoc <= minDoc)
                {
                    // skip this segment
                    competitiveIterator = DocIdSetIterator.Empty();
                }
                else
                {
                    int segmentMinDoc = Math.Max(competitiveIterator.DocID(), minDoc - docBase);
                    competitiveIterator = new MinDocIterator(segmentMinDoc, maxDoc);
                }
            }
        }

        private readonly DocComparator pclass;
    }
}