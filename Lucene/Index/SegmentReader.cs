using Lucene.Codecs;
using Lucene.Internal.Hppc;
using Lucene.Internal.Tests;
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
public sealed class SegmentReader : CodecReader
{
    private readonly SegmentCommitInfo si;
    // this is the original SI that IW uses internally but it's mutated behind the scenes
    // and we don't want this SI to be used for anything. Yet, IW needs this to do maintenance
    // and lookup pooled readers etc.
    private readonly SegmentCommitInfo originalSi;
    private readonly LeafMetaData metaData;
    private readonly Bits liveDocs;
    private readonly Bits hardLiveDocs;
    // Normally set to si.maxDoc - si.delDocCount, unless we
    // were created as an NRT reader from IW, in which case IW
    // tells us the number of live docs:
    private readonly int numDocs;
    internal readonly SegmentCoreReaders core;
    internal readonly SegmentDocValues segDocValues;
    /// <summary>
    /// True if we are holding RAM only liveDocs or DV updates, i.e. the SegmentCommitInfo delGen
    /// doesn't match our liveDocs.
    /// </summary>
    internal readonly bool isNRT;
    internal readonly DocValuesProducer docValuesProducer;
    internal readonly FieldInfos fieldInfos;
    /// <summary>
    /// Constructs a new SegmentReader with a new core.
    /// </summary>
    /// <exception cref = "CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    internal SegmentReader(SegmentCommitInfo si, int createdVersionMajor, Lucene.Store.IOContext context)
    {
        this.si = si.Clone();
        this.originalSi = si;
        this.metaData = new LeafMetaData(createdVersionMajor, si.info.GetMinVersion(), si.info.GetIndexSort(), si.info.GetHasBlocks());
        // We pull liveDocs/DV updates from disk:
        this.isNRT = false;
        core = new SegmentCoreReaders(si.info.dir, si, context);
        segDocValues = new SegmentDocValues();
        Codec codec = si.info.GetCodec();
        try
        {
            if (si.HasDeletions())
            {
                // NOTE: the bitvector is stored using the regular directory, not cfs
                hardLiveDocs = liveDocs = codec.LiveDocsFormat().ReadLiveDocs(Directory(), si, IOContext.READONCE);
            }
            else
            {
                if (Asserts.Enabled && !(si.GetDelCount() == 0))
                    throw new InvalidOperationException("si.GetDelCount()==0");
                hardLiveDocs = liveDocs = null;
            }

            numDocs = si.info.MaxDoc() - si.GetDelCount();
            fieldInfos = InitFieldInfos();
            docValuesProducer = InitDocValuesProducer();
            if (Asserts.Enabled && !(AssertLiveDocs(isNRT, hardLiveDocs, liveDocs)))
                throw new InvalidOperationException("AssertLiveDocs(isNRT,hardLiveDocs,liveDocs)");
        }
        catch (Exception t)
        {
            // With lock-less commits, it's entirely possible (and
            // fine) to hit a FileNotFound exception above.  In
            // this case, we want to explicitly close any subset
            // of things that were opened so that we don't have to
            // wait for a GC to do so.
            DoClose();
            throw;
        }
        Init();
    }

    /// <summary>
    /// Create new SegmentReader sharing core from a previous SegmentReader and using the provided
    /// liveDocs, and recording whether those liveDocs were carried in ram (isNRT=true).
    /// </summary>
    internal SegmentReader(SegmentCommitInfo si, SegmentReader sr, Bits liveDocs, Bits hardLiveDocs, int numDocs, bool isNRT)
    {
        if (numDocs > si.info.MaxDoc())
        {
            throw new ArgumentException("numDocs=" + numDocs + " but maxDoc=" + si.info.MaxDoc());
        }

        if (liveDocs != null && liveDocs.Length() != si.info.MaxDoc())
        {
            throw new ArgumentException("maxDoc=" + si.info.MaxDoc() + " but liveDocs.size()=" + liveDocs.Length());
        }

        this.si = si.Clone();
        this.originalSi = si;
        this.metaData = sr.GetMetaData();
        this.liveDocs = liveDocs;
        this.hardLiveDocs = hardLiveDocs;
        if (Asserts.Enabled && !(AssertLiveDocs(isNRT, hardLiveDocs, liveDocs)))
            throw new InvalidOperationException("AssertLiveDocs(isNRT,hardLiveDocs,liveDocs)");
        this.isNRT = isNRT;
        this.numDocs = numDocs;
        this.core = sr.core;
        core.IncRef();
        this.segDocValues = sr.segDocValues;
        try
        {
            fieldInfos = InitFieldInfos();
            docValuesProducer = InitDocValuesProducer();
        }
        catch (Exception t)
        {
            DoClose();
            throw;
        }
        Init();
    }

