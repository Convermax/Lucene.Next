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

namespace Lucene.Queries.Spans;
public class TermSpans : Spans
{
    protected readonly PostingsEnum postings;
    protected readonly Term term;
    protected int doc;
    protected int freq;
    protected int count;
    protected int position;
    protected bool readPayload;
    private readonly float positionsCost;
    public TermSpans(PostingsEnum postings, Term term, float positionsCost)
    {
        this.postings = Objects.RequireNonNull(postings);
        this.term = Objects.RequireNonNull(term);
        this.doc = -1;
        this.position = -1;
        // otherwise the TermSpans should not be created.
        if (Asserts.Enabled && !(positionsCost > 0))
            throw new InvalidOperationException("positionsCost>0");
        this.positionsCost = positionsCost;
    }

    public override int NextDoc()
    {
        doc = postings.NextDoc();
        if (doc != DocIdSetIterator.NO_MORE_DOCS)
        {
            freq = postings.Freq();
            if (Asserts.Enabled && !(freq >= 1))
                throw new InvalidOperationException("freq>=1");
            count = 0;
        }

        position = -1;
        return doc;
    }

    public override int Advance(int target)
    {
        if (Asserts.Enabled && !(target > doc))
            throw new InvalidOperationException("target>doc");
        doc = postings.Advance(target);
        if (doc != DocIdSetIterator.NO_MORE_DOCS)
        {
            freq = postings.Freq();
            if (Asserts.Enabled && !(freq >= 1))
                throw new InvalidOperationException("freq>=1");
            count = 0;
        }

        position = -1;
        return doc;
    }

    public override int DocID()
    {
        return doc;
    }

    public override int NextStartPosition()
    {
        if (count == freq)
        {
            if (Asserts.Enabled && !(position != NO_MORE_POSITIONS))
                throw new InvalidOperationException("position!=NO_MORE_POSITIONS");
            return position = NO_MORE_POSITIONS;
        }

        int prevPosition = position;
        position = postings.NextPosition();
        if (Asserts.Enabled && !(position >= prevPosition))
            throw new InvalidOperationException("prevPosition=" + prevPosition + " > position=" + position);
        // int endPosition not possible
        if (Asserts.Enabled && !(position != NO_MORE_POSITIONS))
            throw new InvalidOperationException("position!=NO_MORE_POSITIONS");
        count++;
        readPayload = false;
        return position;
    }

    public override int StartPosition()
    {
        return position;
    }

    public override int EndPosition()
    {
        return (position == -1) ? -1 : (position != NO_MORE_POSITIONS) ? position + 1 : NO_MORE_POSITIONS;
    }

    public override int Width()
    {
        return 0;
    }

    public override long Cost()
    {
        return postings.Cost();
    }

    public override void Collect(SpanCollector collector)
    {
        collector.CollectLeaf(postings, position, term);
    }

    public override float PositionsCost()
    {
        return positionsCost;
    }

    public override string ToString()
    {
        return "spans(" + term.ToString() + ")@" + (doc == -1 ? "START" : (doc == NO_MORE_DOCS) ? "ENDDOC" : doc + " - " + (position == NO_MORE_POSITIONS ? "ENDPOS" : position));
    }

    public virtual PostingsEnum GetPostings()
    {
        return postings;
    }
}