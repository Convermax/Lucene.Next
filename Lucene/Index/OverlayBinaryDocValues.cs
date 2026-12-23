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

namespace Lucene.Index;
/// <summary>
/// Binary counterpart of {@link OverlayNumericDocValues}; see it for the layering and invariant.
/// </summary>
internal sealed class OverlayBinaryDocValues : BinaryDocValues
{
    private readonly BinaryDocValues[] layers; // newest first, base last
    private readonly DocValuesOverlayMerger merger;

    internal OverlayBinaryDocValues(BinaryDocValues[] layers)
    {
        if (Asserts.Enabled && !(layers != null && layers.Length > 0))
            throw new InvalidOperationException("layers!=null&&layers.Length>0");
        this.layers = layers;
        this.merger = new DocValuesOverlayMerger(layers);
    }

    public override BytesRef BinaryValue()
    {
        return layers[merger.ValueLayer()].BinaryValue();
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
