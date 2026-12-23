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
    internal readonly IntObjectHashMap<DocValuesProducer> dvProducersByField = new IntObjectHashMap<DocValuesProducer>();
    internal readonly HashSet<DocValuesProducer> dvProducers = Collections.NewSetFromMap(new IdentityHashMap<DocValuesProducer, bool>());
    internal readonly LongArrayList dvGens = new LongArrayList();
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
        try
        {
            DocValuesProducer baseProducer = null;
            foreach (FieldInfo fi in allInfos)
            {
                if (fi.GetDocValuesType() == DocValuesType.NONE)
                {
                    continue;
                }

                long docValuesGen = fi.GetDocValuesGen();
                if (docValuesGen == -1)
                {
                    if (baseProducer == null)
                    {
                        // the base producer gets the original fieldinfos it wrote
                        baseProducer = segDocValues.GetDocValuesProducer(docValuesGen, si, dir, coreInfos);
                        dvGens.Add(docValuesGen);
                        dvProducers.Add(baseProducer);
                    }

                    dvProducersByField.Put(fi.number, baseProducer);
                }
                else
                {
                    if (!(!dvGens.Contains(docValuesGen)))
                        throw new InvalidOperationException("!dvGens.Contains(docValuesGen)");
                    // otherwise, producer sees only the one fieldinfo it wrote
                    DocValuesProducer dvp = segDocValues.GetDocValuesProducer(docValuesGen, si, dir, new FieldInfos(new FieldInfo[] { fi }));
                    dvGens.Add(docValuesGen);
                    dvProducers.Add(dvp);
                    dvProducersByField.Put(fi.number, dvp);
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

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetNumeric(field);
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetBinary(field);
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetSorted(field);
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetSortedNumeric(field);
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetSortedSet(field);
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        DocValuesProducer dvProducer = dvProducersByField[field.number];
        if (!(dvProducer != null))
            throw new InvalidOperationException("dvProducer!=null");
        return dvProducer.GetSkipper(field);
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