    private void Init()
    {
        readerCacheHelper = new AnonymousCacheHelper(this);
        coreCacheHelper = new AnonymousCacheHelper1(this);
    }

    private static bool AssertLiveDocs(bool isNRT, Bits hardLiveDocs, Bits liveDocs)
    {
        if (isNRT)
        {
            if (Asserts.Enabled && !(hardLiveDocs == null || liveDocs != null))
                throw new InvalidOperationException(" liveDocs must be non null if hardLiveDocs are non null");
        }
        else
        {
            if (Asserts.Enabled && !(hardLiveDocs == liveDocs))
                throw new InvalidOperationException("non-nrt case must have identical liveDocs");
        }

        return true;
    }

    /// <summary>
    /// init most recent DocValues for the current commit
    /// </summary>
    private DocValuesProducer InitDocValuesProducer()
    {
        if (fieldInfos.HasDocValues() == false)
        {
            return null;
        }
        else
        {
            Lucene.Store.Directory dir;
            if (core.cfsReader != null)
            {
                dir = core.cfsReader;
            }
            else
            {
                dir = si.info.dir;
            }

            if (si.HasFieldUpdates())
            {
                return new SegmentDocValuesProducer(si, dir, core.coreFieldInfos, fieldInfos, segDocValues);
            }
            else
            {
                // simple case, no DocValues updates
                return segDocValues.GetDocValuesProducer(-1L, si, dir, fieldInfos);
            }
        }
    }

    /// <summary>
    /// init most recent FieldInfos for the current commit
    /// </summary>
    private FieldInfos InitFieldInfos()
    {
        if (!si.HasFieldUpdates())
        {
            return core.coreFieldInfos;
        }
        else
        {
            // updates always outside of CFS
            FieldInfosFormat fisFormat = si.info.GetCodec().FieldInfosFormat();
            string segmentSuffix = LongUtils.ToString(si.GetFieldInfosGen(), Character.MaxRadix);
            return fisFormat.Read(si.info.dir, si.info, segmentSuffix, IOContext.READONCE);
        }
    }

    public override Bits GetLiveDocs()
    {
        EnsureOpen();
        return liveDocs;
    }

    public override void DoClose()
    {
        // System.out.println("SR.close seg=" + si);
        try
        {
            core.DecRef();
        }
        finally
        {
            if (docValuesProducer is SegmentDocValuesProducer sdvp)
            {
                segDocValues.DecRef(sdvp.dvGens);
            }
            else if (docValuesProducer != null)
            {
                segDocValues.DecRef(LongArrayList.From(-1L));
            }
        }
    }

    public override FieldInfos GetFieldInfos()
    {
        EnsureOpen();
        return fieldInfos;
    }

    public override int NumDocs()
    {
        // Don't call ensureOpen() here (it could affect performance)
        return numDocs;
    }

    public override int MaxDoc()
    {
        // Don't call ensureOpen() here (it could affect performance)
        return si.info.MaxDoc();
    }

    public override TermVectorsReader GetTermVectorsReader()
    {
        EnsureOpen();
        if (core.termVectorsReaderOrig == null)
        {
            return null;
        }
        else
        {
            return core.termVectorsReaderOrig.Clone();
        }
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        EnsureOpen();
        return core.fieldsReaderOrig.Clone();
    }

    public override PointsReader GetPointsReader()
    {
        EnsureOpen();
        return core.pointsReader;
    }

