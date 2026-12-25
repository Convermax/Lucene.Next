using Lucene.Codecs;
using Lucene.Internal.Hppc;
using Lucene.Internal.Tests;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// IndexReader implementation over a single segment.
/// </para>
/// <para>
/// Instances pointing to the same segment (but with different deletes, etc) may share the same
/// core data.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SegmentReader : CodecReader
{
    private readonly SegmentCommitInfo si;
    // this is the original SI that IW uses internally but it's mutated behind the scenes
    // and we don't want this SI to be used for anything. Yet, IW needs this to do maintenance
    // and lookup pooled readers etc.
    private readonly SegmentCommitInfo originalSi;
    private readonly LeafMetaData metaData;
    private readonly IBits liveDocs;
    private readonly IBits hardLiveDocs;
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
    internal SegmentReader(SegmentCommitInfo si, int createdVersionMajor, IOContext context)
    {
        this.si = si.Clone();
        this.originalSi = si;
        this.metaData = new LeafMetaData(createdVersionMajor, si.Info.MinVersion, si.Info.IndexSort, si.Info.HasBlocks);
        // We pull liveDocs/DV updates from disk:
        this.isNRT = false;
        core = new SegmentCoreReaders(si.Info.Dir, si, context);
        segDocValues = new SegmentDocValues();
        Codec codec = si.Info.Codec;
        try
        {
            if (si.HasDeletions)
            {
                // NOTE: the bitvector is stored using the regular directory, not cfs
                hardLiveDocs = liveDocs = codec.LiveDocsFormat.ReadLiveDocs(Directory, si, IOContext.Readonce);
            }
            else
            {
                if (Asserts.Enabled && !(si.DelCount == 0))
                    throw new InvalidOperationException("si.GetDelCount()==0");
                hardLiveDocs = liveDocs = null;
            }

            numDocs = si.Info.MaxDoc - si.DelCount;
            fieldInfos = InitFieldInfos();
            docValuesProducer = InitDocValuesProducer();
            if (Asserts.Enabled && !AssertLiveDocs(isNRT, hardLiveDocs, liveDocs))
                throw new InvalidOperationException("AssertLiveDocs(isNRT,hardLiveDocs,liveDocs)");
        }
        catch (Exception)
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
    internal SegmentReader(SegmentCommitInfo si, SegmentReader sr, IBits liveDocs, IBits hardLiveDocs, int numDocs, bool isNRT)
    {
        if (numDocs > si.Info.MaxDoc)
        {
            throw new ArgumentException("numDocs=" + numDocs + " but maxDoc=" + si.Info.MaxDoc);
        }

        if (liveDocs != null && liveDocs.Length != si.Info.MaxDoc)
        {
            throw new ArgumentException("maxDoc=" + si.Info.MaxDoc + " but liveDocs.size()=" + liveDocs.Length);
        }

        this.si = si.Clone();
        this.originalSi = si;
        this.metaData = sr.MetaData;
        this.liveDocs = liveDocs;
        this.hardLiveDocs = hardLiveDocs;
        if (Asserts.Enabled && !AssertLiveDocs(isNRT, hardLiveDocs, liveDocs))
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
        catch (Exception)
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

    private static bool AssertLiveDocs(bool isNRT, IBits hardLiveDocs, IBits liveDocs)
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
        if (fieldInfos.HasDocValues == false)
        {
            return null;
        }
        else
        {
            Directory dir;
            if (core.cfsReader != null)
            {
                dir = core.cfsReader;
            }
            else
            {
                dir = si.Info.Dir;
            }

            if (si.HasFieldUpdates)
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
        if (!si.HasFieldUpdates)
        {
            return core.coreFieldInfos;
        }
        else
        {
            // updates always outside of CFS
            FieldInfosFormat fisFormat = si.Info.Codec.FieldInfosFormat;
            string segmentSuffix = LongUtils.ToString(si.FieldInfosGen, Character.MaxRadix);
            return fisFormat.Read(si.Info.Dir, si.Info, segmentSuffix, IOContext.Readonce);
        }
    }

    public override IBits LiveDocs
    {
        get
        {
            EnsureOpen();
            return liveDocs;
        }
    }

    protected internal override void DoClose()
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

    public override FieldInfos FieldInfos
    {
        get
        {
            EnsureOpen();
            return fieldInfos;
        }
    }

    public override int NumDocs
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            return numDocs;
        }
    }

    public override int MaxDoc
    {
        get
        {
            // Don't call ensureOpen() here (it could affect performance)
            return si.Info.MaxDoc;
        }
    }

    public override TermVectorsReader TermVectorsReader
    {
        get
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
    }

    public override StoredFieldsReader FieldsReader
    {
        get
        {
            EnsureOpen();
            return core.fieldsReaderOrig.Clone();
        }
    }

    public override PointsReader PointsReader
    {
        get
        {
            EnsureOpen();
            return core.pointsReader;
        }
    }

    public override NormsProducer NormsReader
    {
        get
        {
            EnsureOpen();
            return core.normsProducer;
        }
    }

    public override DocValuesProducer DocValuesReader
    {
        get
        {
            EnsureOpen();
            return docValuesProducer;
        }
    }

    public override KnnVectorsReader VectorReader => core.knnVectorsReader;

    public override FieldsProducer PostingsReader
    {
        get
        {
            EnsureOpen();
            return core.fields;
        }
    }

    public override string ToString()
    {
        // SegmentInfo.toString takes dir and number of
        // *pending* deletions; so we reverse compute that here:
        return si.ToString(si.Info.MaxDoc - numDocs - si.DelCount);
    }

    /// <summary>
    /// Return the name of the segment this reader is reading.
    /// </summary>
    public string SegmentName => si.Info.Name;

    /// <summary>
    /// Return the SegmentInfoPerCommit of the segment this reader is reading.
    /// </summary>
    public SegmentCommitInfo SegmentInfo => si;

    /// <summary>
    /// Returns the directory this index resides in.
    /// </summary>
    public Directory Directory
    {
        get
        {
            // Don't ensureOpen here -- in certain cases, when a
            // cloned/reopened reader needs to commit, it may call
            // this method on the closed original reader
            return si.Info.Dir;
        }
    }

    private readonly CopyOnWriteArraySet<IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<IndexReader.ClosedListener>();
    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, (l) => l(readerCacheHelper.Key));
        }
    }

    private IndexReader.ICacheHelper readerCacheHelper;
    private sealed class AnonymousCacheHelper : IndexReader.ICacheHelper
    {
        private readonly IndexReader.CacheKey cacheKey = new IndexReader.CacheKey();
        public IndexReader.CacheKey Key => cacheKey;

        public void AddClosedListener(IndexReader.ClosedListener listener)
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

    public override ICacheHelper ReaderCacheHelper => readerCacheHelper;

    /// <summary>
    /// Wrap the cache helper of the core to add ensureOpen() calls that make sure users do not
    /// register closed listeners on closed indices.
    /// </summary>
    private IndexReader.ICacheHelper coreCacheHelper;
    private sealed class AnonymousCacheHelper1 : IndexReader.ICacheHelper
    {
        public IndexReader.CacheKey Key => this.pclass.core.CacheHelper.Key;

        public void AddClosedListener(IndexReader.ClosedListener listener)
        {
            this.pclass.EnsureOpen();
            this.pclass.core.CacheHelper.AddClosedListener(listener);
        }

        private readonly SegmentReader pclass;
        public AnonymousCacheHelper1(SegmentReader pclass)
        {
            this.pclass = pclass;
        }
    }

    public override ICacheHelper CoreCacheHelper => coreCacheHelper;

    public override LeafMetaData MetaData => metaData;

    /// <summary>
    /// Returns the original SegmentInfo passed to the segment reader on creation time. <see cref="SegmentInfo"/> returns a clone of this instance.
    /// </summary>
    internal SegmentCommitInfo OriginalSegmentInfo => originalSi;

    /// <summary>
    /// Returns the live docs that are not hard-deleted. This is an expert API to be used with
    /// soft-deletes to filter out document that hard deleted for instance due to aborted documents or
    /// to distinguish soft and hard deleted documents ie. a rolled back tombstone.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public IBits HardLiveDocs => hardLiveDocs;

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
        TestSecrets.SegmentReaderAccess = new AnonymousSegmentReaderAccess();
    }

    private sealed class AnonymousSegmentReaderAccess : ISegmentReaderAccess
    {
        public object GetCore(SegmentReader segmentReader)
        {
            return segmentReader.core;
        }
    }
}
