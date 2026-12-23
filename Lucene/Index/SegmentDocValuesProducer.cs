using Lucene.Codecs;
using Lucene.Internal.Hppc;
using Lucene.Store;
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
internal class SegmentDocValuesProducer : DocValuesProducer
{
    // one entry per field: the producers for that field, newest generation first, authoritative base
    // last
    internal readonly IntObjectHashMap<DocValuesProducer[]> dvProducersByField = new IntObjectHashMap<DocValuesProducer[]>();
    internal readonly HashSet<DocValuesProducer> dvProducers = Collections.NewSetFromMap(new IdentityHashMap<DocValuesProducer, bool>());
    internal readonly LongArrayList dvGens = new LongArrayList();

    private readonly SegmentCommitInfo si;
    private readonly Lucene.Store.Directory dir;
    private readonly FieldInfos coreInfos;
    private readonly SegmentDocValues segDocValues;
    // producers opened for this reader, keyed by generation, so each generation is opened (and
    // ref-counted) once
    private readonly LongObjectHashMap<DocValuesProducer> openedByGen = new LongObjectHashMap<DocValuesProducer>();

    /// <summary>
    /// Creates a new producer that handles updated docvalues fields
    /// </summary>
    /// <param name = "si">commit point</param>
    /// <param name = "dir">directory</param>
    /// <param name = "coreInfos">fieldinfos for the segment</param>
    /// <param name = "allInfos">all fieldinfos including updated ones</param>
    /// <param name = "segDocValues">producer map</param>
    internal SegmentDocValuesProducer(SegmentCommitInfo si, Lucene.Store.Directory dir, FieldInfos coreInfos, FieldInfos allInfos, SegmentDocValues segDocValues)
    {
        this.si = si;
        this.dir = dir;
        this.coreInfos = coreInfos;
        this.segDocValues = segDocValues;
        try
        {
            foreach (FieldInfo fi in allInfos)
            {
                if (fi.GetDocValuesType() == DocValuesType.NONE)
                {
                    continue;
                }

                long[] overlay = si.GetDocValuesOverlay(fi.number);
                if (overlay != null)
                {
                    // incremental update: overlay the sparse delta generations over the base
                    dvProducersByField.Put(fi.number, OpenOverlay(fi, overlay));
                    continue;
                }

                long docValuesGen = fi.GetDocValuesGen();
                if (docValuesGen == -1)
                {
                    // the base producer gets the original fieldinfos it wrote (shared across all base fields)
                    dvProducersByField.Put(fi.number, new DocValuesProducer[] { GetProducer(-1, coreInfos) });
                }
                else
                {
                    // otherwise, producer sees only the one fieldinfo it wrote
                    dvProducersByField.Put(fi.number, new DocValuesProducer[] { GetProducer(docValuesGen, new FieldInfos(new FieldInfo[] { fi })) });
                }
            }
        }
        catch (Exception t)
        {
            try
            {
                segDocValues.DecRef(dvGens);
            }
            catch (Exception t1)
            {
                t.AddSuppressed(t1);
            }

            throw;
        }
    }

    /// <summary>
    /// Opens the producer for one generation, opening (and ref-counting) each generation at most once
    /// per reader.
    /// </summary>
    private DocValuesProducer GetProducer(long gen, FieldInfos infos)
    {
        DocValuesProducer p = openedByGen.Get(gen);
        if (p == null)
        {
            p = segDocValues.GetDocValuesProducer(gen, si, dir, infos);
            openedByGen.Put(gen, p);
            dvGens.Add(gen);
            dvProducers.Add(p);
        }

        return p;
    }