    public override NormsProducer GetNormsReader()
    {
        EnsureOpen();
        return core.normsProducer;
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        EnsureOpen();
        return docValuesProducer;
    }

    public override KnnVectorsReader GetVectorReader()
    {
        return core.knnVectorsReader;
    }

    public override FieldsProducer GetPostingsReader()
    {
        EnsureOpen();
        return core.fields;
    }

    public override string ToString()
    {
        // SegmentInfo.toString takes dir and number of
        // *pending* deletions; so we reverse compute that here:
        return si.ToString(si.info.MaxDoc() - numDocs - si.GetDelCount());
    }

    /// <summary>
    /// Return the name of the segment this reader is reading.
    /// </summary>
    public string GetSegmentName()
    {
        return si.info.name;
    }

    /// <summary>
    /// Return the SegmentInfoPerCommit of the segment this reader is reading.
    /// </summary>
    public SegmentCommitInfo GetSegmentInfo()
    {
        return si;
    }

    /// <summary>
    /// Returns the directory this index resides in.
    /// </summary>
    public Lucene.Store.Directory Directory()
    {
        // Don't ensureOpen here -- in certain cases, when a
        // cloned/reopened reader needs to commit, it may call
        // this method on the closed original reader
        return si.info.dir;
    }

    private readonly CopyOnWriteArraySet<Lucene.Index.IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<Lucene.Index.IndexReader.ClosedListener>();
    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, ((l) => l(readerCacheHelper.GetKey())));
        }
    }

    private IndexReader.CacheHelper readerCacheHelper;
    private sealed class AnonymousCacheHelper : IndexReader.CacheHelper
    {
        private readonly IndexReader.CacheKey cacheKey = new IndexReader.CacheKey();
        public Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Lucene.Index.IndexReader.ClosedListener listener)
        {
            this.pclass.EnsureOpen();
            this.pclass.readerClosedListeners.Add(listener);
        }

        private readonly SegmentReader pclass;
        public AnonymousCacheHelper(SegmentReader pclass)
        {
            this.pclass = pclass;
        }
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return readerCacheHelper;
    }

    /// <summary>
    /// Wrap the cache helper of the core to add ensureOpen() calls that make sure users do not
    /// register closed listeners on closed indices.
    /// </summary>
    private IndexReader.CacheHelper coreCacheHelper;
    private sealed class AnonymousCacheHelper1 : IndexReader.CacheHelper
    {
        public Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return this.pclass.core.GetCacheHelper().GetKey();
        }

        public void AddClosedListener(Lucene.Index.IndexReader.ClosedListener listener)
        {
            this.pclass.EnsureOpen();
            this.pclass.core.GetCacheHelper().AddClosedListener(listener);
        }

        private readonly SegmentReader pclass;
        public AnonymousCacheHelper1(SegmentReader pclass)
        {
            this.pclass = pclass;
        }
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return coreCacheHelper;
    }

    public override LeafMetaData GetMetaData()
    {
        return metaData;
    }

    /// <summary>
    /// Returns the original SegmentInfo passed to the segment reader on creation time. {@link
    /// #getSegmentInfo()} returns a clone of this instance.
    /// </summary>
    internal SegmentCommitInfo GetOriginalSegmentInfo()
    {
        return originalSi;
    }

    /// <summary>
    /// Returns the live docs that are not hard-deleted. This is an expert API to be used with
    /// soft-deletes to filter out document that hard deleted for instance due to aborted documents or
    /// to distinguish soft and hard deleted documents ie. a rolled back tombstone.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public Bits GetHardLiveDocs()
    {
        return hardLiveDocs;
    }

    public override void CheckIntegrity()
    {
        base.CheckIntegrity();
        if (core.cfsReader != null)
        {
            core.cfsReader.CheckIntegrity();
        }
    }

    static SegmentReader()
    {
        TestSecrets.SetSegmentReaderAccess(new AnonymousSegmentReaderAccess());
    }

    private sealed class AnonymousSegmentReaderAccess : SegmentReaderAccess
    {
        public object GetCore(SegmentReader segmentReader)
        {
            return segmentReader.core;
        }
    }
}