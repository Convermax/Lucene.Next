using Lucene.Codecs;
using static Lucene.Index.IndexReader;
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
using ConcurrentCollections;

namespace Lucene.Index;
internal sealed class SegmentCoreReaders
{
    // Counts how many other readers share the core objects
    // (freqStream, proxStream, tis, etc.) of this reader;
    // when coreRef drops to 0, these core objects may be
    // closed.  A given instance of SegmentReader may be
    // closed, even though it shares core objects with other
    // SegmentReaders:
    private readonly AtomicInt32 @ref = new AtomicInt32(1);
    internal readonly FieldsProducer fields;
    internal readonly NormsProducer normsProducer;
    internal readonly StoredFieldsReader fieldsReaderOrig;
    internal readonly TermVectorsReader termVectorsReaderOrig;
    internal readonly PointsReader pointsReader;
    internal readonly KnnVectorsReader knnVectorsReader;
    internal readonly CompoundDirectory cfsReader;
    internal readonly string segment;
    /// <summary>
    /// fieldinfos for this core: means gen=-1. this is the exact fieldinfos these codec components saw
    /// at write. in the case of DV updates, SR may hold a newer version.
    /// </summary>
    internal readonly FieldInfos coreFieldInfos;
    private readonly ISet<IndexReader.ClosedListener> coreClosedListeners = Collections.SynchronizedSet(new LinkedHashSet<IndexReader.ClosedListener>());
    internal SegmentCoreReaders(Lucene.Store.Directory dir, SegmentCommitInfo si, Lucene.Store.IOContext context)
    {
        Codec codec = si.info.GetCodec();
        // confusing name: if (cfs) it's the cfsdir, otherwise it's the segment's directory:
        Lucene.Store.Directory cfsDir;
        try
        {
            try
            {
                if (si.info.GetUseCompoundFile())
                {
                    cfsDir = cfsReader = codec.CompoundFormat().GetCompoundReader(dir, si.info);
                }
                else
                {
                    cfsReader = null;
                    cfsDir = dir;
                }

                segment = si.info.name;
                coreFieldInfos = codec.FieldInfosFormat().Read(cfsDir, si.info, "", context);
                SegmentReadState segmentReadState = new SegmentReadState(cfsDir, si.info, coreFieldInfos, context);
                if (coreFieldInfos.HasPostings())
                {
                    PostingsFormat format = codec.PostingsFormat();
                    // Ask codec for its Fields
                    fields = format.FieldsProducer(segmentReadState);
                    if (Asserts.Enabled && !(fields != null))
                        throw new InvalidOperationException("fields!=null");
                }
                else
                {
                    fields = null;
                }

                if (coreFieldInfos.HasNorms())
                {
                    normsProducer = codec.NormsFormat().NormsProducer(segmentReadState);
                    if (Asserts.Enabled && !(normsProducer != null))
                        throw new InvalidOperationException("normsProducer!=null");
                }
                else
                {
                    normsProducer = null;
                }

                fieldsReaderOrig = si.info.GetCodec().StoredFieldsFormat().FieldsReader(cfsDir, si.info, coreFieldInfos, context);
                if (coreFieldInfos.HasTermVectors())
                {
                    // open term vector files only as needed
                    termVectorsReaderOrig = si.info.GetCodec().TermVectorsFormat().VectorsReader(cfsDir, si.info, coreFieldInfos, context);
                }
                else
                {
                    termVectorsReaderOrig = null;
                }

                if (coreFieldInfos.HasPointValues())
                {
                    pointsReader = codec.PointsFormat().FieldsReader(segmentReadState);
                }
                else
                {
                    pointsReader = null;
                }

                if (coreFieldInfos.HasVectorValues())
                {
                    knnVectorsReader = codec.KnnVectorsFormat().FieldsReader(segmentReadState);
                }
                else
                {
                    knnVectorsReader = null;
                }
            }
            catch (System.IO.EndOfStreamException e)
            {
                throw new Lucene.Index.CorruptIndexException("Problem reading index from " + dir, dir.ToString(), e);
            }
            catch (FileNotFoundException e)
            {
                throw new Lucene.Index.CorruptIndexException("Problem reading index from " + dir, dir.ToString(), e);
            }
        }
        catch (Exception t)
        {
            DecRef();
            throw;
        }
        cacheHelper = new AnonymousCacheHelper(this);
    }

    internal int GetRefCount()
    {
        return @ref.Get();
    }

    internal void IncRef()
    {
        int count;
        while ((count = @ref.Get()) > 0)
        {
            if (@ref.CompareAndSet(count, count + 1))
            {
                return;
            }
        }

        throw new ObjectDisposedException("SegmentCoreReaders is already closed");
    }

    internal void DecRef()
    {
        if (@ref.DecrementAndGet() == 0)
        {
            using (IDisposable _ = WrapperUtils.Create(this.NotifyCoreClosedListeners))
            {
                IOUtils.Dispose(fields, termVectorsReaderOrig, fieldsReaderOrig, cfsReader, normsProducer, pointsReader, knnVectorsReader);
            }
        }
    }

    private readonly IndexReader.CacheHelper cacheHelper;
    private sealed class AnonymousCacheHelper : IndexReader.CacheHelper
    {
        private readonly IndexReader.CacheKey cacheKey = new IndexReader.CacheKey();
        public Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Lucene.Index.IndexReader.ClosedListener listener)
        {
            this.pclass.coreClosedListeners.Add(listener);
        }

        private readonly SegmentCoreReaders pclass;
        public AnonymousCacheHelper(SegmentCoreReaders pclass)
        {
            this.pclass = pclass;
        }
    }

    internal IndexReader.CacheHelper GetCacheHelper()
    {
        return cacheHelper;
    }

    private void NotifyCoreClosedListeners()
    {
        // Java holds the lock of the set meanwhile. A listener takes the lock of the query cache, which adds
        // listeners while it holds that lock, so the two could wait for each other.
        IOUtils.ApplyToAll(coreClosedListeners, ((l) => l(cacheHelper.GetKey())));
    }

    public override string ToString()
    {
        return "SegmentCoreReader(" + segment + ")";
    }
}