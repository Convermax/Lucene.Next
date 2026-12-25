using Lucene.Codecs;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Manages the <see cref="DocValuesProducer"/> held by <see cref="SegmentReader"/> and keeps track of their
/// reference counting.
/// </summary>
internal sealed class SegmentDocValues
{
    private readonly LongObjectHashMap<RefCount<DocValuesProducer>> genDVProducers = new LongObjectHashMap<RefCount<DocValuesProducer>>();
    private RefCount<DocValuesProducer> NewDocValuesProducer(SegmentCommitInfo si, Directory dir, long gen, FieldInfos infos)
    {
        Directory dvDir = dir;
        string segmentSuffix = "";
        if (gen != -1)
        {
            // gen'd files are written outside CFS, so use SegInfo directory
            dvDir = si.info.dir;
            segmentSuffix = LongUtils.ToString(gen, Character.MaxRadix);
        }

        // set SegmentReadState to list only the fields that are relevant to that gen
        SegmentReadState srs = new SegmentReadState(dvDir, si.info, infos, IOContext.Default, segmentSuffix);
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

        private readonly SegmentDocValues pclass;
        private readonly long gen;
        public AnonymousRefCount(DocValuesProducer arg1, SegmentDocValues pclass, long gen) : base(arg1)
        {
            this.pclass = pclass;
            this.gen = gen;
        }
    }

    /// <summary>
    /// Returns the <see cref="DocValuesProducer"/> for the given generation.
    /// </summary>
    internal DocValuesProducer GetDocValuesProducer(long gen, SegmentCommitInfo si, Directory dir, FieldInfos infos)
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
    /// Decrement the reference count of the given <see cref="DocValuesProducer"/> generations.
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
