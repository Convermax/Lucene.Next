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
/// </summary>
internal sealed class OverlayNumericDocValues : NumericDocValues
{
    private readonly NumericDocValues[] layers; // newest first, base last
    private readonly DocValuesOverlayMerger merger;

    internal OverlayNumericDocValues(NumericDocValues[] layers)
    {
        if (!(layers != null && layers.Length > 0))
            throw new InvalidOperationException("layers!=null&&layers.Length>0");
        this.layers = layers;
        this.merger = new DocValuesOverlayMerger(layers);
    }

    public override long LongValue()
    {
        return layers[merger.ValueLayer()].LongValue();
    }

    public override bool AdvanceExact(int target)
    {
        return merger.AdvanceExact(target);
    }

    public override int DocID()
    {
        return merger.DocID();
    }

    public override int NextDoc()
    {
        return merger.NextDoc();
    }

    public override int Advance(int target)
    {
        return merger.Advance(target);
    }

    public override long Cost()
    {
        return merger.Cost();
    }
}
