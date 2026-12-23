using Lucene.Codecs;
using Lucene.Internal.Hppc;
using Lucene.Store;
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
internal sealed class SegmentDocValues
{
    private readonly LongObjectHashMap<RefCount<DocValuesProducer>> genDVProducers = new LongObjectHashMap<RefCount<DocValuesProducer>>();
    private RefCount<DocValuesProducer> NewDocValuesProducer(SegmentCommitInfo si, Lucene.Store.Directory dir, long gen, FieldInfos infos)
    {
        Lucene.Store.Directory dvDir = dir;
        string segmentSuffix = "";
        if (gen != -1)
        {
            // gen'd files are written outside CFS, so use SegInfo directory
            dvDir = si.info.dir;
            segmentSuffix = LongUtils.ToString(gen, Character.MaxRadix);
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
            lock (this.pclass)
            {
                this.pclass.genDVProducers.Remove(gen);
            }
        }

        private readonly object arg1;
        private readonly SegmentDocValues pclass;
        private readonly long gen;
        public AnonymousRefCount(DocValuesProducer arg1, SegmentDocValues pclass, long gen) : base(arg1)
        {
            this.pclass = pclass;
            this.arg1 = arg1;
            this.gen = gen;
        }
    }

    /// <summary>
    /// Returns the {@link DocValuesProducer} for the given generation.
    /// </summary>
    internal DocValuesProducer GetDocValuesProducer(long gen, SegmentCommitInfo si, Lucene.Store.Directory dir, FieldInfos infos)
    {
        lock (this)
        {
            RefCount<DocValuesProducer> dvp = genDVProducers[gen];
            if (dvp == null)
            {
                dvp = NewDocValuesProducer(si, dir, gen, infos);
                if (Asserts.Enabled && !(dvp != null))
                    throw new InvalidOperationException("dvp!=null");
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
            IOUtils.ApplyToAll<long>(dvProducersGens.Stream().MapToObj(v => v).ToList(), (IOConsumer<long>)((gen) =>
            {
                RefCount<DocValuesProducer> dvp = genDVProducers[gen];
                if (Asserts.Enabled && !(dvp != null))
                    throw new InvalidOperationException("gen=" + gen);
                dvp.DecRef();
            }));
        }
    }
}