    /// <summary>
    /// Builds the ordered producer stack (newest delta first, base last) for an overlay field from its
    /// {@code {baseGen, deltaGenNewestFirst...}} generations (see {@link
    /// SegmentCommitInfo#getDocValuesOverlay}).
    /// </summary>
    private DocValuesProducer[] OpenOverlay(FieldInfo fi, long[] overlay)
    {
        long baseGen = overlay[0];
        int numDeltas = overlay.Length - 1;
        bool hasCoreBase = baseGen == -1 && coreInfos.FieldInfo(fi.name) != null;
        DocValuesProducer[] producers = new DocValuesProducer[numDeltas + ((baseGen != -1 || hasCoreBase) ? 1 : 0)];
        int i = 0;
        for (int d = 1; d <= numDeltas; d++)
        {
            long gen = overlay[d];
            producers[i++] = GetProducer(gen, new FieldInfos(new FieldInfo[] { WithGen(fi, gen) }));
        }

        if (baseGen == -1)
        {
            if (hasCoreBase)
            {
                producers[i] = GetProducer(-1, coreInfos);
            }
        }
        else
        {
            producers[i] = GetProducer(baseGen, new FieldInfos(new FieldInfo[] { WithGen(fi, baseGen) }));
        }

        return producers;
    }

    /// <summary>
    /// A copy of {@code fi} with its doc-values generation set to {@code gen}, so the codec reads the
    /// right gen files.
    /// </summary>
    internal static FieldInfo WithGen(FieldInfo fi, long gen)
    {
        FieldInfo copy = new FieldInfo(fi.name, fi.number, fi.HasTermVectors(), fi.OmitsNorms(), fi.HasPayloads(), fi.GetIndexOptions(), fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), gen, new Dictionary<string, string>(fi.Attributes()), fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes(), fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction(), fi.IsSoftDeletesField(), fi.IsParentField());
        return copy;
    }

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        DocValuesProducer[] producers = dvProducersByField[field.number];
        if (Asserts.Enabled && !(producers != null))
            throw new InvalidOperationException("producers!=null");
        if (producers.Length == 1)
        {
            return producers[0].GetNumeric(field);
        }

        NumericDocValues[] layers = new NumericDocValues[producers.Length];
        for (int i = 0; i < producers.Length; i++)
        {
            layers[i] = producers[i].GetNumeric(field);
        }

        return new OverlayNumericDocValues(layers);
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        DocValuesProducer[] producers = dvProducersByField[field.number];
        if (Asserts.Enabled && !(producers != null))
            throw new InvalidOperationException("producers!=null");
        if (producers.Length == 1)
        {
            return producers[0].GetBinary(field);
        }

        BinaryDocValues[] layers = new BinaryDocValues[producers.Length];
        for (int i = 0; i < producers.Length; i++)
        {
            layers[i] = producers[i].GetBinary(field);
        }

        return new OverlayBinaryDocValues(layers);
    }

    // sorted/sorted-set and skippers are never overlaid: only numeric/binary/sorted-numeric values
    // can be updated in place, so these always have a single producer.
    private DocValuesProducer Single(FieldInfo field)
    {
        DocValuesProducer[] producers = dvProducersByField.Get(field.number);
        if (Asserts.Enabled && !(producers != null && producers.Length == 1))
            throw new InvalidOperationException("field is not a single-generation field: " + field.name);
        return producers[0];
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        return Single(field).GetSorted(field);
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        DocValuesProducer[] producers = dvProducersByField.Get(field.number);
        if (Asserts.Enabled && !(producers != null))
            throw new InvalidOperationException("producers!=null");
        if (producers.Length == 1)
        {
            return producers[0].GetSortedNumeric(field);
        }

        return OverlaySortedNumericDocValues.From(field, DummyArrays.AsList(producers));
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        return Single(field).GetSortedSet(field);
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        return Single(field).GetSkipper(field);
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        foreach (DocValuesProducer producer in dvProducers)
        {
            producer.CheckIntegrity(merge);
        }
    }

    public override void Dispose()
    {
        // there is separate ref tracking
        throw new NotSupportedException();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(producers=" + dvProducers.Count + ")";
    }
}