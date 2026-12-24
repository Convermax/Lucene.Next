using J2N;
using Lucene.Util;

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
