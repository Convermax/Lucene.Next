using Lucene.Codecs;

namespace Lucene.Index;

/// <summary>
/// Merges several <see cref="SortedNumericDocValues"/> layers (newest generation first, base last) into
/// one view: for a given document the whole value set comes from the newest layer that has it, else
/// the base. Unlike <see cref="OverlayNumericDocValues"/> this preserves multi-valued documents, so it
/// works whether the base column is single- or multi-valued (a set-only sorted-numeric update writes
/// a single-valued delta on top of a possibly multi-valued base).
/// </summary>
internal sealed class OverlaySortedNumericDocValues : SortedNumericDocValues
{
    private readonly SortedNumericDocValues[] layers; // newest first, base last
    private readonly DocValuesOverlayMerger merger;

    internal OverlaySortedNumericDocValues(SortedNumericDocValues[] layers)
    {
        if (Asserts.Enabled && !(layers != null && layers.Length > 0))
            throw new InvalidOperationException("layers!=null&&layers.Length>0");
        this.layers = layers;
        this.merger = new DocValuesOverlayMerger(layers);
    }

    public override long NextValue()
    {
        return layers[merger.ValueLayer()].NextValue();
    }

    public override int DocValueCount()
    {
        return layers[merger.ValueLayer()].DocValueCount();
    }

    public override bool AdvanceExact(int target)
    {
        if (merger.AdvanceExact(target) == false)
        {
            return false;
        }
        // On a repeated call for the current doc the merger moves no layer, so the winning layer's
        // value cursor stays where the previous reads left it. Positioning the layer on the doc
        // restarts it.
        return layers[merger.ValueLayer()].AdvanceExact(target);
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

    internal static SortedNumericDocValues From(FieldInfo fieldInfo, IList<DocValuesProducer> producers)
    {
        SortedNumericDocValues[] layers = new SortedNumericDocValues[producers.Count];
        bool allSingleValued = true;
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i] = producers[i].GetSortedNumeric(fieldInfo);
            allSingleValued &= DocValues.IsSingleton(layers[i]);
        }

        if (allSingleValued)
        {
            NumericDocValues[] singletonLayers = new NumericDocValues[producers.Count];
            for (int i = 0; i < layers.Length; i++)
            {
                singletonLayers[i] = DocValues.UnwrapSingleton(layers[i]);
            }

            return DocValues.Singleton(new OverlayNumericDocValues(singletonLayers));
        }
        else
        {
            return new OverlaySortedNumericDocValues(layers);
        }
    }
}
