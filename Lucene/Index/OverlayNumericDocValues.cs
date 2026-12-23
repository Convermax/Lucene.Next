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

namespace Lucene.Index;
/// <summary>
/// Merges several {@link NumericDocValues} layers (newest first, base last) into one view: a doc's
/// value comes from the newest layer that has it, else the base. The delta layers are set-only
/// (removals go through the dense rewrite), so a doc has a value iff some layer has it and the
/// newest wins, which makes iteration a plain union-merge.
///
/// <p>The deltas are sparse and the base usually dense, so the two are kept apart: the deltas are
/// union-merged by a {@link DocValuesOverlayMerger} whose position is cached here, and the base is
/// read directly. A doc that no delta holds then costs one int comparison on top of the base's own
/// {@code advanceExact}, instead of a heap step over every layer. Random access positions the base
/// with {@code advanceExact} and iteration with {@code advance}; {@code baseDoc} and {@code
/// baseHasValue} record where it stands, so the two access patterns can still be interleaved.
/// </summary>
internal sealed class OverlayNumericDocValues : NumericDocValues
{
    private readonly NumericDocValues @base; // the oldest layer
    private readonly NumericDocValues[] deltas; // newest first; may be empty
    // the deltas' union: one delta is read directly, several through a merger
    private readonly NumericDocValues singleDelta; // non-null iff there is exactly one delta
    private readonly DocValuesOverlayMerger deltaMerger; // non-null iff there are several

    private int doc = -1;
    // the deltas' union position, cached to save a call per doc
    private int deltaDoc;
    // base.docID(), cached; after advance() it is the base's next doc with a value
    private int baseDoc = -1;
    // whether the base has a value on baseDoc
    private bool baseHasValue;
    // whether the current doc's value comes from a delta
    private bool fromDelta;

    internal OverlayNumericDocValues(NumericDocValues[] layers)
    {
        if (Asserts.Enabled && !(layers != null && layers.Length > 0))
            throw new InvalidOperationException("layers!=null&&layers.Length>0");
        this.@base = layers[layers.Length - 1];
        this.deltas = new NumericDocValues[layers.Length - 1];
        Array.Copy(layers, 0, deltas, 0, deltas.Length);
        if (deltas.Length == 0)
        {
            this.deltaMerger = null;
            this.singleDelta = null;
            this.deltaDoc = DocIdSetIterator.NO_MORE_DOCS;
        }
        else
        {
            this.singleDelta = deltas.Length == 1 ? deltas[0] : null;
            this.deltaMerger = deltas.Length > 1 ? new DocValuesOverlayMerger(deltas) : null;
            this.deltaDoc = -1;
        }
    }

    public override long LongValue()
    {
        if (fromDelta)
        {
            return DeltaValue();
        }

        return @base.LongValue();
    }

    public override bool AdvanceExact(int target)
    {
        doc = target;
        if (deltaDoc < target)
        {
            deltaDoc = AdvanceDeltas(target);
        }

        if (deltaDoc == target)
        {
            fromDelta = true;
            return true;
        }

        fromDelta = false;
        if (baseDoc < target)
        {
            baseHasValue = @base.AdvanceExact(target);
            baseDoc = target;
            return baseHasValue;
        }
        // baseDoc > target only when advance() moved the base past target: it has no value there
        return baseDoc == target && baseHasValue;
    }

    public override int DocID()
    {
        return doc;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (deltaDoc < target)
        {
            deltaDoc = AdvanceDeltas(target);
        }
        // The base can be at target without a value only after advanceExact(target), which leaves doc
        // at target, and target is past doc here: so baseDoc >= target is the base's next value.
        if (baseDoc < target)
        {
            baseDoc = @base.Advance(target);
            baseHasValue = baseDoc != DocIdSetIterator.NO_MORE_DOCS;
        }

        doc = Math.Min(deltaDoc, baseDoc);
        fromDelta = deltaDoc == doc;
        return doc;
    }

    public override void LongValues(int size, int[] docs, int docsOffset, long[] values, int valuesOffset, long defaultValue)
    {
        if (size == 0)
        {
            return;
        }

        int first = docs[docsOffset];
        int last = docs[docsOffset + size - 1];
        if (baseDoc >= first)
        {
            // iteration already moved the base to or past first: take the per-doc path
            base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
            return;
        }
        // the base's bulk read, then the docs a delta holds are patched in
        @base.LongValues(size, docs, docsOffset, values, valuesOffset, defaultValue);
        baseHasValue = @base.AdvanceExact(last);
        baseDoc = last;
        if (deltaDoc < first)
        {
            deltaDoc = AdvanceDeltas(first);
        }

        for (int i = 0; i < size && deltaDoc <= last; i++)
        {
            int d = docs[docsOffset + i];
            if (deltaDoc < d)
            {
                deltaDoc = AdvanceDeltas(d);
            }

            if (deltaDoc == d)
            {
                values[valuesOffset + i] = DeltaValue();
            }
        }

        doc = last;
        fromDelta = deltaDoc == last;
    }

    /// <summary>
    /// Moves the deltas' union to its first doc at or after target, which is past deltaDoc.
    /// </summary>
    private int AdvanceDeltas(int target)
    {
        if (singleDelta != null)
        {
            return singleDelta.Advance(target); // one delta: no heap to keep
        }

        return deltaMerger.Advance(target);
    }

    private long DeltaValue()
    {
        if (singleDelta != null)
        {
            return singleDelta.LongValue();
        }

        return deltas[deltaMerger.ValueLayer()].LongValue();
    }

    public override int DocIDRunEnd()
    {
        if (baseDoc == doc && baseHasValue)
        {
            // every doc in the base's run has a value in the union too
            return Math.Max(doc + 1, @base.DocIDRunEnd());
        }

        return base.DocIDRunEnd();
    }

    public override long Cost()
    {
        long cost = @base.Cost();
        foreach (NumericDocValues delta in deltas)
        {
            cost += delta.Cost();
        }

        return cost;
    }
}
