using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
internal sealed class SegmentDocValues
{
    private readonly LongObjectHashMap<RefCount<DocValuesProducer>> genDVProducers = new LongObjectHashMap();
    private RefCount<DocValuesProducer> NewDocValuesProducer(SegmentCommitInfo si, Org.Apache.Lucene.Store.Directory dir, long gen, FieldInfos infos)
    {
        Org.Apache.Lucene.Store.Directory dvDir = dir;
        string segmentSuffix = "";
        if (gen != -1)
        {
            // gen'd files are written outside CFS, so use SegInfo directory
            dvDir = si.info.dir;
            segmentSuffix = Convert.ToString(gen, Character.MAX_RADIX);
        }

        // set SegmentReadState to list only the fields that are relevant to that gen
        SegmentReadState srs = new SegmentReadState(dvDir, si.info, infos, IOContext.DEFAULT, segmentSuffix);
        DocValuesFormat dvFormat = si.info.GetCodec().DocValuesFormat();
        return new AnonymousRefCount(dvFormat.FieldsProducer(srs), this, gen);
    }

    private sealed class AnonymousRefCount : RefCount<DocValuesProducer>
    {
        protected override void Release()
        {
            @object.Dispose();
            lock (this)
            {
                this.pclass.genDVProducers.Remove(gen);
            }
        }

        private readonly Org.Apache.Lucene.Codecs.DocValuesProducer @object;
        private readonly SegmentDocValues pclass;
        private readonly long gen;
        public AnonymousRefCount(Org.Apache.Lucene.Codecs.DocValuesProducer @object, SegmentDocValues pclass, long gen) : base(@object)
        {
            this.pclass = pclass;
            this.gen = gen;
        }
    }

    /// <summary>
    /// Returns the {@link DocValuesProducer} for the given generation.
    /// </summary>
    internal DocValuesProducer GetDocValuesProducer(long gen, SegmentCommitInfo si, Org.Apache.Lucene.Store.Directory dir, FieldInfos infos)
    {
        lock (this)
        {
            RefCount<DocValuesProducer> dvp = genDVProducers[gen];
            if (dvp == null)
            {
                dvp = NewDocValuesProducer(si, dir, gen, infos);
                if (!(dvp != null))
                    throw new InvalidOperationException();
                genDVProducers.Put(gen, dvp);
            }
            else
            {
                dvp.IncRef();
            }

            return dvp.Get();
        }
    }

    /// <summary>
    /// Decrement the reference count of the given {@link DocValuesProducer} generations.
    /// </summary>
    internal void DecRef(LongArrayList dvProducersGens)
    {
        lock (this)
        {
            IOUtils.ApplyToAll(dvProducersGens.Stream().MapToObj(@long.ValueOf()).ToList(), ((gen) =>
            {
                RefCount<DocValuesProducer> dvp = genDVProducers[gen];
                if (!(dvp != null))
                    throw new InvalidOperationException("gen=" + gen);
                dvp.DecRef();
            }));
        }
    }
}