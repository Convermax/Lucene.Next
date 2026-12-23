using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Document;
using static Lucene.Index.CheckIndex.Status;
using static Lucene.Index.PointValues;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Util.ArrayUtil;
using Lucene.Util.Automaton;
using Lucene.Util.Hnsw;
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
using System.IO;
using Nito.Collections;
using System.Globalization;

namespace Lucene.Index;
public sealed class CheckIndex : IDisposable
{
    private readonly Lucene.Store.Directory dir;
    private readonly Lucene.Store.Lock writeLock;
    private readonly NumberFormat nf = NumberFormat.GetInstance(Locale.ROOT);
    private TextWriter infoStream;
    private volatile bool closed;
    /// <summary>
    /// Returned from {@link #checkIndex()} detailing the health and status of the index.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class Status
    {
        internal Status()
        {
        }

        /// <summary>
        /// True if no problems were found with the index.
        /// </summary>
        public bool clean;
        /// <summary>
        /// True if we were unable to locate and load the segments_N file.
        /// </summary>
        public bool missingSegments;

        /// <summary>
        /// Name of the segment whose {@code .si} file could not be read, when that is why {@link
        /// #missingSegments} is set; null when the commit point itself could not be parsed far enough to
        /// name a segment.
        /// </summary>
        public string brokenSegmentName;

        /// <summary>
        /// Name of latest segments_N file in the index.
        /// </summary>
        public string segmentsFileName;
        /// <summary>
        /// Number of segments in the index.
        /// </summary>
        public int numSegments;
        /// <summary>
        /// Empty unless you passed specific segments list to check as optional 3rd argument.
        /// </summary>
        /// <remarks>@seeCheckIndex#checkIndex(List)</remarks>
        public IList<string> segmentsChecked = new List<string>();
        /// <summary>
        /// True if the index was created with a newer version of Lucene than the CheckIndex tool.
        /// </summary>
        public bool toolOutOfDate;
        /// <summary>
        /// List of {@link SegmentInfoStatus} instances, detailing status of each segment.
        /// </summary>
        public IList<SegmentInfoStatus> segmentInfos = new List<SegmentInfoStatus>();
        /// <summary>
        /// Directory index is in.
        /// </summary>
        public Lucene.Store.Directory dir;
        /// <summary>
        /// SegmentInfos instance containing only segments that had no problems (this is used with the
        /// {@link CheckIndex#exorciseIndex} method to repair the index).
        /// </summary>
        internal SegmentInfos newSegments;
        /// <summary>
        /// How many documents will be lost to bad segments.
        /// </summary>
        public int totLoseDocCount;
        /// <summary>
        /// How many bad segments were found.
        /// </summary>
        public int numBadSegments;
        /// <summary>
        /// True if we checked only specific segments ({@link #checkIndex(List)} was called with non-null
        /// argument).
        /// </summary>
        public bool partial;
        /// <summary>
        /// The greatest segment name.
        /// </summary>
        public long maxSegmentName;
        /// <summary>
        /// Whether the SegmentInfos.counter is greater than any of the segments' names.
        /// </summary>
        public bool validCounter;
        /// <summary>
        /// Holds the userData of the last commit in the index
        /// </summary>
        public IDictionary<string, string> userData;
        /// <summary>
        /// Holds the status of each segment in the index. See {@link #segmentInfos}.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public class SegmentInfoStatus
        {
            internal SegmentInfoStatus()
            {
            }

            /// <summary>
            /// Name of the segment.
            /// </summary>
            public string name;
            /// <summary>
            /// Codec used to read this segment.
            /// </summary>
            public Codec codec;
            /// <summary>
            /// Document count (does not take deletions into account).
            /// </summary>
            public int maxDoc;
            /// <summary>
            /// True if segment is compound file format.
            /// </summary>
            public bool compound;
            /// <summary>
            /// Number of files referenced by this segment.
            /// </summary>
            public int numFiles;
            /// <summary>
            /// Net size (MB) of the files referenced by this segment.
            /// </summary>
            public double sizeMB;
            /// <summary>
            /// True if this segment has pending deletions.
            /// </summary>
            public bool hasDeletions;
            /// <summary>
            /// Current deletions generation.
            /// </summary>
            public long deletionsGen;
            /// <summary>
            /// True if we were able to open a CodecReader on this segment.
            /// </summary>
            public bool openReaderPassed;
            /// <summary>
            /// doc count in this segment
            /// </summary>
            public int toLoseDocCount;
            /// <summary>
            /// Map that includes certain debugging details that IndexWriter records into each segment it
            /// creates
            /// </summary>
            public IDictionary<string, string> diagnostics;
            /// <summary>
            /// Status for testing of livedocs
            /// </summary>
            public LiveDocStatus liveDocStatus;
            /// <summary>
            /// Status for testing of field infos
            /// </summary>
            public FieldInfoStatus fieldInfoStatus;
            /// <summary>
            /// Status for testing of field norms (null if field norms could not be tested).
            /// </summary>
            public FieldNormStatus fieldNormStatus;
            /// <summary>
            /// Status for testing of indexed terms (null if indexed terms could not be tested).
            /// </summary>
            public TermIndexStatus termIndexStatus;
            /// <summary>
            /// Status for testing of stored fields (null if stored fields could not be tested).
            /// </summary>
            public StoredFieldStatus storedFieldStatus;
            /// <summary>
            /// Status for testing of term vectors (null if term vectors could not be tested).
            /// </summary>
            public TermVectorStatus termVectorStatus;
            /// <summary>
            /// Status for testing of DocValues (null if DocValues could not be tested).
            /// </summary>
            public Lucene.Index.CheckIndex.Status.DocValuesStatus docValuesStatus;
            /// <summary>
            /// Status for testing of PointValues (null if PointValues could not be tested).
            /// </summary>
            public PointsStatus pointsStatus;
            /// <summary>
            /// Status of index sort
            /// </summary>
            public IndexSortStatus indexSortStatus;
            /// <summary>
            /// Status of vectors
            /// </summary>
            public VectorValuesStatus vectorValuesStatus;
            /// <summary>
            /// Status of HNSW graph
            /// </summary>
            public HnswGraphsStatus hnswGraphsStatus;
            /// <summary>
            /// Status of soft deletes
            /// </summary>
            public SoftDeletesStatus softDeletesStatus;
            /// <summary>
            /// Exception thrown during segment test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing livedocs
        /// </summary>
        public sealed class LiveDocStatus
        {
            internal LiveDocStatus()
            {
            }

            /// <summary>
            /// Number of deleted documents.
            /// </summary>
            public int numDeleted;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing field infos.
        /// </summary>
        public sealed class FieldInfoStatus
        {
            internal FieldInfoStatus()
            {
            }

            /// <summary>
            /// Number of fields successfully tested
            /// </summary>
            public long totFields = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing field norms.
        /// </summary>
        public sealed class FieldNormStatus
        {
            internal FieldNormStatus()
            {
            }

            /// <summary>
            /// Number of fields successfully tested
            /// </summary>
            public long totFields = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing term index.
        /// </summary>
        public sealed class TermIndexStatus
        {
            internal TermIndexStatus()
            {
            }

            /// <summary>
            /// Number of terms with at least one live doc.
            /// </summary>
            public long termCount = 0L;
            /// <summary>
            /// Number of terms with zero live docs.
            /// </summary>
            public long delTermCount = 0L;
            /// <summary>
            /// Total frequency across all terms.
            /// </summary>
            public long totFreq = 0L;
            /// <summary>
            /// Total number of positions.
            /// </summary>
            public long totPos = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
            /// <summary>
            /// Holds details of block allocations in the block tree terms dictionary (this is only set if
            /// the {@link PostingsFormat} for this segment uses block tree).
            /// </summary>
            public Dictionary<string, object> blockTreeStats = null;
        }

        /// <summary>
        /// Status from testing stored fields.
        /// </summary>
        public sealed class StoredFieldStatus
        {
            internal StoredFieldStatus()
            {
            }

            /// <summary>
            /// Number of documents tested.
            /// </summary>
            public int docCount = 0;
            /// <summary>
            /// Total number of stored fields tested.
            /// </summary>
            public long totFields = 0;
            /// <summary>
            /// Exception thrown during stored fields test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing stored fields.
        /// </summary>
        public sealed class TermVectorStatus
        {
            internal TermVectorStatus()
            {
            }

            /// <summary>
            /// Number of documents tested.
            /// </summary>
            public int docCount = 0;
            /// <summary>
            /// Total number of term vectors tested.
            /// </summary>
            public long totVectors = 0;
            /// <summary>
            /// Exception thrown during term vector test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing DocValues
        /// </summary>
        public sealed class DocValuesStatus
        {
            internal DocValuesStatus()
            {
            }

            /// <summary>
            /// Total number of docValues tested.
            /// </summary>
            public long totalValueFields;
            /// <summary>
            /// Total number of numeric fields
            /// </summary>
            public long totalNumericFields;
            /// <summary>
            /// Total number of binary fields
            /// </summary>
            public long totalBinaryFields;
            /// <summary>
            /// Total number of sorted fields
            /// </summary>
            public long totalSortedFields;
            /// <summary>
            /// Total number of sortednumeric fields
            /// </summary>
            public long totalSortedNumericFields;
            /// <summary>
            /// Total number of sortedset fields
            /// </summary>
            public long totalSortedSetFields;
            /// <summary>
            /// Total number of skipping index tested.
            /// </summary>
            public long totalSkippingIndex;
            /// <summary>
            /// Exception thrown during doc values test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing PointValues
        /// </summary>
        public sealed class PointsStatus
        {
            internal PointsStatus()
            {
            }

            /// <summary>
            /// Total number of values points tested.
            /// </summary>
            public long totalValuePoints;
            /// <summary>
            /// Total number of fields with points.
            /// </summary>
            public int totalValueFields;
            /// <summary>
            /// Exception thrown during point values test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing vector values
        /// </summary>
        public sealed class VectorValuesStatus
        {
            internal VectorValuesStatus()
            {
            }

            /// <summary>
            /// Total number of vector values tested.
            /// </summary>
            public long totalVectorValues;
            /// <summary>
            /// Total number of fields with vectors.
            /// </summary>
            public int totalKnnVectorFields;
            /// <summary>
            /// Exception thrown during vector values test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing a single HNSW graph
        /// </summary>
        public sealed class HnswGraphStatus
        {
            internal HnswGraphStatus()
            {
            }

            /// <summary>
            /// Number of nodes at each level
            /// </summary>
            public IList<int?> numNodesAtLevel;
            /// <summary>
            /// Connectedness at each level represented as a fraction
            /// </summary>
            public IList<string> connectednessAtLevel;
        }

        /// <summary>
        /// Status from testing all HNSW graphs
        /// </summary>
        public sealed class HnswGraphsStatus
        {
            internal HnswGraphsStatus()
            {
                this.hnswGraphsStatusByField = new Dictionary<string, HnswGraphStatus>();
            }

            /// <summary>
            /// Status of the HNSW graph keyed with field name
            /// </summary>
            public Dictionary<string, HnswGraphStatus> hnswGraphsStatusByField;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing index sort
        /// </summary>
        public sealed class IndexSortStatus
        {
            internal IndexSortStatus()
            {
            }

            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception error;
        }

        /// <summary>
        /// Status from testing soft deletes
        /// </summary>
        public sealed class SoftDeletesStatus
        {
            internal SoftDeletesStatus()
            {
            }

            /// <summary>
            /// Exception thrown during soft deletes test (null on success)
            /// </summary>
            public Exception error;
        }
    }

    /// <summary>
    /// Create a new CheckIndex on the directory.
    /// </summary>
    public CheckIndex(Lucene.Store.Directory dir) : this(dir, dir.ObtainLock(IndexWriter.WRITE_LOCK_NAME))
    {
    }

    /// <summary>
    /// Expert: create a directory with the specified lock. This should really not be used except for
    /// unit tests!!!! It exists only to support special tests (such as TestIndexWriterExceptions*),
    /// that would otherwise be more complicated to debug if they had to close the writer for each
    /// check.
    /// </summary>
    public CheckIndex(Lucene.Store.Directory dir, Lucene.Store.Lock writeLock)
    {
        this.dir = dir;
        this.writeLock = writeLock;
        this.infoStream = null;
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this instance is closed");
        }
    }

    public void Dispose()
    {
        closed = true;
        IOUtils.Dispose(writeLock);
    }

    private int level;
    /// <summary>
    /// Sets Level, the higher the value, the more additional checks are performed. This will likely
    /// drastically increase time it takes to run CheckIndex! See {@link Level}
    /// </summary>
    public void SetLevel(int v)
    {
        Level.CheckIfLevelInBounds(v);
        level = v;
    }

    /// <summary>
    /// See {@link #setLevel}.
    /// </summary>
    public int GetLevel()
    {
        return level;
    }

    private bool failFast;
    /// <summary>
    /// If true, just throw the original exception immediately when corruption is detected, rather than
    /// continuing to iterate to other segments looking for more corruption.
    /// </summary>
    public void SetFailFast(bool v)
    {
        failFast = v;
    }

    /// <summary>
    /// See {@link #setFailFast}.
    /// </summary>
    public bool GetFailFast()
    {
        return failFast;
    }

    private bool verbose;
    /// <summary>
    /// Set threadCount used for parallelizing index integrity checking.
    /// </summary>
    public void SetThreadCount(int tc)
    {
        if (tc <= 0)
        {
            throw new ArgumentException("setThreadCount requires a number larger than 0, but got: " + tc);
        }

        threadCount = tc;
    }

    private int threadCount = Runtime.GetRuntime().AvailableProcessors();
    /// <summary>
    /// Set infoStream where messages should go. If null, no messages are printed. If verbose is true
    /// then more details are printed.
    /// </summary>
    public void SetInfoStream(TextWriter @out, bool verbose)
    {
        infoStream = @out;
        this.verbose = verbose;
    }

    /// <summary>
    /// Set infoStream where messages should go. See {@link #setInfoStream(PrintStream,boolean)}.
    /// </summary>
    public void SetInfoStream(TextWriter @out)
    {
        SetInfoStream(@out, false);
    }

    private static void Msg(TextWriter @out, System.IO.MemoryStream msg)
    {
        if (@out != null)
        {
            @out.Println(msg.ToString(Encoding.UTF8));
        }
    }

    private static void Msg(TextWriter @out, string msg)
    {
        if (@out != null)
        {
            @out.Println(msg);
        }
    }

    /// <summary>
    /// Returns a {@link Status} instance detailing the state of the index.
    /// 
    /// <p>As this method checks every byte in the index, on a large index it can take quite a long
    /// time to run.
    /// 
    /// <p><b>WARNING</b>: make sure you only call this when the index is not opened by any writer.
    /// </summary>
    public Status DoCheckIndex()
    {
        return DoCheckIndex(null);
    }

    /// <summary>
    /// Returns a {@link Status} instance detailing the state of the index.
    /// </summary>
    /// <param name = "onlySegments">list of specific segment names to check
    ///     <p>As this method checks every byte in the specified segments, on a large index it can take
    ///     quite a long time to run.</param>
    public Status DoCheckIndex(IList<string> onlySegments)
    {
        ExecutorService executorService = null;
        // if threadCount == 1, then no executor is created and use the main thread to do index checking
        // sequentially
        if (threadCount > 1)
        {
            executorService = Executors.NewFixedThreadPool(threadCount, new NamedThreadFactory("async-check-index"));
        }

        Msg(infoStream, "Checking index with threadCount: " + threadCount);
        try
        {
            return DoCheckIndex(onlySegments, executorService);
        }
        finally
        {
            if (executorService != null)
            {
                executorService.Shutdown();
                try
                {
                    executorService.AwaitTermination(5, TimeUnit.SECONDS);
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    Msg(infoStream, "ERROR: Interrupted exception occurred when shutting down executor service");
                    if (infoStream != null)
                        e.PrintStackTrace(infoStream);
                }
                finally
                {
                    executorService.ShutdownNow();
                }
            }
        }
    }

    /// <summary>
    /// Returns a {@link Status} instance detailing the state of the index.
    /// 
    /// <p>This method allows caller to pass in customized ExecutorService to speed up the check.
    /// 
    /// <p><b>WARNING</b>: make sure you only call this when the index is not opened by any writer.
    /// </summary>
    public Status DoCheckIndex(IList<string> onlySegments, ExecutorService executorService)
    {
        EnsureOpen();
        long startNS = DummySystem.NanoTime();
        Status result = new Status();
        result.dir = dir;
        string[] files = dir.ListAll();
        string lastSegmentsFile = SegmentInfos.GetLastCommitSegmentsFileName(files);
        if (lastSegmentsFile == null)
        {
            throw new IndexNotFoundException("no segments* file found in " + dir + ": files: " + DummyArrays.ToString(files));
        }

        SegmentInfos lastCommit = null;
        IList<string> allSegmentsFiles = new List<string>();
        foreach (string fileName in files)
        {
            if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) && fileName.Equals(SegmentInfos.OLD_SEGMENTS_GEN) == false)
            {
                allSegmentsFiles.Add(fileName);
            }
        }

        // Sort descending by generation so that we always attempt to read the last commit first.  This
        // way if an index has a broken last commit AND a broken old commit, we report the last commit
        // error first:
        allSegmentsFiles.Sort(WrapperUtils.Create<string>((a, b) =>
        {
            long genA = SegmentInfos.GenerationFromSegmentsFileName(a);
            long genB = SegmentInfos.GenerationFromSegmentsFileName(b);
            // reversed natural sort (largest generation first):
            return -genA.CompareTo(genB);
        }));
        foreach (string fileName in allSegmentsFiles)
        {
            bool isLastCommit = fileName.Equals(lastSegmentsFile);
            SegmentInfos infos;
            try
            {
                // Do not use SegmentInfos.read(Directory) since the spooky
                // retrying it does is not necessary here (we hold the write lock):
                // always open old indices if codecs are around
                infos = SegmentInfos.ReadCommit(dir, fileName, 0);
            }
            catch (Exception t)
            {
                if (failFast)
                {
                    throw IOUtils.RethrowAlways(t);
                }

                string which = isLastCommit ? "latest" : "old (not latest)";

                string message;
                if (t is CorruptSegmentInfoException corrupt)
                {
                    // The commit point itself parsed far enough to name the segment, so say which one.
                    result.brokenSegmentName = corrupt.GetSegmentName();
                    message = "ERROR: could not read segment \"" + corrupt.GetSegmentName() + "\" referenced by the " + which + " commit point in segments file \"" + fileName + "\": its " + corrupt.GetSegmentName() + ".si is missing or corrupt";
                }
                else
                {
                    message = "ERROR: could not read " + which + " commit point from segments file \"" + fileName + "\" in directory";
                }

                Msg(infoStream, message);
                result.missingSegments = true;
                if (infoStream != null)
                {
                    t.PrintStackTrace(infoStream);
                }

                return result;
            }

            if (isLastCommit)
            {
                // record the latest commit point: we will deeply check all segments referenced by it
                lastCommit = infos;
            }
        }

        // we know there is a lastSegmentsFileName, so we must've attempted to load it in the above for
        // loop.  if it failed to load, we threw the exception (fastFail == true) or we returned the
        // failure (fastFail == false).  so if we get here, we should // always have a valid lastCommit:
        if (Asserts.Enabled && !(lastCommit != null))
            throw new InvalidOperationException("lastCommit!=null");
        if (lastCommit == null)
        {
            Msg(infoStream, "ERROR: could not read any segments file in directory");
            result.missingSegments = true;
            return result;
        }

        if (infoStream != null)
        {
            int maxDoc = 0;
            int delCount = 0;
            foreach (SegmentCommitInfo info in lastCommit)
            {
                maxDoc += info.info.MaxDoc() + info.GetDelCount();
                delCount += info.GetDelCount();
            }

            infoStream.Printf(Locale.ROOT, "%.2f%% total deletions; %d documents; %d deletions%n", maxDoc == 0 ? 0 : 100.0 * delCount / maxDoc, maxDoc, delCount);
        }

        // find the oldest and newest segment versions
        Lucene.Util.Version oldest = null;
        Lucene.Util.Version newest = null;
        string oldSegs = null;
        foreach (SegmentCommitInfo si in lastCommit)
        {
            Lucene.Util.Version version = si.info.GetVersion();
            if (version == null)
            {
                // pre-3.1 segment
                oldSegs = "pre-3.1";
            }
            else
            {
                if (oldest == null || version.OnOrAfter(oldest) == false)
                {
                    oldest = version;
                }

                if (newest == null || version.OnOrAfter(newest))
                {
                    newest = version;
                }
            }
        }

        int numSegments = lastCommit.Count();
        string segmentsFileName = lastCommit.GetSegmentsFileName();
        result.segmentsFileName = segmentsFileName;
        result.numSegments = numSegments;
        result.userData = lastCommit.GetUserData();
        string userDataString;
        if (lastCommit.GetUserData().Count > 0)
        {
            userDataString = " userData=" + lastCommit.GetUserData();
        }
        else
        {
            userDataString = "";
        }

        string versionString = "";
        if (oldSegs != null)
        {
            if (newest != null)
            {
                versionString = "versions=[" + oldSegs + " .. " + newest + "]";
            }
            else
            {
                versionString = "version=" + oldSegs;
            }
        }
        else if (newest != null)
        {
            // implies oldest != null
            versionString = oldest.Equals(newest) ? ("version=" + oldest) : ("versions=[" + oldest + " .. " + newest + "]");
        }

        Msg(infoStream, "Segments file=" + segmentsFileName + " numSegments=" + numSegments + " " + versionString + " id=" + StringHelper.IdToString(lastCommit.GetId()) + userDataString);
        if (onlySegments != null)
        {
            result.partial = true;
            if (infoStream != null)
            {
                infoStream.Print("\nChecking only these segments:");
                foreach (string s in onlySegments)
                {
                    infoStream.Print(" " + s);
                }
            }

            result.segmentsChecked.AddAll(onlySegments);
            Msg(infoStream, ":");
        }

        result.newSegments = lastCommit.Clone();
        result.newSegments.Clear();
        result.maxSegmentName = -1;
        // checks segments sequentially
        if (executorService == null)
        {
            for (int i = 0; i < numSegments; i++)
            {
                SegmentCommitInfo info = lastCommit.Info(i);
                UpdateMaxSegmentName(result, info);
                if (onlySegments != null && !onlySegments.Contains(info.info.name))
                {
                    continue;
                }

                Msg(infoStream, (1 + i) + " of " + numSegments + ": name=" + info.info.name + " maxDoc=" + info.info.MaxDoc());
                Status.SegmentInfoStatus segmentInfoStatus = TestSegment(lastCommit, info, infoStream);
                ProcessSegmentInfoStatusResult(result, info, segmentInfoStatus);
            }
        }
        else
        {
            System.IO.MemoryStream[] outputs = new System.IO.MemoryStream[numSegments];
            CompletableFuture<Status.SegmentInfoStatus>[] futures = new CompletableFuture<Status.SegmentInfoStatus>[numSegments];
            // checks segments concurrently
            IList<SegmentCommitInfo> segmentCommitInfos = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo sci in lastCommit)
            {
                segmentCommitInfos.Add(sci);
            }

            // sort segmentCommitInfos by segment size, as smaller segment tends to finish faster, and
            // hence its output can be printed out faster
            segmentCommitInfos.Sort(WrapperUtils.Create<SegmentCommitInfo>((info1, info2) =>
            {
                try
                {
                    return info1.SizeInBytes().CompareTo(info2.SizeInBytes());
                }
                catch (System.IO.IOException e)
                {
                    Msg(infoStream, "ERROR: IOException occurred when comparing SegmentCommitInfo file sizes");
                    if (infoStream != null)
                        e.PrintStackTrace(infoStream);
                    return 0;
                }
            }));
            // start larger segments earlier
            for (int i = numSegments - 1; i >= 0; i--)
            {
                SegmentCommitInfo info = segmentCommitInfos[i];
                UpdateMaxSegmentName(result, info);
                if (onlySegments != null && !onlySegments.Contains(info.info.name))
                {
                    continue;
                }

                SegmentInfos finalSis = lastCommit;
                System.IO.MemoryStream output = new System.IO.MemoryStream();
                StreamWriter stream = new StreamWriter(output, Encoding.UTF8);
                stream.AutoFlush = true;
                Msg(stream, (1 + i) + " of " + numSegments + ": name=" + info.info.name + " maxDoc=" + info.info.MaxDoc());
                outputs[i] = output;
                futures[i] = RunAsyncSegmentCheck<SegmentInfoStatus>((() => TestSegment(finalSis, info, stream)), executorService);
            }

            for (int i = 0; i < numSegments; i++)
            {
                SegmentCommitInfo info = segmentCommitInfos[i];
                if (onlySegments != null && !onlySegments.Contains(info.info.name))
                {
                    continue;
                }

                System.IO.MemoryStream output = outputs[i];
                // print segment results in order
                Status.SegmentInfoStatus segmentInfoStatus = null;
                try
                {
                    segmentInfoStatus = futures[i].Get();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    // the segment test output should come before interrupted exception message that follows,
                    // hence it's not emitted from finally clause
                    Msg(infoStream, output);
                    Msg(infoStream, "ERROR: Interrupted exception occurred when getting segment check result for segment " + info.info.name);
                    if (infoStream != null)
                        e.PrintStackTrace(infoStream);
                }
                catch (ExecutionException e)
                {
                    Msg(infoStream, output.ToString(Encoding.UTF8));
                    if (Asserts.Enabled && !(failFast))
                        throw new InvalidOperationException("failFast");
                    throw new CheckIndexException("Segment " + info.info.name + " check failed.", e.GetCause());
                }

                Msg(infoStream, output);
                ProcessSegmentInfoStatusResult(result, info, segmentInfoStatus);
            }
        }

        if (0 == result.numBadSegments)
        {
            result.clean = true;
        }
        else
        {
            Msg(infoStream, "WARNING: " + result.numBadSegments + " broken segments (containing " + result.totLoseDocCount + " documents) detected");
        }

        result.validCounter = result.maxSegmentName < lastCommit.counter;
        if (result.validCounter == false)
        {
            result.clean = false;
            result.newSegments.counter = result.maxSegmentName + 1;
            Msg(infoStream, "ERROR: Next segment name counter " + lastCommit.counter + " is not greater than max segment name " + result.maxSegmentName);
        }

        if (result.clean)
        {
            Msg(infoStream, "No problems were detected with this index.\n");
        }

        Msg(infoStream, String.Format(Locale.ROOT, "Took {0:F3} sec total.", NsToSec(DummySystem.NanoTime() - startNS)));
        return result;
    }

    private void UpdateMaxSegmentName(Status result, SegmentCommitInfo info)
    {
        long segmentName = LongUtils.ToInt64(info.info.name.Substring(1), Character.MaxRadix);
        if (segmentName > result.maxSegmentName)
        {
            result.maxSegmentName = segmentName;
        }
    }

    private void ProcessSegmentInfoStatusResult(Status result, SegmentCommitInfo info, Status.SegmentInfoStatus segmentInfoStatus)
    {
        result.segmentInfos.Add(segmentInfoStatus);
        if (segmentInfoStatus.error != null)
        {
            result.totLoseDocCount += segmentInfoStatus.toLoseDocCount;
            result.numBadSegments++;
        }
        else
        {
            // Keeper
            result.newSegments.Add(info.Clone());
        }
    }

    private CompletableFuture<R> RunAsyncSegmentCheck<R>(Callable<R> asyncCallable, ExecutorService executorService)
    {
        return CompletableFuture<R>.SupplyAsync(CallableToSupplier(asyncCallable), executorService);
    }

    private Func<T> CallableToSupplier<T>(Callable<T> callable)
    {
        return (() =>
        {
            try
            {
                return callable();
            }
            catch (Exception e)
            {
                throw new CompletionException(nameof(Exception), e);
            }
        });
    }

    private Status.SegmentInfoStatus TestSegment(SegmentInfos sis, SegmentCommitInfo info, TextWriter infoStream)
    {
        Status.SegmentInfoStatus segInfoStat = new Status.SegmentInfoStatus();
        segInfoStat.name = info.info.name;
        segInfoStat.maxDoc = info.info.MaxDoc();
        Lucene.Util.Version version = info.info.GetVersion();
        if (info.info.MaxDoc() <= 0)
        {
            throw new CheckIndexException("illegal number of documents: maxDoc=" + info.info.MaxDoc());
        }

        int toLoseDocCount = info.info.MaxDoc();
        SegmentReader reader = null;
        try
        {
            Msg(infoStream, "    version=" + (version == null ? "3.0" : version));
            Msg(infoStream, "    id=" + StringHelper.IdToString(info.info.GetId()));
            Codec codec = info.info.GetCodec();
            Msg(infoStream, "    codec=" + codec);
            segInfoStat.codec = codec;
            Msg(infoStream, "    compound=" + info.info.GetUseCompoundFile());
            segInfoStat.compound = info.info.GetUseCompoundFile();
            Msg(infoStream, "    numFiles=" + info.Files().Count);
            Sort indexSort = info.info.GetIndexSort();
            if (indexSort != null)
            {
                Msg(infoStream, "    sort=" + indexSort);
            }

            segInfoStat.numFiles = info.Files().Count;
            segInfoStat.sizeMB = info.SizeInBytes() / (1024.0 * 1024.0);
            // nf#format is not thread-safe, and would generate random non-valid results in concurrent
            // setting
            lock (nf)
            {
                Msg(infoStream, "    size (MB)=" + nf.Format(segInfoStat.sizeMB));
            }

            IDictionary<string, string> diagnostics = info.info.GetDiagnostics();
            segInfoStat.diagnostics = diagnostics;
            if (diagnostics.Count > 0)
            {
                Msg(infoStream, "    diagnostics = " + diagnostics);
            }

            if (info.HasDeletions() == false)
            {
                Msg(infoStream, "    no deletions");
                segInfoStat.hasDeletions = false;
            }
            else
            {
                Msg(infoStream, "    has deletions [delGen=" + info.GetDelGen() + "]");
                segInfoStat.hasDeletions = true;
                segInfoStat.deletionsGen = info.GetDelGen();
            }

            long startOpenReaderNS = DummySystem.NanoTime();
            if (infoStream != null)
                infoStream.Print("    test: open reader.........");
            reader = new SegmentReader(info, sis.GetIndexCreatedVersionMajor(), IOContext.DEFAULT);
            Msg(infoStream, String.Format(Locale.ROOT, "OK [took {0:F3} sec]", NsToSec(DummySystem.NanoTime() - startOpenReaderNS)));
            segInfoStat.openReaderPassed = true;
            long startIntegrityNS = DummySystem.NanoTime();
            if (infoStream != null)
                infoStream.Print("    test: check integrity.....");
            reader.CheckIntegrity();
            Msg(infoStream, String.Format(Locale.ROOT, "OK [took {0:F3} sec]", NsToSec(DummySystem.NanoTime() - startIntegrityNS)));
            if (reader.MaxDoc() != info.info.MaxDoc())
            {
                throw new CheckIndexException("SegmentReader.maxDoc() " + reader.MaxDoc() + " != SegmentInfo.maxDoc " + info.info.MaxDoc());
            }

            int numDocs = reader.NumDocs();
            toLoseDocCount = numDocs;
            if (reader.HasDeletions())
            {
                if (numDocs != info.info.MaxDoc() - info.GetDelCount())
                {
                    throw new CheckIndexException("delete count mismatch: info=" + (info.info.MaxDoc() - info.GetDelCount()) + " vs reader=" + numDocs);
                }

                if ((info.info.MaxDoc() - numDocs) > reader.MaxDoc())
                {
                    throw new CheckIndexException("too many deleted docs: maxDoc()=" + reader.MaxDoc() + " vs del count=" + (info.info.MaxDoc() - numDocs));
                }

                if (info.info.MaxDoc() - numDocs != info.GetDelCount())
                {
                    throw new CheckIndexException("delete count mismatch: info=" + info.GetDelCount() + " vs reader=" + (info.info.MaxDoc() - numDocs));
                }
            }
            else
            {
                if (info.GetDelCount() != 0)
                {
                    throw new CheckIndexException("delete count mismatch: info=" + info.GetDelCount() + " vs reader=" + (info.info.MaxDoc() - numDocs));
                }
            }

            if (level >= Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS)
            {
                // Test Livedocs
                segInfoStat.liveDocStatus = TestLiveDocs(reader, infoStream, failFast);
                // Test Fieldinfos
                segInfoStat.fieldInfoStatus = TestFieldInfos(reader, infoStream, failFast);
                // Test Field Norms
                segInfoStat.fieldNormStatus = TestFieldNorms(reader, infoStream, failFast);
                // Test the Term Index
                segInfoStat.termIndexStatus = TestPostings(reader, infoStream, verbose, level, failFast);
                // Test Stored Fields
                segInfoStat.storedFieldStatus = TestStoredFields(reader, infoStream, failFast);
                // Test Term Vectors
                segInfoStat.termVectorStatus = TestTermVectors(reader, infoStream, verbose, level, failFast);
                // Test Docvalues
                segInfoStat.docValuesStatus = TestDocValues(reader, infoStream, failFast);
                // Test PointValues
                segInfoStat.pointsStatus = TestPoints(reader, infoStream, failFast);
                // Test FloatVectorValues and ByteVectorValues
                segInfoStat.vectorValuesStatus = TestVectors(reader, infoStream, failFast);
                // Test HNSW graph
                segInfoStat.hnswGraphsStatus = TestHnswGraphs(reader, infoStream, failFast);
                // Test Index Sort
                if (indexSort != null)
                {
                    segInfoStat.indexSortStatus = TestSort(reader, indexSort, infoStream, failFast);
                }

                // Test Soft Deletes
                string softDeletesField = reader.GetFieldInfos().GetSoftDeletesField();
                if (softDeletesField != null)
                {
                    segInfoStat.softDeletesStatus = CheckSoftDeletes(softDeletesField, info, reader, infoStream, failFast);
                }

                // Rethrow the first exception we encountered
                //  This will cause stats for failed segments to be incremented properly
                // We won't be able to (easily) stop check running in another thread, so we may as well
                // wait for all of them to complete before we proceed, and that we don't throw
                // CheckIndexException
                // below while the segment part check may still print out messages
                if (segInfoStat.liveDocStatus.error != null)
                {
                    throw new CheckIndexException("Live docs test failed", segInfoStat.liveDocStatus.error);
                }
                else if (segInfoStat.fieldInfoStatus.error != null)
                {
                    throw new CheckIndexException("Field Info test failed", segInfoStat.fieldInfoStatus.error);
                }
                else if (segInfoStat.fieldNormStatus.error != null)
                {
                    throw new CheckIndexException("Field Norm test failed", segInfoStat.fieldNormStatus.error);
                }
                else if (segInfoStat.termIndexStatus.error != null)
                {
                    throw new CheckIndexException("Term Index test failed", segInfoStat.termIndexStatus.error);
                }
                else if (segInfoStat.storedFieldStatus.error != null)
                {
                    throw new CheckIndexException("Stored Field test failed", segInfoStat.storedFieldStatus.error);
                }
                else if (segInfoStat.termVectorStatus.error != null)
                {
                    throw new CheckIndexException("Term Vector test failed", segInfoStat.termVectorStatus.error);
                }
                else if (segInfoStat.docValuesStatus.error != null)
                {
                    throw new CheckIndexException("DocValues test failed", segInfoStat.docValuesStatus.error);
                }
                else if (segInfoStat.pointsStatus.error != null)
                {
                    throw new CheckIndexException("Points test failed", segInfoStat.pointsStatus.error);
                }
                else if (segInfoStat.vectorValuesStatus.error != null)
                {
                    throw new CheckIndexException("Vectors test failed", segInfoStat.vectorValuesStatus.error);
                }
                else if (segInfoStat.indexSortStatus != null && segInfoStat.indexSortStatus.error != null)
                {
                    throw new CheckIndexException("Index Sort test failed", segInfoStat.indexSortStatus.error);
                }
                else if (segInfoStat.softDeletesStatus != null && segInfoStat.softDeletesStatus.error != null)
                {
                    throw new CheckIndexException("Soft Deletes test failed", segInfoStat.softDeletesStatus.error);
                }
            }

            Msg(infoStream, "");
        }
        catch (Exception t)
        {
            if (failFast)
            {
                throw;
                throw IOUtils.RethrowAlways(t);
            }

            segInfoStat.error = t;
            segInfoStat.toLoseDocCount = toLoseDocCount;
            Msg(infoStream, "FAILED");
            string comment;
            comment = "exorciseIndex() would remove reference to this segment";
            Msg(infoStream, "    WARNING: " + comment + "; full exception:");
            if (infoStream != null)
                t.PrintStackTrace(infoStream);
            Msg(infoStream, "");
        }
        finally
        {
            if (reader != null)
                reader.Dispose();
        }

        return segInfoStat;
    }

    /// <summary>
    /// Tests index sort order.
    /// </summary>
    public static Status.IndexSortStatus TestSort(CodecReader reader, Sort sort, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.IndexSortStatus status = new Status.IndexSortStatus();
        if (sort != null)
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: index sort..........");
            }

            SortField[] fields = sort.GetSort();
            int[] reverseMul = new int[fields.Length];
            LeafFieldComparator[] comparators = new LeafFieldComparator[fields.Length];
            LeafReaderContext readerContext = new LeafReaderContext(reader);
            for (int i = 0; i < fields.Length; i++)
            {
                reverseMul[i] = fields[i].GetReverse() ? -1 : 1;
                comparators[i] = fields[i].GetComparator(1, Pruning.NONE).GetLeafComparator(readerContext);
            }

            try
            {
                LeafMetaData metaData = reader.GetMetaData();
                FieldInfos fieldInfos = reader.GetFieldInfos();
                if (metaData.hasBlocks && fieldInfos.GetParentField() == null && metaData.createdVersionMajor >= Util.Version.LUCENE_10_0_0.major)
                {
                    throw new InvalidOperationException("parent field is not set but the index has document blocks and was created with version: " + metaData.createdVersionMajor);
                }

                DocIdSetIterator iter;
                if (metaData.hasBlocks && fieldInfos.GetParentField() != null)
                {
                    iter = reader.GetNumericDocValues(fieldInfos.GetParentField());
                }
                else
                {
                    iter = DocIdSetIterator.All(reader.MaxDoc());
                }

                int prevDoc = iter.NextDoc();
                int nextDoc;
                while ((nextDoc = iter.NextDoc()) != NO_MORE_DOCS)
                {
                    int cmp = 0;
                    for (int i = 0; i < comparators.Length; i++)
                    {
                        // TODO: would be better if copy() didn't cause a term lookup in TermOrdVal & co,
                        // the segments are always the same here...
                        comparators[i].Copy(0, prevDoc);
                        comparators[i].SetBottom(0);
                        cmp = reverseMul[i] * comparators[i].CompareBottom(nextDoc);
                        if (cmp != 0)
                        {
                            break;
                        }
                    }

                    if (cmp > 0)
                    {
                        throw new CheckIndexException("segment has indexSort=" + sort + " but docID=" + (prevDoc) + " sorts after docID=" + nextDoc);
                    }

                    prevDoc = nextDoc;
                }

                Msg(infoStream, String.Format(Locale.ROOT, "OK [took {0:F3} sec]", NsToSec(DummySystem.NanoTime() - startNS)));
            }
            catch (Exception e)
            {
                if (failFast)
                {
                    throw IOUtils.RethrowAlways(e);
                }

                Msg(infoStream, "ERROR [" + e.Message + "]");
                status.error = e;
                if (infoStream != null)
                {
                    e.PrintStackTrace(infoStream);
                }
            }
        }

        return status;
    }

    /// <summary>
    /// Test live docs.
    /// </summary>
    public static Status.LiveDocStatus TestLiveDocs(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.LiveDocStatus status = new Status.LiveDocStatus();
        try
        {
            if (infoStream != null)
                infoStream.Print("    test: check live docs.....");
            int numDocs = reader.NumDocs();
            if (reader.HasDeletions())
            {
                Bits liveDocs = reader.GetLiveDocs();
                if (liveDocs == null)
                {
                    throw new CheckIndexException("segment should have deletions, but liveDocs is null");
                }
                else
                {
                    int numLive = BitsCardinality(liveDocs);
                    if (numLive != numDocs)
                    {
                        throw new CheckIndexException("liveDocs count mismatch: info=" + numDocs + ", vs bits=" + numLive);
                    }
                }

                status.numDeleted = reader.NumDeletedDocs();
                Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} deleted docs] [took {1:F3} sec]", status.numDeleted, NsToSec(DummySystem.NanoTime() - startNS)));
            }
            else
            {
                Bits liveDocs = reader.GetLiveDocs();
                if (liveDocs != null)
                {
                    // it's ok for it to be non-null here, as long as none are set right?
                    for (int j = 0; j < liveDocs.Length(); j++)
                    {
                        if (liveDocs[j] == false)
                        {
                            throw new CheckIndexException("liveDocs mismatch: info says no deletions but doc " + j + " is deleted.");
                        }
                    }
                }

                Msg(infoStream, String.Format(Locale.ROOT, "OK [took {0:F3} sec]", (NsToSec(DummySystem.NanoTime() - startNS))));
            }
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Returns the cardinality of the given {@code Bits}.
    /// 
    /// <p>This method processes bits in batches of 1024 using {@link Bits#applyMask} and {@link
    /// FixedBitSet#cardinality}, which is faster than checking bits one by one.
    /// </summary>
    internal static int BitsCardinality(Bits bits)
    {
        int cardinality = 0;
        FixedBitSet copy = new FixedBitSet(1024);
        for (int offset = 0; offset < bits.Length(); offset += copy.Length())
        {
            int numBitsToCopy = Math.Min(bits.Length() - offset, copy.Length());
            copy.Set(0, copy.Length());
            if (numBitsToCopy < copy.Length())
            {
                // Clear ghost bits
                copy.Clear(numBitsToCopy, copy.Length());
            }

            bits.ApplyMask(copy, offset);
            cardinality += copy.Cardinality();
        }

        return cardinality;
    }

    /// <summary>
    /// Test field infos.
    /// </summary>
    public static Status.FieldInfoStatus TestFieldInfos(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.FieldInfoStatus status = new Status.FieldInfoStatus();
        try
        {
            // Test Field Infos
            if (infoStream != null)
            {
                infoStream.Print("    test: field infos.........");
            }

            FieldInfos fieldInfos = reader.GetFieldInfos();
            foreach (FieldInfo f in fieldInfos)
            {
                f.CheckConsistency();
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} fields] [took {1:F3} sec]", fieldInfos.Size(), NsToSec(DummySystem.NanoTime() - startNS)));
            status.totFields = fieldInfos.Count();
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Test field norms.
    /// </summary>
    public static Status.FieldNormStatus TestFieldNorms(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.FieldNormStatus status = new Status.FieldNormStatus();
        try
        {
            // Test Field Norms
            if (infoStream != null)
            {
                infoStream.Print("    test: field norms.........");
            }

            NormsProducer normsReader = reader.GetNormsReader();
            if (normsReader != null)
            {
                normsReader = normsReader.GetMergeInstance();
            }

            foreach (FieldInfo info in reader.GetFieldInfos())
            {
                if (info.HasNorms())
                {
                    CheckNumericDocValues(info.name, normsReader.GetNorms(info), normsReader.GetNorms(info));
                    CheckBulkFetchNumericDocValues(info.name, normsReader.GetNorms(info), normsReader.GetNorms(info), reader.MaxDoc());
                    ++status.totFields;
                }
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} fields] [took {1:F3} sec]", status.totFields, NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// checks Fields api is consistent with itself. searcher is optional, to verify with queries. Can
    /// be null.
    /// </summary>
    private static Status.TermIndexStatus CheckFields(Fields fields, Bits liveDocs, int maxDoc, FieldInfos fieldInfos, NormsProducer normsProducer, bool doPrint, bool isVectors, TextWriter infoStream, bool verbose, int level)
    {
        // TODO: we should probably return our own stats thing...?!
        long startNS;
        if (doPrint)
        {
            startNS = DummySystem.NanoTime();
        }
        else
        {
            startNS = 0;
        }

        Status.TermIndexStatus status = new Status.TermIndexStatus();
        int computedFieldCount = 0;
        PostingsEnum postings = null;
        PostingsEnum bulkPostings = null;
        string lastField = null;
        foreach (string field in fields)
        {
            // MultiFieldsEnum relies upon this order...
            if (lastField != null && string.CompareOrdinal(field, lastField) <= 0)
            {
                throw new CheckIndexException("fields out of order: lastField=" + lastField + " field=" + field);
            }

            lastField = field;
            // check that the field is in fieldinfos, and is indexed.
            // TODO: add a separate test to check this for different reader impls
            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            if (fieldInfo == null)
            {
                throw new CheckIndexException("fieldsEnum inconsistent with fieldInfos, no fieldInfos for: " + field);
            }

            if (fieldInfo.GetIndexOptions() == IndexOptions.NONE)
            {
                throw new CheckIndexException("fieldsEnum inconsistent with fieldInfos, isIndexed == false for: " + field);
            }

            // TODO: really the codec should not return a field
            // from FieldsEnum if it has no Terms... but we do
            // this today:
            // assert fields.terms(field) != null;
            computedFieldCount++;
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                continue;
            }

            if (terms.GetDocCount() > maxDoc)
            {
                throw new CheckIndexException("docCount > maxDoc for field: " + field + ", docCount=" + terms.GetDocCount() + ", maxDoc=" + maxDoc);
            }

            bool hasFreqs = terms.HasFreqs();
            bool hasPositions = terms.HasPositions();
            bool hasPayloads = terms.HasPayloads();
            bool hasOffsets = terms.HasOffsets();
            BytesRef maxTerm;
            BytesRef minTerm;
            if (isVectors)
            {
                // Term vectors impls can be very slow for getMax
                maxTerm = null;
                minTerm = null;
            }
            else
            {
                BytesRef bb = terms.GetMin();
                if (bb != null)
                {
                    if (Asserts.Enabled && !(bb.IsValid()))
                        throw new InvalidOperationException("bb.IsValid()");
                    minTerm = BytesRef.DeepCopyOf(bb);
                }
                else
                {
                    minTerm = null;
                }

                bb = terms.GetMax();
                if (bb != null)
                {
                    if (Asserts.Enabled && !(bb.IsValid()))
                        throw new InvalidOperationException("bb.IsValid()");
                    maxTerm = BytesRef.DeepCopyOf(bb);
                    if (minTerm == null)
                    {
                        throw new CheckIndexException("field \"" + field + "\" has null minTerm but non-null maxTerm");
                    }
                }
                else
                {
                    maxTerm = null;
                    if (minTerm != null)
                    {
                        throw new CheckIndexException("field \"" + field + "\" has non-null minTerm but null maxTerm");
                    }
                }
            }

            // term vectors cannot omit TF:
            bool expectedHasFreqs = (isVectors || fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS));
            if (hasFreqs != expectedHasFreqs)
            {
                throw new CheckIndexException("field \"" + field + "\" should have hasFreqs=" + JavaText.Format(expectedHasFreqs) + " but got " + JavaText.Format(hasFreqs));
            }

            if (isVectors == false)
            {
                bool expectedHasPositions = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                if (hasPositions != expectedHasPositions)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasPositions=" + JavaText.Format(expectedHasPositions) + " but got " + JavaText.Format(hasPositions));
                }

                bool expectedHasPayloads = fieldInfo.HasPayloads();
                if (hasPayloads != expectedHasPayloads)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasPayloads=" + JavaText.Format(expectedHasPayloads) + " but got " + JavaText.Format(hasPayloads));
                }

                bool expectedHasOffsets = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
                if (hasOffsets != expectedHasOffsets)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasOffsets=" + JavaText.Format(expectedHasOffsets) + " but got " + JavaText.Format(hasOffsets));
                }
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            bool hasOrd = true;
            long termCountStart = status.delTermCount + status.termCount;
            BytesRefBuilder lastTerm = null;
            long sumTotalTermFreq = 0;
            long sumDocFreq = 0;
            FixedBitSet visitedDocs = new FixedBitSet(maxDoc);
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                if (Asserts.Enabled && !(term.IsValid()))
                    throw new InvalidOperationException("term.IsValid()");
                // make sure terms arrive in order according to
                // the comp
                if (lastTerm == null)
                {
                    lastTerm = new BytesRefBuilder();
                    lastTerm.CopyBytes(term);
                }
                else
                {
                    if (lastTerm.Get().CompareTo(term) >= 0)
                    {
                        throw new CheckIndexException("terms out of order: lastTerm=" + lastTerm.Get() + " term=" + term);
                    }

                    lastTerm.CopyBytes(term);
                }

                if (isVectors == false)
                {
                    if (minTerm == null)
                    {
                        // We checked this above:
                        if (Asserts.Enabled && !(maxTerm == null))
                            throw new InvalidOperationException("maxTerm==null");
                        throw new CheckIndexException("field=\"" + field + "\": invalid term: term=" + term + ", minTerm=" + minTerm);
                    }

                    if (term.CompareTo(minTerm) < 0)
                    {
                        throw new CheckIndexException("field=\"" + field + "\": invalid term: term=" + term + ", minTerm=" + minTerm);
                    }

                    if (term.CompareTo(maxTerm) > 0)
                    {
                        throw new CheckIndexException("field=\"" + field + "\": invalid term: term=" + term + ", maxTerm=" + maxTerm);
                    }
                }

                int docFreq = termsEnum.DocFreq();
                if (docFreq <= 0)
                {
                    throw new CheckIndexException("docfreq: " + docFreq + " is out of bounds");
                }

                sumDocFreq += docFreq;
                postings = termsEnum.Postings(postings, PostingsEnum.ALL);
                bulkPostings = termsEnum.Postings(bulkPostings, PostingsEnum.ALL);
                bulkPostings.NextDoc();
                DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
                int bufferIndex = 0;
                if (hasFreqs == false)
                {
                    if (termsEnum.TotalTermFreq() != termsEnum.DocFreq())
                    {
                        throw new CheckIndexException("field \"" + field + "\" hasFreqs is false, but TermsEnum.totalTermFreq()=" + termsEnum.TotalTermFreq() + " (should be " + termsEnum.DocFreq() + ")");
                    }
                }

                if (hasOrd)
                {
                    long ord = -1;
                    try
                    {
                        ord = termsEnum.Ord();
                    }
                    catch (NotSupportedException _)
                    {
                        hasOrd = false;
                    }

                    if (hasOrd)
                    {
                        long ordExpected = status.delTermCount + status.termCount - termCountStart;
                        if (ord != ordExpected)
                        {
                            throw new CheckIndexException("ord mismatch: TermsEnum has ord=" + ord + " vs actual=" + ordExpected);
                        }
                    }
                }

                int lastDoc = -1;
                int docCount = 0;
                bool hasNonDeletedDocs = false;
                long totalTermFreq = 0;
                while (true)
                {
                    int doc = postings.NextDoc();
                    if (doc == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    visitedDocs.Set(doc);
                    int freq = postings.Freq();
                    if (freq <= 0)
                    {
                        throw new CheckIndexException("term " + term + ": doc " + doc + ": freq " + freq + " is out of bounds");
                    }

                    if (bufferIndex == buffer.size)
                    {
                        bulkPostings.NextPostings((int)(Math.Min(int.MaxValue, bulkPostings.DocID() + 64L)), buffer);
                        bufferIndex = 0;
                    }

                    if (bufferIndex >= buffer.size)
                    {
                        throw new CheckIndexException("Doc " + doc + " not found by PostingsEnum#nextPostings");
                    }

                    if (doc != buffer.docs[bufferIndex])
                    {
                        throw new CheckIndexException("PostingsEnum#nextPostings returns " + buffer.docs[bufferIndex] + " as next doc while PostingsEnum#nextDoc returns " + doc);
                    }

                    if (freq != buffer.features[bufferIndex])
                    {
                        throw new CheckIndexException("PostingsEnum#nextPostings returns " + buffer.features[bufferIndex] + " as term freq while PostingsEnum#freq returns " + freq);
                    }

                    bufferIndex++;
                    if (hasFreqs == false)
                    {
                        // When a field didn't index freq, it must
                        // consistently "lie" and pretend that freq was
                        // 1:
                        if (postings.Freq() != 1)
                        {
                            throw new CheckIndexException("term " + term + ": doc " + doc + ": freq " + freq + " != 1 when Terms.hasFreqs() is false");
                        }
                    }

                    totalTermFreq += freq;
                    if (liveDocs == null || liveDocs[doc])
                    {
                        hasNonDeletedDocs = true;
                        status.totFreq++;
                        if (freq >= 0)
                        {
                            status.totPos += freq;
                        }
                    }

                    docCount++;
                    if (doc <= lastDoc)
                    {
                        throw new CheckIndexException("term " + term + ": doc " + doc + " <= lastDoc " + lastDoc);
                    }

                    if (doc >= maxDoc)
                    {
                        throw new CheckIndexException("term " + term + ": doc " + doc + " >= maxDoc " + maxDoc);
                    }

                    lastDoc = doc;
                    int lastPos = -1;
                    int lastOffset = 0;
                    if (hasPositions)
                    {
                        for (int j = 0; j < freq; j++)
                        {
                            int pos = postings.NextPosition();
                            if (pos < 0)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " is out of bounds");
                            }

                            if (pos > IndexWriter.MAX_POSITION)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " > IndexWriter.MAX_POSITION=" + IndexWriter.MAX_POSITION);
                            }

                            if (pos < lastPos)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " < lastPos " + lastPos);
                            }

                            lastPos = pos;
                            BytesRef payload = postings.GetPayload();
                            if (payload != null)
                            {
                                if (Asserts.Enabled && !(payload.IsValid()))
                                    throw new InvalidOperationException("payload.IsValid()");
                            }

                            if (payload != null && payload.length < 1)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " payload length is out of bounds " + payload.length);
                            }

                            if (hasOffsets)
                            {
                                int startOffset = postings.StartOffset();
                                int endOffset = postings.EndOffset();
                                if (startOffset < 0)
                                {
                                    throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + ": startOffset " + startOffset + " is out of bounds");
                                }

                                if (startOffset < lastOffset)
                                {
                                    throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + ": startOffset " + startOffset + " < lastStartOffset " + lastOffset);
                                }

                                if (endOffset < 0)
                                {
                                    throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + ": endOffset " + endOffset + " is out of bounds");
                                }

                                if (endOffset < startOffset)
                                {
                                    throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + ": endOffset " + endOffset + " < startOffset " + startOffset);
                                }

                                lastOffset = startOffset;
                            }
                        }
                    }
                }

                if (hasNonDeletedDocs)
                {
                    status.termCount++;
                }
                else
                {
                    status.delTermCount++;
                }

                long totalTermFreq2 = termsEnum.TotalTermFreq();
                if (docCount != docFreq)
                {
                    throw new CheckIndexException("term " + term + " docFreq=" + docFreq + " != tot docs w/o deletions " + docCount);
                }

                if (docFreq > terms.GetDocCount())
                {
                    throw new CheckIndexException("term " + term + " docFreq=" + docFreq + " > docCount=" + terms.GetDocCount());
                }

                if (totalTermFreq2 <= 0)
                {
                    throw new CheckIndexException("totalTermFreq: " + totalTermFreq2 + " is out of bounds");
                }

                sumTotalTermFreq += totalTermFreq;
                if (totalTermFreq != totalTermFreq2)
                {
                    throw new CheckIndexException("term " + term + " totalTermFreq=" + totalTermFreq2 + " != recomputed totalTermFreq=" + totalTermFreq);
                }

                if (totalTermFreq2 < docFreq)
                {
                    throw new CheckIndexException("totalTermFreq: " + totalTermFreq2 + " is out of bounds, docFreq=" + docFreq);
                }

                if (hasFreqs == false && totalTermFreq != docFreq)
                {
                    throw new CheckIndexException("term " + term + " totalTermFreq=" + totalTermFreq + " !=  docFreq=" + docFreq);
                }

                // Test skipping
                if (hasPositions)
                {
                    for (int idx = 0; idx < 7; idx++)
                    {
                        int skipDocID = (int)((((idx + 1) * (long)(maxDoc)) / 8));
                        postings = termsEnum.Postings(postings, PostingsEnum.ALL);
                        int docID = postings.Advance(skipDocID);
                        if (docID == DocIdSetIterator.NO_MORE_DOCS)
                        {
                            break;
                        }
                        else
                        {
                            if (docID < skipDocID)
                            {
                                throw new CheckIndexException("term " + term + ": advance(docID=" + skipDocID + ") returned docID=" + docID);
                            }

                            int freq = postings.Freq();
                            if (freq <= 0)
                            {
                                throw new CheckIndexException("termFreq " + freq + " is out of bounds");
                            }

                            int lastPosition = -1;
                            int lastOffset = 0;
                            for (int posUpto = 0; posUpto < freq; posUpto++)
                            {
                                int pos = postings.NextPosition();
                                if (pos < 0)
                                {
                                    throw new CheckIndexException("position " + pos + " is out of bounds");
                                }

                                if (pos < lastPosition)
                                {
                                    throw new CheckIndexException("position " + pos + " is < lastPosition " + lastPosition);
                                }

                                lastPosition = pos;
                                if (hasOffsets)
                                {
                                    int startOffset = postings.StartOffset();
                                    int endOffset = postings.EndOffset();
                                    // NOTE: we cannot enforce any bounds whatsoever on vectors... they were a
                                    // free-for-all before?
                                    // but for offsets in the postings lists these checks are fine: they were always
                                    // enforced by IndexWriter
                                    if (isVectors == false)
                                    {
                                        if (startOffset < 0)
                                        {
                                            throw new CheckIndexException("term " + term + ": doc " + docID + ": pos " + pos + ": startOffset " + startOffset + " is out of bounds");
                                        }

                                        if (startOffset < lastOffset)
                                        {
                                            throw new CheckIndexException("term " + term + ": doc " + docID + ": pos " + pos + ": startOffset " + startOffset + " < lastStartOffset " + lastOffset);
                                        }

                                        if (endOffset < 0)
                                        {
                                            throw new CheckIndexException("term " + term + ": doc " + docID + ": pos " + pos + ": endOffset " + endOffset + " is out of bounds");
                                        }

                                        if (endOffset < startOffset)
                                        {
                                            throw new CheckIndexException("term " + term + ": doc " + docID + ": pos " + pos + ": endOffset " + endOffset + " < startOffset " + startOffset);
                                        }
                                    }

                                    lastOffset = startOffset;
                                }
                            }

                            int nextDocID = postings.NextDoc();
                            if (nextDocID == DocIdSetIterator.NO_MORE_DOCS)
                            {
                                break;
                            }

                            if (nextDocID <= docID)
                            {
                                throw new CheckIndexException("term " + term + ": advance(docID=" + skipDocID + "), then .next() returned docID=" + nextDocID + " vs prev docID=" + docID);
                            }
                        }

                        if (isVectors)
                        {
                            // Only 1 doc in the postings for term vectors, so we only test 1 advance:
                            break;
                        }
                    }
                }
                else
                {
                    for (int idx = 0; idx < 7; idx++)
                    {
                        int skipDocID = (int)((((idx + 1) * (long)(maxDoc)) / 8));
                        postings = termsEnum.Postings(postings, PostingsEnum.NONE);
                        int docID = postings.Advance(skipDocID);
                        if (docID == DocIdSetIterator.NO_MORE_DOCS)
                        {
                            break;
                        }
                        else
                        {
                            if (docID < skipDocID)
                            {
                                throw new CheckIndexException("term " + term + ": advance(docID=" + skipDocID + ") returned docID=" + docID);
                            }

                            int nextDocID = postings.NextDoc();
                            if (nextDocID == DocIdSetIterator.NO_MORE_DOCS)
                            {
                                break;
                            }

                            if (nextDocID <= docID)
                            {
                                throw new CheckIndexException("term " + term + ": advance(docID=" + skipDocID + "), then .next() returned docID=" + nextDocID + " vs prev docID=" + docID);
                            }
                        }

                        if (isVectors)
                        {
                            // Only 1 doc in the postings for term vectors, so we only test 1 advance:
                            break;
                        }
                    }
                }

                // Checking score blocks and doc ID runs is heavy, we only do it on long postings lists, on
                // every 1024th term or if slow checks are enabled.
                if (level >= Level.MIN_LEVEL_FOR_SLOW_CHECKS || docFreq > 1024 || (status.termCount + status.delTermCount) % 1024 == 0)
                {
                    postings = termsEnum.Postings(postings, PostingsEnum.NONE);
                    CheckDocIDRuns(postings);
                    if (hasFreqs)
                    {
                        postings = termsEnum.Postings(postings, PostingsEnum.FREQS);
                        CheckDocIDRuns(postings);
                    }

                    if (hasPositions)
                    {
                        postings = termsEnum.Postings(postings, PostingsEnum.POSITIONS);
                        CheckDocIDRuns(postings);
                    }

                    // First check max scores and block uptos
                    // But only if slow checks are enabled since we visit all docs
                    if (level >= Level.MIN_LEVEL_FOR_SLOW_CHECKS)
                    {
                        int maxDocId = -1;
                        int maxImpFreq = 0;
                        ImpactsEnum termimpactsEnum = termsEnum.Impacts(PostingsEnum.FREQS);
                        postings = termsEnum.Postings(postings, PostingsEnum.FREQS);
                        for (int doc = termimpactsEnum.NextDoc();; doc = termimpactsEnum.NextDoc())
                        {
                            if (postings.NextDoc() != doc)
                            {
                                throw new CheckIndexException("Wrong next doc: " + doc + ", expected " + postings.DocID());
                            }

                            if (doc == DocIdSetIterator.NO_MORE_DOCS)
                            {
                                break;
                            }

                            if (postings.Freq() != termimpactsEnum.Freq())
                            {
                                throw new CheckIndexException("Wrong freq, expected " + postings.Freq() + ", but got " + termimpactsEnum.Freq());
                            }

                            if (doc > maxDocId)
                            {
                                termimpactsEnum.AdvanceShallow(doc);
                                Impacts impacts = termimpactsEnum.GetImpacts();
                                CheckImpacts(impacts, doc);
                                maxDocId = impacts.GetDocIdUpTo(0);
                                FreqAndNormBuffer impacts0 = impacts.GetImpacts(0);
                                maxImpFreq = impacts0.freqs[impacts0.size - 1];
                            }

                            if (termimpactsEnum.Freq() > maxImpFreq)
                            {
                                throw new CheckIndexException("freq " + termimpactsEnum.Freq() + " is greater than the max freq according to impacts " + maxImpFreq);
                            }
                        }
                    }
                    { 
                    // Now check advancing
                    ImpactsEnum impactsEnum = termsEnum.Impacts(PostingsEnum.FREQS);
                    postings = termsEnum.Postings(postings, PostingsEnum.FREQS);
                    int max = -1;
                    int maxFreq = 0;
                    while (true)
                    {
                        int doc = impactsEnum.DocID();
                        bool advance;
                        int target;
                        if (((field.GetHashCode() + doc) & 1) == 1)
                        {
                            advance = false;
                            target = doc + 1;
                        }
                        else
                        {
                            advance = true;
                            int delta = Math.Min(1 + ((31 * field.GetHashCode() + doc) & 0x1ff), DocIdSetIterator.NO_MORE_DOCS - doc);
                            target = impactsEnum.DocID() + delta;
                        }

                        if (target > max && target % 2 == 1)
                        {
                            int delta = Math.Min((31 * field.GetHashCode() + target) & 0x1ff, DocIdSetIterator.NO_MORE_DOCS - target);
                            max = target + delta;
                            impactsEnum.AdvanceShallow(target);
                            Impacts impacts = impactsEnum.GetImpacts();
                            CheckImpacts(impacts, doc);
                            maxFreq = int.MaxValue;
                            for (int impactsLevel = 0; impactsLevel < impacts.NumLevels(); ++impactsLevel)
                            {
                                if (impacts.GetDocIdUpTo(impactsLevel) >= max)
                                {
                                    FreqAndNormBuffer perLevelImpacts = impacts.GetImpacts(impactsLevel);
                                    maxFreq = perLevelImpacts.freqs[perLevelImpacts.size - 1];
                                    break;
                                }
                            }
                        }

                        if (advance)
                        {
                            doc = impactsEnum.Advance(target);
                        }
                        else
                        {
                            doc = impactsEnum.NextDoc();
                        }

                        if (postings.Advance(target) != doc)
                        {
                            throw new CheckIndexException("Impacts do not advance to the same document as postings for target " + target + ", postings: " + postings.DocID() + ", impacts: " + doc);
                        }

                        if (doc == DocIdSetIterator.NO_MORE_DOCS)
                        {
                            break;
                        }

                        if (postings.Freq() != impactsEnum.Freq())
                        {
                            throw new CheckIndexException("Wrong freq, expected " + postings.Freq() + ", but got " + impactsEnum.Freq());
                        }

                        if (doc >= max)
                        {
                            int delta = Math.Min((31 * field.GetHashCode() + target & 0x1ff), DocIdSetIterator.NO_MORE_DOCS - doc);
                            max = doc + delta;
                            impactsEnum.AdvanceShallow(doc);
                            Impacts impacts = impactsEnum.GetImpacts();
                            CheckImpacts(impacts, doc);
                            maxFreq = int.MaxValue;
                            for (int impactsLevel = 0; impactsLevel < impacts.NumLevels(); ++impactsLevel)
                            {
                                if (impacts.GetDocIdUpTo(impactsLevel) >= max)
                                {
                                    FreqAndNormBuffer perLevelImpacts = impacts.GetImpacts(impactsLevel);
                                    maxFreq = perLevelImpacts.freqs[perLevelImpacts.size - 1];
                                    break;
                                }
                            }
                        }

                        if (impactsEnum.Freq() > maxFreq)
                        {
                            throw new CheckIndexException("Term frequency " + impactsEnum.Freq() + " is greater than the max freq according to impacts " + maxFreq);
                        }
                    }
                    }
                }
            }

            if (minTerm != null && status.termCount + status.delTermCount == 0)
            {
                throw new CheckIndexException("field=\"" + field + "\": minTerm is non-null yet we saw no terms: " + minTerm);
            }

            Terms fieldTerms = fields.Terms(field);
            if (fieldTerms == null)
            {
            }
            else
            {
                long fieldTermCount = (status.delTermCount + status.termCount) - termCountStart;
                object stats = fieldTerms.GetStats();
                if (Asserts.Enabled && !(stats != null))
                    throw new InvalidOperationException("stats!=null");
                if (status.blockTreeStats == null)
                {
                    status.blockTreeStats = new Dictionary<string, object>();
                }

                status.blockTreeStats.Put(field, stats);
                long actualSumDocFreq = fields.Terms(field).GetSumDocFreq();
                if (sumDocFreq != actualSumDocFreq)
                {
                    throw new CheckIndexException("sumDocFreq for field " + field + "=" + actualSumDocFreq + " != recomputed sumDocFreq=" + sumDocFreq);
                }

                long actualSumTotalTermFreq = fields.Terms(field).GetSumTotalTermFreq();
                if (sumTotalTermFreq != actualSumTotalTermFreq)
                {
                    throw new CheckIndexException("sumTotalTermFreq for field " + field + "=" + actualSumTotalTermFreq + " != recomputed sumTotalTermFreq=" + sumTotalTermFreq);
                }

                if (hasFreqs == false && sumTotalTermFreq != sumDocFreq)
                {
                    throw new CheckIndexException("sumTotalTermFreq for field " + field + " should be " + sumDocFreq + ", got sumTotalTermFreq=" + sumTotalTermFreq);
                }

                int v = fieldTerms.GetDocCount();
                if (visitedDocs.Cardinality() != v)
                {
                    throw new CheckIndexException("docCount for field " + field + "=" + v + " != recomputed docCount=" + visitedDocs.Cardinality());
                }

                if (fieldInfo.HasNorms() && isVectors == false)
                {
                    NumericDocValues norms = normsProducer.GetNorms(fieldInfo);
                    // count of valid norm values found for the field
                    int actualCount = 0;
                    // Cross-check terms with norms
                    for (int doc = norms.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = norms.NextDoc())
                    {
                        if (liveDocs != null && liveDocs[doc] == false)
                        {
                            // Norms may only be out of sync with terms on deleted documents.
                            // This happens when a document fails indexing and in that case it
                            // should be immediately marked as deleted by the IndexWriter.
                            continue;
                        }

                        long norm = norms.LongValue();
                        if (norm != 0)
                        {
                            actualCount++;
                            if (visitedDocs[doc] == false)
                            {
                                throw new CheckIndexException("Document " + doc + " doesn't have terms according to postings but has a norm value that is not zero: " + LongUtils.ToUnsignedString(norm));
                            }
                        }
                        else if (visitedDocs[doc])
                        {
                            throw new CheckIndexException("Document " + doc + " has terms according to postings but its norm value is 0, which may only be used on documents that have no terms");
                        }
                    }

                    int expectedCount = 0;
                    for (int doc = visitedDocs.NextSetBit(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = doc + 1 >= visitedDocs.Length() ? DocIdSetIterator.NO_MORE_DOCS : visitedDocs.NextSetBit(doc + 1))
                    {
                        if (liveDocs != null && liveDocs[doc] == false)
                        {
                            // Norms may only be out of sync with terms on deleted documents.
                            // This happens when a document fails indexing and in that case it
                            // should be immediately marked as deleted by the IndexWriter.
                            continue;
                        }

                        expectedCount++;
                    }

                    if (expectedCount != actualCount)
                    {
                        throw new CheckIndexException("actual norm count: " + actualCount + " but expected: " + expectedCount);
                    }
                }

                // Test seek to last term:
                if (lastTerm != null)
                {
                    if (termsEnum.SeekCeil(lastTerm.Get()) != TermsEnum.SeekStatus.FOUND)
                    {
                        throw new CheckIndexException("seek to last term " + lastTerm.Get() + " failed");
                    }

                    if (termsEnum.Term().Equals(lastTerm.Get()) == false)
                    {
                        throw new CheckIndexException("seek to last term " + lastTerm.Get() + " returned FOUND but seeked to the wrong term " + termsEnum.Term());
                    }

                    int expectedDocFreq = termsEnum.DocFreq();
                    PostingsEnum d = termsEnum.Postings(null, PostingsEnum.NONE);
                    int docFreq = 0;
                    while (d.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        docFreq++;
                    }

                    if (docFreq != expectedDocFreq)
                    {
                        throw new CheckIndexException("docFreq for last term " + lastTerm.Get() + "=" + expectedDocFreq + " != recomputed docFreq=" + docFreq);
                    }
                }

                // check unique term count
                long termCount = -1;
                if (fieldTermCount > 0)
                {
                    termCount = fields.Terms(field).Size();
                    if (termCount != -1 && termCount != fieldTermCount)
                    {
                        throw new CheckIndexException("termCount mismatch " + termCount + " vs " + fieldTermCount);
                    }
                }

                // Test seeking by ord
                if (hasOrd && status.termCount - termCountStart > 0)
                {
                    int seekCount = (int)(Math.Min(10000L, termCount));
                    if (seekCount > 0)
                    {
                        BytesRef[] seekTerms = new BytesRef[seekCount];
                        // Seek by ord
                        for (int i = seekCount - 1; i >= 0; i--)
                        {
                            long ord = i * (termCount / seekCount);
                            termsEnum.SeekExact(ord);
                            long actualOrd = termsEnum.Ord();
                            if (actualOrd != ord)
                            {
                                throw new CheckIndexException("seek to ord " + ord + " returned ord " + actualOrd);
                            }

                            seekTerms[i] = BytesRef.DeepCopyOf(termsEnum.Term());
                        }

                        // Seek by term
                        for (int i = seekCount - 1; i >= 0; i--)
                        {
                            if (termsEnum.SeekCeil(seekTerms[i]) != TermsEnum.SeekStatus.FOUND)
                            {
                                throw new CheckIndexException("seek to existing term " + seekTerms[i] + " failed");
                            }

                            if (termsEnum.Term().Equals(seekTerms[i]) == false)
                            {
                                throw new CheckIndexException("seek to existing term " + seekTerms[i] + " returned FOUND but seeked to the wrong term " + termsEnum.Term());
                            }

                            postings = termsEnum.Postings(postings, PostingsEnum.NONE);
                            if (postings == null)
                            {
                                throw new CheckIndexException("null DocsEnum from to existing term " + seekTerms[i]);
                            }
                        }
                    }
                }

                // Test Terms#intersect
                // An automaton that should match a good number of terms
                Lucene.Util.Automaton.Automaton automaton = Operations.Concatenate(DummyArrays.AsList(Automata.MakeAnyBinary(), Automata.MakeCharRange('a', 'e'), Automata.MakeAnyBinary()));
                BytesRef startTerm = null;
                CheckTermsIntersect(terms, automaton, startTerm);
                startTerm = new BytesRef();
                CheckTermsIntersect(terms, automaton, startTerm);
                automaton = Automata.MakeNonEmptyBinary();
                startTerm = new BytesRef(new byte[] { (byte)'l' });
                CheckTermsIntersect(terms, automaton, startTerm);
                // a term that likely compares greater than every other term in the dictionary
                startTerm = new BytesRef(new byte[] { (byte)(0xFF), (byte)(0xFF), (byte)(0xFF), (byte)(0xFF) });
                CheckTermsIntersect(terms, automaton, startTerm);
            }
        }

        int fieldCount = fields.Count();
        if (fieldCount != -1)
        {
            if (fieldCount < 0)
            {
                throw new CheckIndexException("invalid fieldCount: " + fieldCount);
            }

            if (fieldCount != computedFieldCount)
            {
                throw new CheckIndexException("fieldCount mismatch " + fieldCount + " vs recomputed field count " + computedFieldCount);
            }
        }

        if (doPrint)
        {
            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} terms; {1} terms/docs pairs; {2} tokens] [took {3:F3} sec]", status.termCount, status.totFreq, status.totPos, NsToSec(DummySystem.NanoTime() - startNS)));
        }

        if (verbose && status.blockTreeStats != null && infoStream != null && status.termCount > 0)
        {
            foreach (KeyValuePair<string, object> ent in status.blockTreeStats.EntrySet())
            {
                infoStream.Println("      field \"" + ent.GetKey() + "\":");
                infoStream.Println("      " + ent.GetValue().ToString().Replace("\n", "\n      "));
            }
        }

        return status;
    }

    private static void CheckTermsIntersect(Terms terms, Lucene.Util.Automaton.Automaton automaton, BytesRef startTerm)
    {
        Lucene.Index.TermsEnum allTerms = terms.GetEnumerator();
        automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        CompiledAutomaton compiledAutomaton = new CompiledAutomaton(automaton, false, true, true);
        ByteRunAutomaton runAutomaton = new ByteRunAutomaton(automaton, true);
        Lucene.Index.TermsEnum filteredTerms = terms.Intersect(compiledAutomaton, startTerm);
        BytesRef term;
        if (startTerm != null)
        {
            switch (allTerms.SeekCeil(startTerm))
            {
                case TermsEnum.SeekStatus.FOUND:
                    term = allTerms.Next();
                    break;
                case TermsEnum.SeekStatus.NOT_FOUND:
                    term = allTerms.Term();
                    break;
                case TermsEnum.SeekStatus.END:
                default:
                    term = null;
                    break;
            }
        }
        else
        {
            term = allTerms.Next();
        }

        for (; term != null; term = allTerms.Next())
        {
            if (((ByteRunnable)runAutomaton).Run(term.bytes, term.offset, term.length))
            {
                BytesRef autofilteredTerm = filteredTerms.Next();
                if (Objects.Equals(term, autofilteredTerm) == false)
                {
                    throw new CheckIndexException("Expected next filtered term: " + term + ", but got " + autofilteredTerm);
                }
            }
        }

        BytesRef filteredTerm = filteredTerms.Next();
        if (filteredTerm != null)
        {
            throw new CheckIndexException("Expected exhausted TermsEnum, but got " + filteredTerm);
        }
    }

    private static void CheckDocIDRuns(DocIdSetIterator iterator)
    {
        int prevDoc = -1;
        int runEnd = 0;
        for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
        {
            if (prevDoc + 1 < runEnd && doc != prevDoc + 1)
            {
                throw new CheckIndexException("Run end is " + runEnd + " but next doc after " + prevDoc + " is " + doc);
            }

            int newRunEnd = iterator.DocIDRunEnd();
            if (newRunEnd <= doc)
            {
                throw new CheckIndexException("Run end " + newRunEnd + " is <= doc ID " + doc);
            }

            if (newRunEnd > runEnd)
            {
                runEnd = newRunEnd;
            }

            prevDoc = doc;
        }

        if (runEnd != prevDoc + 1)
        {
            throw new CheckIndexException("Run end is " + runEnd + " but last doc is " + prevDoc);
        }
    }

    /// <summary>
    /// For use in tests only.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    internal static void CheckImpacts(Impacts impacts, int lastTarget)
    {
        int numLevels = impacts.NumLevels();
        if (numLevels < 1)
        {
            throw new CheckIndexException("The number of impact levels must be >= 1, got " + numLevels);
        }

        int docIdUpTo0 = impacts.GetDocIdUpTo(0);
        if (docIdUpTo0 < lastTarget)
        {
            throw new CheckIndexException("getDocIdUpTo returned " + docIdUpTo0 + " on level 0, which is less than the target " + lastTarget);
        }

        for (int impactsLevel = 1; impactsLevel < numLevels; ++impactsLevel)
        {
            int docIdUpTo = impacts.GetDocIdUpTo(impactsLevel);
            int previousDocIdUpTo = impacts.GetDocIdUpTo(impactsLevel - 1);
            if (docIdUpTo < previousDocIdUpTo)
            {
                throw new CheckIndexException("Decreasing return for getDocIdUpTo: level " + (impactsLevel - 1) + " returned " + previousDocIdUpTo + " but level " + impactsLevel + " returned " + docIdUpTo + " for target " + lastTarget);
            }
        }

        for (int impactsLevel = 0; impactsLevel < numLevels; ++impactsLevel)
        {
            FreqAndNormBuffer perLevelImpacts = impacts.GetImpacts(impactsLevel);
            if (perLevelImpacts.size <= 0)
            {
                throw new CheckIndexException("Got empty list of impacts on level " + impactsLevel);
            }

            int firstFreq = perLevelImpacts.freqs[0];
            long firstNorm = perLevelImpacts.norms[0];
            if (perLevelImpacts.freqs[0] < 1)
            {
                throw new CheckIndexException("First impact had a freq <= 0: " + firstFreq);
            }

            if (perLevelImpacts.norms[0] == 0)
            {
                throw new CheckIndexException("First impact had a norm == 0: " + firstNorm);
            }

            // Impacts must be in increasing order of norm AND freq
            int prevFreq = firstFreq;
            long prevNorm = firstNorm;
            for (int i = 1; i < perLevelImpacts.size; ++i)
            {
                int freq = perLevelImpacts.freqs[i];
                long norm = perLevelImpacts.norms[i];
                if (freq <= prevFreq || LongUtils.CompareUnsigned(norm, prevNorm) <= 0)
                {
                    throw new CheckIndexException("Impacts are not ordered or contain dups, got (" + prevFreq + "," + prevNorm + ") then (" + freq + "," + norm + ")");
                }
            }

            if (impactsLevel > 0)
            {
                // Make sure that impacts at level N trigger better scores than an impactsLevel N-1
                int size = perLevelImpacts.size;
                int[] freqs = ArrayUtil.CopyOfSubArray(perLevelImpacts.freqs, 0, size);
                long[] norms = ArrayUtil.CopyOfSubArray(perLevelImpacts.norms, 0, size);
                perLevelImpacts = impacts.GetImpacts(impactsLevel - 1);
                int prevSize = perLevelImpacts.size;
                int[] prevFreqs = ArrayUtil.CopyOfSubArray(perLevelImpacts.freqs, 0, prevSize);
                long[] prevNorms = ArrayUtil.CopyOfSubArray(perLevelImpacts.norms, 0, prevSize);
                int prevIndex = 0;
                int freq = freqs[0];
                long norm = norms[0];
                int index = 1;
                while (prevIndex < prevSize)
                {
                    prevFreq = prevFreqs[prevIndex];
                    prevNorm = prevNorms[prevIndex];
                    prevIndex++;
                    if (prevFreq <= freq && LongUtils.CompareUnsigned(prevNorm, norm) >= 0)
                    {
                        // previous triggers a lower score than the current impact, all good
                        continue;
                    }

                    if (index >= size)
                    {
                        throw new CheckIndexException("Found impact (" + prevFreq + "," + prevNorm + ")" + " on level " + (impactsLevel - 1) + " but no impact on level " + impactsLevel + " triggers a better score: freqs=" + DummyArrays.ToString(freqs) + " norms=" + DummyArrays.ToString(norms));
                    }

                    freq = freqs[index];
                    norm = norms[index];
                    index++;
                }
            }
        }
    }

    /// <summary>
    /// Test the term index.
    /// </summary>
    public static Status.TermIndexStatus TestPostings(CodecReader reader, TextWriter infoStream)
    {
        return TestPostings(reader, infoStream, false, Level.MIN_LEVEL_FOR_SLOW_CHECKS, false);
    }

    /// <summary>
    /// Test the term index.
    /// </summary>
    public static Status.TermIndexStatus TestPostings(CodecReader reader, TextWriter infoStream, bool verbose, int level, bool failFast)
    {
        // TODO: we should go and verify term vectors match, if the Level is high enough to
        // include slow checks
        Status.TermIndexStatus status;
        int maxDoc = reader.MaxDoc();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: terms, freq, prox...");
            }

            FieldsProducer fields = reader.GetPostingsReader();
            if (fields != null)
            {
                fields = fields.GetMergeInstance();
            }
            else
            {
                return new Status.TermIndexStatus();
            }

            FieldInfos fieldInfos = reader.GetFieldInfos();
            NormsProducer normsProducer = reader.GetNormsReader();
            if (normsProducer != null)
            {
                normsProducer = normsProducer.GetMergeInstance();
            }

            status = CheckFields(fields, reader.GetLiveDocs(), maxDoc, fieldInfos, normsProducer, true, false, infoStream, verbose, level);
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status = new Status.TermIndexStatus();
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Test the points index.
    /// </summary>
    public static Status.PointsStatus TestPoints(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        if (infoStream != null)
        {
            infoStream.Print("    test: points..............");
        }

        long startNS = DummySystem.NanoTime();
        FieldInfos fieldInfos = reader.GetFieldInfos();
        Status.PointsStatus status = new Status.PointsStatus();
        try
        {
            if (fieldInfos.HasPointValues())
            {
                PointsReader pointsReader = reader.GetPointsReader();
                if (pointsReader == null)
                {
                    throw new CheckIndexException("there are fields with points, but reader.getPointsReader() is null");
                }

                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.GetPointDimensionCount() > 0)
                    {
                        PointValues values = pointsReader.GetValues(fieldInfo.name);
                        if (values == null)
                        {
                            continue;
                        }

                        status.totalValueFields++;
                        long size = values.Size();
                        int docCount = values.GetDocCount();
                        long crossCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CELL_CROSSES_QUERY));
                        if (crossCost < size / 2)
                        {
                            throw new CheckIndexException("estimatePointCount should return >= size/2 when all cells match");
                        }

                        long insideCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CELL_INSIDE_QUERY));
                        if (insideCost < size)
                        {
                            throw new CheckIndexException("estimatePointCount should return >= size when all cells fully match");
                        }

                        long outsideCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CELL_OUTSIDE_QUERY));
                        if (outsideCost != 0)
                        {
                            throw new CheckIndexException("estimatePointCount should return 0 when no cells match");
                        }

                        VerifyPointsVisitor visitor = new VerifyPointsVisitor(fieldInfo.name, reader.MaxDoc(), values);
                        values.Intersect(visitor);
                        if (visitor.GetPointCountSeen() != size)
                        {
                            throw new CheckIndexException("point values for field \"" + fieldInfo.name + "\" claims to have size=" + size + " points, but in fact has " + visitor.GetPointCountSeen());
                        }

                        if (visitor.GetDocCountSeen() != docCount)
                        {
                            throw new CheckIndexException("point values for field \"" + fieldInfo.name + "\" claims to have docCount=" + docCount + " but in fact has " + visitor.GetDocCountSeen());
                        }

                        status.totalValuePoints += visitor.GetPointCountSeen();
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} fields, {1} points] [took {2:F3} sec]", status.totalValueFields, status.totalValuePoints, NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Test the vectors index.
    /// </summary>
    public static Status.VectorValuesStatus TestVectors(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        if (infoStream != null)
        {
            infoStream.Print("    test: vectors.............");
        }

        long startNS = DummySystem.NanoTime();
        FieldInfos fieldInfos = reader.GetFieldInfos();
        Status.VectorValuesStatus status = new Status.VectorValuesStatus();
        try
        {
            if (fieldInfos.HasVectorValues())
            {
                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.HasVectorValues())
                    {
                        int dimension = fieldInfo.GetVectorDimension();
                        if (dimension <= 0)
                        {
                            throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has vector values but dimension is " + dimension);
                        }

                        if (reader.GetFloatVectorValues(fieldInfo.name) == null && reader.GetByteVectorValues(fieldInfo.name) == null)
                        {
                            continue;
                        }

                        status.totalKnnVectorFields++;
                        switch (fieldInfo.GetVectorEncoding())
                        {
                            case VectorEncoding.BYTE:
                                CheckByteVectorValues(Objects.RequireNonNull(reader.GetByteVectorValues(fieldInfo.name)), fieldInfo, status, reader);
                                break;
                            case VectorEncoding.FLOAT16:
                                CheckFloat16VectorValues(Objects.RequireNonNull(reader.GetFloat16VectorValues(fieldInfo.name)), fieldInfo, status, reader);
                                break;
                            case VectorEncoding.FLOAT32:
                                CheckFloatVectorValues(Objects.RequireNonNull(reader.GetFloatVectorValues(fieldInfo.name)), fieldInfo, status, reader);
                                break;
                            default:
                                throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has unexpected vector encoding: " + fieldInfo.GetVectorEncoding());
                                break;
                        }
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} fields, {1} vectors] [took {2:F3} sec]", status.totalKnnVectorFields, status.totalVectorValues, NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Test the HNSW graph.
    /// </summary>
    public static Status.HnswGraphsStatus TestHnswGraphs(CodecReader reader, System.IO.TextWriter infoStream, bool failFast)
    {
        if (infoStream != null)
        {
            infoStream.Print("    test: hnsw graphs.........");
        }

        long startNS = DummySystem.NanoTime();
        Status.HnswGraphsStatus status = new Status.HnswGraphsStatus();
        KnnVectorsReader vectorsReader = reader.GetVectorReader();
        FieldInfos fieldInfos = reader.GetFieldInfos();
        try
        {
            if (fieldInfos.HasVectorValues())
            {
                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.HasVectorValues())
                    {
                        KnnVectorsReader fieldReader = vectorsReader.UnwrapReaderForField(fieldInfo.name);
                        if (fieldReader is HnswGraphProvider graphProvider)
                        {
                            HnswGraph hnswGraph = graphProvider.GetGraph(fieldInfo.name);
                            TestHnswGraph(hnswGraph, fieldInfo.name, status);
                        }
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} fields] [took {1:F3} sec]", status.hnswGraphsStatusByField.Count, NsToSec(DummySystem.NanoTime() - startNS)));
            PrintHnswInfo(infoStream, status.hnswGraphsStatusByField);
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static void PrintHnswInfo(System.IO.TextWriter infoStream, Dictionary<string, CheckIndex.Status.HnswGraphStatus> fieldsStatus)
    {
        foreach (KeyValuePair<string, CheckIndex.Status.HnswGraphStatus> entry in fieldsStatus.EntrySet())
        {
            string fieldName = entry.GetKey();
            CheckIndex.Status.HnswGraphStatus status = entry.GetValue();
            Msg(infoStream, "      hnsw field name: " + fieldName);
            int numLevels = Math.Min(status.numNodesAtLevel.Count, status.connectednessAtLevel.Count);
            for (int level = numLevels - 1; level >= 0; level--)
            {
                int? numNodes = status.numNodesAtLevel[level];
                string connectedness = status.connectednessAtLevel[level];
                Msg(infoStream, String.Format(Locale.ROOT, "        level {0}: {1} nodes, {2} connected", level, numNodes, connectedness));
            }
        }
    }

    private static void TestHnswGraph(HnswGraph hnswGraph, string fieldName, Status.HnswGraphsStatus status)
    {
        if (hnswGraph != null)
        {
            status.hnswGraphsStatusByField.Put(fieldName, new Status.HnswGraphStatus());
            int numLevels = hnswGraph.NumLevels();
            status.hnswGraphsStatusByField[fieldName].numNodesAtLevel = new List<int?>(Collections.NCopies<int?>(numLevels, null));
            status.hnswGraphsStatusByField[fieldName].connectednessAtLevel = new List<string>(Collections.NCopies<string>(numLevels, null));
            // Perform checks on each level of the HNSW graph
            for (int level = numLevels - 1; level >= 0; level--)
            {
                // Collect BitSet of all nodes on this level
                Lucene.Util.BitSet nodesOnThisLevel = new FixedBitSet(hnswGraph.Size());
                HnswGraph.NodesIterator nodesIterator = hnswGraph.GetNodesOnLevel(level);
                while (nodesIterator.HasNext())
                {
                    nodesOnThisLevel.Set(nodesIterator.NextInt());
                }

                nodesIterator = hnswGraph.GetNodesOnLevel(level);
                // Perform checks on each node on the level
                while (nodesIterator.HasNext())
                {
                    int node = nodesIterator.NextInt();
                    if (node < 0 || node > hnswGraph.Size() - 1)
                    {
                        throw new CheckIndexException("Field \"" + fieldName + "\" has node: " + node + " not in the expected range [0, " + (hnswGraph.Size() - 1) + "]");
                    }

                    // Perform checks on the node's neighbors
                    hnswGraph.Seek(level, node);
                    int nbr, lastNeighbor = -1, firstNeighbor = -1;
                    while ((nbr = hnswGraph.NextNeighbor()) != NO_MORE_DOCS)
                    {
                        if (!nodesOnThisLevel[nbr])
                        {
                            throw new CheckIndexException("Field \"" + fieldName + "\" has node: " + node + " with a neighbor " + nbr + " which is not on its level (" + level + ")");
                        }

                        if (firstNeighbor == -1)
                        {
                            firstNeighbor = nbr;
                        }

                        if (nbr < lastNeighbor)
                        {
                            throw new CheckIndexException("Field \"" + fieldName + "\" has neighbors out of order for node " + node + ": " + nbr + "<" + lastNeighbor + " 1st=" + firstNeighbor);
                        }
                        else if (nbr == lastNeighbor)
                        {
                            throw new CheckIndexException("Field \"" + fieldName + "\" has repeated neighbors of node " + node + " with value " + nbr);
                        }

                        lastNeighbor = nbr;
                    }
                }

                int numNodesOnLayer = nodesIterator.Size();
                status.hnswGraphsStatusByField[fieldName].numNodesAtLevel[level] = numNodesOnLayer;
                // Evaluate connectedness at this level by measuring the number of nodes reachable from the
                // entry point
                IntIntHashMap connectedNodes = GetConnectedNodesOnLevel(hnswGraph, numNodesOnLayer, level);
                status.hnswGraphsStatusByField[fieldName].connectednessAtLevel[level] = connectedNodes.Count() + "/" + numNodesOnLayer;
            }
        }
    }

    private static IntIntHashMap GetConnectedNodesOnLevel(HnswGraph hnswGraph, int numNodesOnLayer, int level)
    {
        IntIntHashMap connectedNodes = new IntIntHashMap(numNodesOnLayer);
        int entryPoint = hnswGraph.EntryNode();
        Deque<int> stack = new Deque<int>();
        stack.Push(entryPoint);
        while (!stack.IsEmpty())
        {
            int node = stack.Pop();
            if (connectedNodes.ContainsKey(node))
            {
                continue;
            }

            connectedNodes.Put(node, 1);
            hnswGraph.Seek(level, node);
            int friendOrd;
            while ((friendOrd = hnswGraph.NextNeighbor()) != NO_MORE_DOCS)
            {
                stack.Push(friendOrd);
            }
        }

        return connectedNodes;
    }

    private static bool VectorsReaderSupportsSearch(CodecReader codecReader, string fieldName)
    {
        KnnVectorsReader vectorsReader = codecReader.GetVectorReader();
        vectorsReader = vectorsReader.UnwrapReaderForField(fieldName);
        return (vectorsReader is FlatVectorsReader) == false;
    }

    private static void CheckFloatVectorValues(FloatVectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Size() / 64, 1);
        while (count < values.Size())
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (values.OrdToDoc(count) % everyNdoc == 0)
            {
                KnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                if (VectorsReaderSupportsSearch(codecReader, fieldInfo.name))
                {
                    codecReader.GetVectorReader().Search(fieldInfo.name, values.VectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc()));
                    TopDocs docs = collector.TopDocs();
                    if (docs.scoreDocs.Length == 0)
                    {
                        throw new CheckIndexException("Field \"" + fieldInfo.name + "\" failed to search k nearest neighbors");
                    }
                }
            }

            int valueLength = values.VectorValue(count).Length;
            if (valueLength != fieldInfo.GetVectorDimension())
            {
                throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.GetVectorDimension());
            }

            ++count;
        }

        if (count != values.Size())
        {
            throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has size=" + values.Size() + " but when iterated, returns " + count + " docs with values");
        }

        status.totalVectorValues += count;
    }

    private static void CheckFloat16VectorValues(Float16VectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Size() / 64, 1);
        while (count < values.Size())
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (values.OrdToDoc(count) % everyNdoc == 0)
            {
                KnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                if (VectorsReaderSupportsSearch(codecReader, fieldInfo.name))
                {
                    codecReader.GetVectorReader().Search(fieldInfo.name, values.VectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc()));
                    TopDocs docs = collector.TopDocs();
                    if (docs.scoreDocs.Length == 0)
                    {
                        throw new CheckIndexException("Field \"" + fieldInfo.name + "\" failed to search k nearest neighbors");
                    }
                }
            }

            int valueLength = values.VectorValue(count).Length;
            if (valueLength != fieldInfo.GetVectorDimension())
            {
                throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.GetVectorDimension());
            }

            ++count;
        }

        if (count != values.Size())
        {
            throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has size=" + values.Size() + " but when iterated, returns " + count + " docs with values");
        }

        status.totalVectorValues += count;
    }

    private static void CheckByteVectorValues(ByteVectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Size() / 64, 1);
        bool supportsSearch = VectorsReaderSupportsSearch(codecReader, fieldInfo.name);
        while (count < values.Size())
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (supportsSearch && values.OrdToDoc(count) % everyNdoc == 0)
            {
                KnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                codecReader.GetVectorReader().Search(fieldInfo.name, values.VectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc()));
                TopDocs docs = collector.TopDocs();
                if (docs.scoreDocs.Length == 0)
                {
                    throw new CheckIndexException("Field \"" + fieldInfo.name + "\" failed to search k nearest neighbors");
                }
            }

            int valueLength = values.VectorValue(count).Length;
            if (valueLength != fieldInfo.GetVectorDimension())
            {
                throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.GetVectorDimension());
            }

            ++count;
        }

        if (count != values.Size())
        {
            throw new CheckIndexException("Field \"" + fieldInfo.name + "\" has size=" + values.Size() + " but when iterated, returns " + count + " docs with values");
        }

        status.totalVectorValues += count;
    }

    /// <summary>
    /// Walks the entire N-dimensional points space, verifying that all points fall within the last
    /// cell's boundaries.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class VerifyPointsVisitor : PointValues.IntersectVisitor
    {
        private long pointCountSeen;
        private int lastDocID = -1;
        private readonly FixedBitSet docsSeen;
        private readonly byte[] lastMinPackedValue;
        private readonly byte[] lastMaxPackedValue;
        private readonly byte[] lastPackedValue;
        private readonly byte[] globalMinPackedValue;
        private readonly byte[] globalMaxPackedValue;
        private readonly int packedBytesCount;
        private readonly int packedIndexBytesCount;
        private readonly int numDataDims;
        private readonly int numIndexDims;
        private readonly int bytesPerDim;
        private readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
        private readonly string fieldName;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public VerifyPointsVisitor(string fieldName, int maxDoc, PointValues values)
        {
            this.fieldName = fieldName;
            numDataDims = values.GetNumDimensions();
            numIndexDims = values.GetNumIndexDimensions();
            bytesPerDim = values.GetBytesPerDimension();
            comparator = ArrayUtil.GetUnsignedComparator(bytesPerDim);
            packedBytesCount = numDataDims * bytesPerDim;
            packedIndexBytesCount = numIndexDims * bytesPerDim;
            globalMinPackedValue = values.GetMinPackedValue();
            globalMaxPackedValue = values.GetMaxPackedValue();
            docsSeen = new FixedBitSet(maxDoc);
            lastMinPackedValue = new byte[packedIndexBytesCount];
            lastMaxPackedValue = new byte[packedIndexBytesCount];
            lastPackedValue = new byte[packedBytesCount];
            if (values.GetDocCount() > values.Size())
            {
                throw new CheckIndexException("point values for field \"" + fieldName + "\" claims to have size=" + values.Size() + " points and inconsistent docCount=" + values.GetDocCount());
            }

            if (values.GetDocCount() > maxDoc)
            {
                throw new CheckIndexException("point values for field \"" + fieldName + "\" claims to have docCount=" + values.GetDocCount() + " but that's greater than maxDoc=" + maxDoc);
            }

            if (globalMinPackedValue == null)
            {
                if (values.Size() != 0)
                {
                    throw new CheckIndexException("getMinPackedValue is null points for field \"" + fieldName + "\" yet size=" + values.Size());
                }
            }
            else if (globalMinPackedValue.Length != packedIndexBytesCount)
            {
                throw new CheckIndexException("getMinPackedValue for field \"" + fieldName + "\" return length=" + globalMinPackedValue.Length + " array, but should be " + packedBytesCount);
            }

            if (globalMaxPackedValue == null)
            {
                if (values.Size() != 0)
                {
                    throw new CheckIndexException("getMaxPackedValue is null points for field \"" + fieldName + "\" yet size=" + values.Size());
                }
            }
            else if (globalMaxPackedValue.Length != packedIndexBytesCount)
            {
                throw new CheckIndexException("getMaxPackedValue for field \"" + fieldName + "\" return length=" + globalMaxPackedValue.Length + " array, but should be " + packedBytesCount);
            }
        }

        /// <summary>
        /// Returns total number of points in this BKD tree
        /// </summary>
        public virtual long GetPointCountSeen()
        {
            return pointCountSeen;
        }

        /// <summary>
        /// Returns total number of unique docIDs in this BKD tree
        /// </summary>
        public virtual long GetDocCountSeen()
        {
            return docsSeen.Cardinality();
        }

        public override void Visit(int docID)
        {
            throw new CheckIndexException("codec called IntersectVisitor.visit without a packed value for docID=" + docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            CheckPackedValue("packed value", packedValue, docID);
            pointCountSeen++;
            docsSeen.Set(docID);
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                int offset = bytesPerDim * dim;
                // Compare to last cell:
                if (comparator(packedValue, offset, lastMinPackedValue, offset) < 0)
                {
                    // This doc's point, in this dimension, is lower than the minimum value of the last cell
                    // checked:
                    throw new CheckIndexException("packed points value " + DummyArrays.ToString(packedValue) + " for field=\"" + fieldName + "\", docID=" + docID + " is out-of-bounds of the last cell min=" + DummyArrays.ToString(lastMinPackedValue) + " max=" + DummyArrays.ToString(lastMaxPackedValue) + " dim=" + dim);
                }

                if (comparator(packedValue, offset, lastMaxPackedValue, offset) > 0)
                {
                    // This doc's point, in this dimension, is greater than the maximum value of the last cell
                    // checked:
                    throw new CheckIndexException("packed points value " + DummyArrays.ToString(packedValue) + " for field=\"" + fieldName + "\", docID=" + docID + " is out-of-bounds of the last cell min=" + DummyArrays.ToString(lastMinPackedValue) + " max=" + DummyArrays.ToString(lastMaxPackedValue) + " dim=" + dim);
                }
            }

            // In the 1D data case, PointValues must make a single in-order sweep through all values, and
            // tie-break by
            // increasing docID:
            // for data dimension > 1, leaves are sorted by the dimension with the lowest cardinality to
            // improve block compression
            if (numDataDims == 1)
            {
                int cmp = comparator(lastPackedValue, 0, packedValue, 0);
                if (cmp > 0)
                {
                    throw new CheckIndexException("packed points value " + DummyArrays.ToString(packedValue) + " for field=\"" + fieldName + "\", for docID=" + docID + " is out-of-order vs the previous document's value " + DummyArrays.ToString(lastPackedValue));
                }
                else if (cmp == 0)
                {
                    if (docID < lastDocID)
                    {
                        throw new CheckIndexException("packed points value is the same, but docID=" + docID + " is out of order vs previous docID=" + lastDocID + ", field=\"" + fieldName + "\"");
                    }
                }

                Array.Copy(packedValue, 0, lastPackedValue, 0, bytesPerDim);
                lastDocID = docID;
            }
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            CheckPackedValue("min packed value", minPackedValue, -1);
            Array.Copy(minPackedValue, 0, lastMinPackedValue, 0, packedIndexBytesCount);
            CheckPackedValue("max packed value", maxPackedValue, -1);
            Array.Copy(maxPackedValue, 0, lastMaxPackedValue, 0, packedIndexBytesCount);
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                int offset = bytesPerDim * dim;
                if (comparator(minPackedValue, offset, maxPackedValue, offset) > 0)
                {
                    throw new CheckIndexException("packed points cell minPackedValue " + DummyArrays.ToString(minPackedValue) + " is out-of-bounds of the cell's maxPackedValue " + DummyArrays.ToString(maxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                // Make sure this cell is not outside the global min/max:
                if (comparator(minPackedValue, offset, globalMinPackedValue, offset) < 0)
                {
                    throw new CheckIndexException("packed points cell minPackedValue " + DummyArrays.ToString(minPackedValue) + " is out-of-bounds of the global minimum " + DummyArrays.ToString(globalMinPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(maxPackedValue, offset, globalMinPackedValue, offset) < 0)
                {
                    throw new CheckIndexException("packed points cell maxPackedValue " + DummyArrays.ToString(maxPackedValue) + " is out-of-bounds of the global minimum " + DummyArrays.ToString(globalMinPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(minPackedValue, offset, globalMaxPackedValue, offset) > 0)
                {
                    throw new CheckIndexException("packed points cell minPackedValue " + DummyArrays.ToString(minPackedValue) + " is out-of-bounds of the global maximum " + DummyArrays.ToString(globalMaxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(maxPackedValue, offset, globalMaxPackedValue, offset) > 0)
                {
                    throw new CheckIndexException("packed points cell maxPackedValue " + DummyArrays.ToString(maxPackedValue) + " is out-of-bounds of the global maximum " + DummyArrays.ToString(globalMaxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }
            }

            // We always pretend the query shape is so complex that it crosses every cell, so
            // that packedValue is passed for every document
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }

        private void CheckPackedValue(string desc, byte[] packedValue, int docID)
        {
            if (packedValue == null)
            {
                throw new CheckIndexException(desc + " is null for docID=" + docID + " field=\"" + fieldName + "\"");
            }

            if (packedValue.Length != (docID < 0 ? packedIndexBytesCount : packedBytesCount))
            {
                throw new CheckIndexException(desc + " has incorrect length=" + packedValue.Length + " vs expected=" + packedIndexBytesCount + " for docID=" + docID + " field=\"" + fieldName + "\"");
            }
        }
    }

    private class ConstantRelationIntersectVisitor(Lucene.Index.PointValues.Relation relation) : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return relation;
        }
    }

    /// <summary>
    /// Test stored fields.
    /// </summary>
    public static Status.StoredFieldStatus TestStoredFields(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.StoredFieldStatus status = new Status.StoredFieldStatus();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: stored fields.......");
            }

            // Scan stored fields for all documents
            Bits liveDocs = reader.GetLiveDocs();
            StoredFieldsReader storedFields = reader.GetFieldsReader().GetMergeInstance();
            for (int j = 0; j < reader.MaxDoc(); ++j)
            {
                // Intentionally pull even deleted documents to
                // make sure they too are not corrupt:
                DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
                if ((j & 0x03) == 0)
                {
                    storedFields.Prefetch(j);
                }

                storedFields.Document(j, visitor);
                Lucene.Document.Document doc = visitor.GetDocument();
                if (liveDocs == null || liveDocs[j])
                {
                    status.docCount++;
                    status.totFields += doc.GetFields().Count;
                }
            }

            // Validate docCount
            if (status.docCount != reader.NumDocs())
            {
                throw new CheckIndexException("docCount=" + status.docCount + " but saw " + status.docCount + " undeleted docs");
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} total field count; avg {1:F1} fields per doc] [took {2:F3} sec]", status.totFields, (((float)(status.totFields)) / status.docCount), NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Test docvalues.
    /// </summary>
    public static Status.DocValuesStatus TestDocValues(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.DocValuesStatus status = new Status.DocValuesStatus();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: docvalues...........");
            }

            DocValuesProducer dvReader = reader.GetDocValuesReader();
            if (dvReader != null)
            {
                dvReader = dvReader.GetMergeInstance();
            }

            foreach (FieldInfo fieldInfo in reader.GetFieldInfos())
            {
                if (fieldInfo.GetDocValuesType() != DocValuesType.NONE)
                {
                    status.totalValueFields++;
                    CheckDocValues(fieldInfo, reader.MaxDoc(), dvReader, status);
                }
            }

            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} docvalues fields; {1} BINARY; {2} NUMERIC; {3} SORTED; {4} SORTED_NUMERIC; {5} SORTED_SET; {6} SKIPPING INDEX] [took {7:F3} sec]", status.totalValueFields, status.totalBinaryFields, status.totalNumericFields, status.totalSortedFields, status.totalSortedNumericFields, status.totalSortedSetFields, status.totalSkippingIndex, NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static void CheckDocValueSkipper(FieldInfo fi, DocValuesSkipper skipper)
    {
        string fieldName = fi.name;
        if (skipper.MaxDocID(0) != -1)
        {
            throw new CheckIndexException("binary dv iterator for field: " + fieldName + " should start at docID=-1, but got " + skipper.MaxDocID(0));
        }

        if (skipper.DocCount() > 0 && skipper.MinValue() > skipper.MaxValue())
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong global value range, got  " + skipper.MinValue() + " > " + skipper.MaxValue());
        }

        if (skipper.MaxValueCount() < -1)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports invalid maxValueCount, got " + skipper.MaxValueCount());
        }

        if (skipper.DocCount() == 0 && skipper.MaxValueCount() != 0)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports maxValueCount for an empty field, got " + skipper.MaxValueCount());
        }

        int docCount = 0;
        int doc;
        while (true)
        {
            doc = skipper.MaxDocID(0) + 1;
            skipper.Advance(doc);
            if (skipper.MaxDocID(0) == NO_MORE_DOCS)
            {
                break;
            }

            if (skipper.MinDocID(0) < doc)
            {
                throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong minDocID, got " + skipper.MinDocID(0) + " < " + doc);
            }

            int levels = skipper.NumLevels();
            for (int level = 0; level < levels; level++)
            {
                if (skipper.MinDocID(level) > skipper.MaxDocID(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong doc range, got " + skipper.MinDocID(level) + " > " + skipper.MaxDocID(level));
                }

                if (skipper.MinValue() > skipper.MinValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " : global minValue  " + skipper.MinValue() + " , got  " + skipper.MinValue(level));
                }

                if (skipper.MaxValue() < skipper.MaxValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " : global maxValue  " + skipper.MaxValue() + " , got  " + skipper.MaxValue(level));
                }

                if (skipper.MinValue(level) > skipper.MaxValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong value range, got  " + skipper.MinValue(level) + " > " + skipper.MaxValue(level));
                }
            }

            docCount += skipper.DocCount(0);
        }

        if (skipper.DocCount() != docCount)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " inconsistent docCount, got " + skipper.DocCount() + " != " + docCount);
        }
    }

    private static void CheckDVIterator(FieldInfo fi, IOFunction<FieldInfo, DocValuesIterator> producer)
    {
        string field = fi.name;
        // Check advance
        DocValuesIterator it1 = producer(fi);
        DocValuesIterator it2 = producer(fi);
        int i = 0;
        for (int doc = it1.NextDoc();; doc = it1.NextDoc())
        {
            if (i++ % 10 == 1)
            {
                int doc2 = it2.Advance(doc - 1);
                if (doc2 < doc - 1)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " went backwords (got: " + doc2 + ")");
                }

                if (doc2 == doc - 1)
                {
                    doc2 = it2.NextDoc();
                }

                if (doc2 != doc)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " was not found through advance() (got: " + doc2 + ")");
                }

                if (it2.DocID() != doc)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " reports wrong doc ID (got: " + it2.DocID() + ")");
                }
            }

            if (doc == NO_MORE_DOCS)
            {
                break;
            }
        }

        // Check advanceExact
        it1 = producer(fi);
        it2 = producer(fi);
        i = 0;
        int lastDoc = -1;
        for (int doc = it1.NextDoc(); doc != NO_MORE_DOCS; doc = it1.NextDoc())
        {
            if (i++ % 13 == 1)
            {
                bool found = it2.AdvanceExact(doc - 1);
                if ((doc - 1 == lastDoc) != found)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " disagrees about whether document exists (got: " + JavaText.Format(found) + ")");
                }

                if (it2.DocID() != doc - 1)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " reports wrong doc ID (got: " + it2.DocID() + ")");
                }

                bool found2 = it2.AdvanceExact(doc - 1);
                if (found != found2)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " has unstable advanceExact");
                }

                if (i % 2 == 0)
                {
                    int doc2 = it2.NextDoc();
                    if (doc != doc2)
                    {
                        throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " was not found through advance() (got: " + doc2 + ")");
                    }

                    if (it2.DocID() != doc)
                    {
                        throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " reports wrong doc ID (got: " + it2.DocID() + ")");
                    }
                }
            }

            lastDoc = doc;
        }
    }

    private static void CheckBinaryDocValues(string fieldName, BinaryDocValues bdv, BinaryDocValues bdv2)
    {
        if (bdv.DocID() != -1)
        {
            throw new CheckIndexException("binary dv iterator for field: " + fieldName + " should start at docID=-1, but got " + bdv.DocID());
        }

        // TODO: we could add stats to DVs, e.g. total doc count w/ a value for this field
        for (int doc = bdv.NextDoc(); doc != NO_MORE_DOCS; doc = bdv.NextDoc())
        {
            BytesRef value = bdv.BinaryValue();
            value.IsValid();
            if (bdv2.AdvanceExact(doc) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + doc);
            }

            BytesRef value2 = bdv2.BinaryValue();
            if (value.Equals(value2) == false)
            {
                throw new CheckIndexException("nextDoc and advanceExact report different values: " + value + " != " + value2);
            }
        }
    }

    private static void CheckSortedDocValues(string fieldName, SortedDocValues dv, SortedDocValues dv2)
    {
        if (dv.DocID() != -1)
        {
            throw new CheckIndexException("sorted dv iterator for field: " + fieldName + " should start at docID=-1, but got " + dv.DocID());
        }

        int maxOrd = dv.GetValueCount() - 1;
        FixedBitSet seenOrds = new FixedBitSet(dv.GetValueCount());
        int maxOrd2 = -1;
        for (int doc = dv.NextDoc(); doc != NO_MORE_DOCS; doc = dv.NextDoc())
        {
            int ord = dv.OrdValue();
            if (ord == -1)
            {
                throw new CheckIndexException("dv for field: " + fieldName + " has -1 ord");
            }
            else if (ord < -1 || ord > maxOrd)
            {
                throw new CheckIndexException("ord out of bounds: " + ord);
            }
            else
            {
                maxOrd2 = Math.Max(maxOrd2, ord);
                seenOrds.Set(ord);
            }

            if (dv2.AdvanceExact(doc) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + doc);
            }

            int ord2 = dv2.OrdValue();
            if (ord != ord2)
            {
                throw new CheckIndexException("nextDoc and advanceExact report different ords: " + ord + " != " + ord2);
            }
        }

        if (maxOrd != maxOrd2)
        {
            throw new CheckIndexException("dv for field: " + fieldName + " reports wrong maxOrd=" + maxOrd + " but this is not the case: " + maxOrd2);
        }

        if (seenOrds.Cardinality() != dv.GetValueCount())
        {
            throw new CheckIndexException("dv for field: " + fieldName + " has holes in its ords, valueCount=" + dv.GetValueCount() + " but only used: " + seenOrds.Cardinality());
        }

        BytesRef lastValue = null;
        for (int i = 0; i <= maxOrd; i++)
        {
            BytesRef term = dv.LookupOrd(i);
            term.IsValid();
            if (lastValue != null)
            {
                if (term.CompareTo(lastValue) <= 0)
                {
                    throw new CheckIndexException("dv for field: " + fieldName + " has ords out of order: " + lastValue + " >=" + term);
                }
            }

            lastValue = BytesRef.DeepCopyOf(term);
        }
    }

    private static void CheckSortedSetDocValues(string fieldName, SortedSetDocValues dv, SortedSetDocValues dv2)
    {
        long maxOrd = dv.GetValueCount() - 1;
        LongBitSet seenOrds = new LongBitSet(dv.GetValueCount());
        long maxOrd2 = -1;
        for (int docID = dv.NextDoc(); docID != NO_MORE_DOCS; docID = dv.NextDoc())
        {
            int count = dv.DocValueCount();
            if (count == 0)
            {
                throw new CheckIndexException("sortedset dv for field: " + fieldName + " returned docValueCount=0 for docID=" + docID);
            }

            if (dv2.AdvanceExact(docID) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + docID);
            }

            int count2 = dv2.DocValueCount();
            if (count != count2)
            {
                throw new CheckIndexException("advanceExact reports different value count: " + count + " != " + count2);
            }

            long lastOrd = -1;
            int ordCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (count != dv.DocValueCount())
                {
                    throw new CheckIndexException("value count changed from " + count + " to " + dv.DocValueCount() + " during iterating over all values");
                }

                long ord = dv.NextOrd();
                long ord2 = dv2.NextOrd();
                if (ord != ord2)
                {
                    throw new CheckIndexException("nextDoc and advanceExact report different ords: " + ord + " != " + ord2);
                }

                if (ord <= lastOrd)
                {
                    throw new CheckIndexException("ords out of order: " + ord + " <= " + lastOrd + " for doc: " + docID);
                }

                if (ord < 0 || ord > maxOrd)
                {
                    throw new CheckIndexException("ord out of bounds: " + ord);
                }

                lastOrd = ord;
                maxOrd2 = Math.Max(maxOrd2, ord);
                seenOrds.Set(ord);
                ordCount++;
            }

            if (dv.DocValueCount() != dv2.DocValueCount())
            {
                throw new CheckIndexException("dv and dv2 report different values count after iterating over all values: " + dv.DocValueCount() + " != " + dv2.DocValueCount());
            }

            if (ordCount == 0)
            {
                throw new CheckIndexException("dv for field: " + fieldName + " returned docID=" + docID + " yet has no ordinals");
            }
        }

        if (maxOrd != maxOrd2)
        {
            throw new CheckIndexException("dv for field: " + fieldName + " reports wrong maxOrd=" + maxOrd + " but this is not the case: " + maxOrd2);
        }

        if (seenOrds.Cardinality() != dv.GetValueCount())
        {
            throw new CheckIndexException("dv for field: " + fieldName + " has holes in its ords, valueCount=" + dv.GetValueCount() + " but only used: " + seenOrds.Cardinality());
        }

        BytesRef lastValue = null;
        for (long i = 0; i <= maxOrd; i++)
        {
            BytesRef term = dv.LookupOrd(i);
            if (Asserts.Enabled && !(term.IsValid()))
                throw new InvalidOperationException("term.IsValid()");
            if (lastValue != null)
            {
                if (term.CompareTo(lastValue) <= 0)
                {
                    throw new CheckIndexException("dv for field: " + fieldName + " has ords out of order: " + lastValue + " >=" + term);
                }
            }

            lastValue = BytesRef.DeepCopyOf(term);
        }
    }

    private static void CheckSortedNumericDocValues(string fieldName, SortedNumericDocValues ndv, SortedNumericDocValues ndv2)
    {
        if (ndv.DocID() != -1)
        {
            throw new CheckIndexException("dv iterator for field: " + fieldName + " should start at docID=-1, but got " + ndv.DocID());
        }

        for (int docID = ndv.NextDoc(); docID != NO_MORE_DOCS; docID = ndv.NextDoc())
        {
            int count = ndv.DocValueCount();
            if (count == 0)
            {
                throw new CheckIndexException("sorted numeric dv for field: " + fieldName + " returned docValueCount=0 for docID=" + docID);
            }

            if (ndv2.AdvanceExact(docID) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + docID);
            }

            int count2 = ndv2.DocValueCount();
            if (count != count2)
            {
                throw new CheckIndexException("advanceExact reports different value count: " + count + " != " + count2);
            }

            long previous = long.MinValue;
            for (int j = 0; j < count; j++)
            {
                long value = ndv.NextValue();
                if (value < previous)
                {
                    throw new CheckIndexException("values out of order: " + value + " < " + previous + " for doc: " + docID);
                }

                previous = value;
                long value2 = ndv2.NextValue();
                if (value != value2)
                {
                    throw new CheckIndexException("advanceExact reports different value: " + value + " != " + value2);
                }
            }
        }
    }

    private static void CheckNumericDocValues(string fieldName, NumericDocValues ndv, NumericDocValues ndv2)
    {
        if (ndv.DocID() != -1)
        {
            throw new CheckIndexException("dv iterator for field: " + fieldName + " should start at docID=-1, but got " + ndv.DocID());
        }

        // TODO: we could add stats to DVs, e.g. total doc count w/ a value for this field
        for (int doc = ndv.NextDoc(); doc != NO_MORE_DOCS; doc = ndv.NextDoc())
        {
            long value = ndv.LongValue();
            if (ndv2.AdvanceExact(doc) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + doc);
            }

            long value2 = ndv2.LongValue();
            if (value != value2)
            {
                throw new CheckIndexException("advanceExact reports different value: " + value + " != " + value2);
            }
        }
    }

    private static void CheckBulkFetchNumericDocValues(string fieldName, NumericDocValues ndv, NumericDocValues ndv2, int maxDoc)
    {
        int[] docs = new int[16];
        long[] values = new long[16];
        for (int doc = -1; doc < maxDoc;)
        {
            int size = 0;
            for (int j = 0; j < docs.Length; ++j)
            {
                doc += 1 + (j & 0x03);
                if (doc >= maxDoc)
                {
                    break;
                }

                docs[size++] = doc;
            }

            long defaultValue = 42L;
            ndv.LongValues(size, docs, values, defaultValue);
            for (int j = 0; j < size; ++j)
            {
                long expected;
                if (ndv2.AdvanceExact(docs[j]))
                {
                    expected = ndv2.LongValue();
                }
                else
                {
                    expected = defaultValue;
                }

                if (values[j] != expected)
                {
                    throw new CheckIndexException("#longValues reports different value: " + values[j] + " != " + expected);
                }
            }
        }
    }

    private static void CheckBulkFetchBinaryDocValues(string fieldName, BinaryDocValues bdv, BinaryDocValues bdv2, int maxDoc)
    {
        int[] docs = new int[16];
        BytesRef[] values = new BytesRef[16];
        for (int doc = -1; doc < maxDoc;)
        {
            int size = 0;
            for (int j = 0; j < docs.Length; ++j)
            {
                doc += 1 + (j & 0x03);
                if (doc >= maxDoc)
                {
                    break;
                }

                docs[size++] = doc;
            }

            bdv.BinaryValues(size, docs, values);
            for (int j = 0; j < size; ++j)
            {
                if (bdv2.AdvanceExact(docs[j]))
                {
                    BytesRef expected = BytesRef.DeepCopyOf(bdv2.BinaryValue());
                    if (values[j] == null || values[j].Equals(expected) == false)
                    {
                        throw new CheckIndexException("field " + fieldName + " #binaryValues reports different value: " + values[j] + " != " + expected);
                    }
                }
                else
                {
                    if (values[j] != null)
                    {
                        throw new CheckIndexException("field " + fieldName + " #binaryValues reports non-null for missing doc: " + values[j]);
                    }
                }
            }
        }
    }

    private static void CheckDocValues(FieldInfo fi, int maxDoc, DocValuesProducer dvReader, Lucene.Index.CheckIndex.Status.DocValuesStatus status)
    {
        if (fi.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
        {
            status.totalSkippingIndex++;
            CheckDocValueSkipper(fi, dvReader.GetSkipper(fi));
        }

        switch (fi.GetDocValuesType())
        {
            case DocValuesType.SORTED:
                status.totalSortedFields++;
                CheckDVIterator(fi, dvReader.GetSorted);
                CheckSortedDocValues(fi.name, dvReader.GetSorted(fi), dvReader.GetSorted(fi));
                break;
            case DocValuesType.SORTED_NUMERIC:
                status.totalSortedNumericFields++;
                CheckDVIterator(fi, dvReader.GetSortedNumeric);
                CheckSortedNumericDocValues(fi.name, dvReader.GetSortedNumeric(fi), dvReader.GetSortedNumeric(fi));
                break;
            case DocValuesType.SORTED_SET:
                status.totalSortedSetFields++;
                CheckDVIterator(fi, dvReader.GetSortedSet);
                CheckSortedSetDocValues(fi.name, dvReader.GetSortedSet(fi), dvReader.GetSortedSet(fi));
                break;
            case DocValuesType.BINARY:
                status.totalBinaryFields++;
                CheckDVIterator(fi, dvReader.GetBinary);
                CheckBinaryDocValues(fi.name, dvReader.GetBinary(fi), dvReader.GetBinary(fi));
                CheckBulkFetchBinaryDocValues(fi.name, dvReader.GetBinary(fi), dvReader.GetBinary(fi), maxDoc);
                break;
            case DocValuesType.NUMERIC:
                status.totalNumericFields++;
                CheckDVIterator(fi, dvReader.GetNumeric);
                CheckNumericDocValues(fi.name, dvReader.GetNumeric(fi), dvReader.GetNumeric(fi));
                CheckBulkFetchNumericDocValues(fi.name, dvReader.GetNumeric(fi), dvReader.GetNumeric(fi), maxDoc);
                break;
            case DocValuesType.NONE:
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    /// <summary>
    /// Test term vectors.
    /// </summary>
    public static Status.TermVectorStatus TestTermVectors(CodecReader reader, TextWriter infoStream)
    {
        return TestTermVectors(reader, infoStream, false, Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS, false);
    }

    /// <summary>
    /// Test term vectors.
    /// </summary>
    public static Status.TermVectorStatus TestTermVectors(CodecReader reader, TextWriter infoStream, bool verbose, int level, bool failFast)
    {
        long startNS = DummySystem.NanoTime();
        Status.TermVectorStatus status = new Status.TermVectorStatus();
        FieldInfos fieldInfos = reader.GetFieldInfos();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: term vectors........");
            }

            PostingsEnum postings = null;
            // Only used if the Level is high enough to include slow checks:
            PostingsEnum postingsDocs = null;
            Bits liveDocs = reader.GetLiveDocs();
            FieldsProducer postingsFields;
            // TODO: testTermsIndex
            if (level >= Level.MIN_LEVEL_FOR_SLOW_CHECKS)
            {
                postingsFields = reader.GetPostingsReader();
                if (postingsFields != null)
                {
                    postingsFields = postingsFields.GetMergeInstance();
                }
            }
            else
            {
                postingsFields = null;
            }

            TermVectorsReader vectorsReader = reader.GetTermVectorsReader();
            if (vectorsReader != null)
            {
                vectorsReader = vectorsReader.GetMergeInstance();
                for (int j = 0; j < reader.MaxDoc(); ++j)
                {
                    if ((j & 0x03) == 0)
                    {
                        vectorsReader.Prefetch(j);
                    }

                    // Intentionally pull/visit (but don't count in
                    // stats) deleted documents to make sure they too
                    // are not corrupt:
                    Fields tfv = vectorsReader[j];
                    if (tfv != null)
                    {
                        // First run with no deletions:
                        CheckFields(tfv, null, 1, fieldInfos, null, false, true, infoStream, verbose, level);
                        // Only agg stats if the doc is live:
                        bool doStats = liveDocs == null || liveDocs[j];
                        if (doStats)
                        {
                            status.docCount++;
                        }

                        foreach (string field in tfv)
                        {
                            if (doStats)
                            {
                                status.totVectors++;
                            }

                            // Make sure FieldInfo thinks this field is vector'd:
                            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
                            if (fieldInfo.HasTermVectors() == false)
                            {
                                throw new CheckIndexException("docID=" + j + " has term vectors for field=" + field + " but FieldInfo has storeTermVector=false");
                            }

                            if (level >= Level.MIN_LEVEL_FOR_SLOW_CHECKS)
                            {
                                Terms terms = tfv.Terms(field);
                                Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                                bool postingsHasFreq = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
                                bool postingsHasPayload = fieldInfo.HasPayloads();
                                bool vectorsHasPayload = terms.HasPayloads();
                                if (postingsFields == null)
                                {
                                    throw new CheckIndexException("vector field=" + field + " does not exist in postings; doc=" + j);
                                }

                                Terms postingsTerms = postingsFields.Terms(field);
                                if (postingsTerms == null)
                                {
                                    throw new CheckIndexException("vector field=" + field + " does not exist in postings; doc=" + j);
                                }

                                Lucene.Index.TermsEnum postingsTermsEnum = postingsTerms.GetEnumerator();
                                bool hasProx = terms.HasOffsets() || terms.HasPositions();
                                int seekExactCounter = 0;
                                BytesRef term;
                                while ((term = termsEnum.Next()) != null)
                                {
                                    // This is the term vectors:
                                    postings = termsEnum.Postings(postings, PostingsEnum.ALL);
                                    if (Asserts.Enabled && !(postings != null))
                                        throw new InvalidOperationException("postings!=null");
                                    bool termExists;
                                    if ((seekExactCounter++ & 0x01) == 0)
                                    {
                                        termExists = postingsTermsEnum.SeekExact(term);
                                    }
                                    else
                                    {
                                        IOBooleanSupplier termExistsSupplier = postingsTermsEnum.PrepareSeekExact(term);
                                        termExists = termExistsSupplier != null && termExistsSupplier.Get();
                                    }

                                    if (termExists == false)
                                    {
                                        throw new CheckIndexException("vector term=" + term + " field=" + field + " does not exist in postings; doc=" + j);
                                    }

                                    // This is the inverted index ("real" postings):
                                    postingsDocs = postingsTermsEnum.Postings(postingsDocs, PostingsEnum.ALL);
                                    if (Asserts.Enabled && !(postingsDocs != null))
                                        throw new InvalidOperationException("postingsDocs!=null");
                                    int advanceDoc = postingsDocs.Advance(j);
                                    if (advanceDoc != j)
                                    {
                                        throw new CheckIndexException("vector term=" + term + " field=" + field + ": doc=" + j + " was not found in postings (got: " + advanceDoc + ")");
                                    }

                                    int doc = postings.NextDoc();
                                    if (doc != 0)
                                    {
                                        throw new CheckIndexException("vector for doc " + j + " didn't return docID=0: got docID=" + doc);
                                    }

                                    if (postingsHasFreq)
                                    {
                                        int tf = postings.Freq();
                                        if (postingsHasFreq && postingsDocs.Freq() != tf)
                                        {
                                            throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": freq=" + tf + " differs from postings freq=" + postingsDocs.Freq());
                                        }

                                        // Term vectors has prox?
                                        if (hasProx)
                                        {
                                            for (int i = 0; i < tf; i++)
                                            {
                                                int pos = postings.NextPosition();
                                                if (postingsTerms.HasPositions())
                                                {
                                                    int postingsPos = postingsDocs.NextPosition();
                                                    if (terms.HasPositions() && pos != postingsPos)
                                                    {
                                                        throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": pos=" + pos + " differs from postings pos=" + postingsPos);
                                                    }
                                                }

                                                // Call the methods to at least make
                                                // sure they don't throw exc:
                                                int startOffset = postings.StartOffset();
                                                int endOffset = postings.EndOffset();
                                                if (startOffset != -1 && endOffset != -1 && postingsTerms.HasOffsets())
                                                {
                                                    int postingsStartOffset = postingsDocs.StartOffset();
                                                    int postingsEndOffset = postingsDocs.EndOffset();
                                                    if (startOffset != postingsStartOffset)
                                                    {
                                                        throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": startOffset=" + startOffset + " differs from postings startOffset=" + postingsStartOffset);
                                                    }

                                                    if (endOffset != postingsEndOffset)
                                                    {
                                                        throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": endOffset=" + endOffset + " differs from postings endOffset=" + postingsEndOffset);
                                                    }
                                                }

                                                BytesRef payload = postings.GetPayload();
                                                if (payload != null)
                                                {
                                                    if (Asserts.Enabled && !(vectorsHasPayload))
                                                        throw new InvalidOperationException("vectorsHasPayload");
                                                }

                                                if (postingsHasPayload && vectorsHasPayload)
                                                {
                                                    if (payload == null)
                                                    {
                                                        // we have payloads, but not at this position.
                                                        // postings has payloads too, it should not have one at this position
                                                        if (postingsDocs.GetPayload() != null)
                                                        {
                                                            throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + " has no payload but postings does: " + postingsDocs.GetPayload());
                                                        }
                                                    }
                                                    else
                                                    {
                                                        // we have payloads, and one at this position
                                                        // postings should also have one at this position, with the same bytes.
                                                        if (postingsDocs.GetPayload() == null)
                                                        {
                                                            throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + " has payload=" + payload + " but postings does not.");
                                                        }

                                                        BytesRef postingsPayload = postingsDocs.GetPayload();
                                                        if (payload.Equals(postingsPayload) == false)
                                                        {
                                                            throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + " has payload=" + payload + " but differs from postings payload=" + postingsPayload);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            float vectorAvg = status.docCount == 0 ? 0 : status.totVectors / (float)(status.docCount);
            Msg(infoStream, String.Format(Locale.ROOT, "OK [{0} total term vector count; avg {1:F1} term/freq vector fields per doc] [took {2:F3} sec]", status.totVectors, vectorAvg, NsToSec(DummySystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw;
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// Repairs the index using previously returned result from {@link #checkIndex}. Note that this
    /// does not remove any of the unreferenced files after it's done; you must separately open an
    /// {@link IndexWriter}, which deletes unreferenced files when it's created.
    /// 
    /// <p><b>WARNING</b>: this writes a new segments file into the index, effectively removing all
    /// documents in broken segments from the index. BE CAREFUL.
    /// </summary>
    public void ExorciseIndex(Status result)
    {
        EnsureOpen();
        if (result.partial)
        {
            throw new ArgumentException("can only exorcise an index that was fully checked (this status checked a subset of segments)");
        }

        result.newSegments.Changed();
        result.newSegments.Commit(result.dir);
    }

    private static bool assertsOn;
    private static bool TestAsserts()
    {
        assertsOn = true;
        return true;
    }

    /// <summary>
    /// Check whether asserts are enabled or not.
    /// </summary>
    /// <returns>true iff asserts are enabled</returns>
    public static bool AssertsOn()
    {
        if (Asserts.Enabled && !(TestAsserts()))
            throw new InvalidOperationException("TestAsserts()");
        return assertsOn;
    }

    /// <summary>
    /// Command-line interface to check and exorcise corrupt segments from an index.
    /// 
    /// <p>Run it like this:
    /// 
    /// <pre>
    /// java -ea:lucene... lucene.index.CheckIndex pathToIndex [-exorcise] [-verbose] [-segment X] [-segment Y]
    /// </pre>
    /// 
    /// <ul>
    ///   <li><code>-exorcise</code>: actually write a new segments_N file, removing any problematic
    ///       segments. *LOSES DATA*
    ///   <li><code>-segment X</code>: only check the specified segment(s). This can be specified
    ///       multiple times, to check more than one segment: <code>-segment _2 * -segment _a</code>.
    ///       You can't use this with the -exorcise option.
    /// </ul>
    /// 
    /// <p><b>WARNING</b>: <code>-exorcise</code> should only be used on an emergency basis as it will
    /// cause documents (perhaps many) to be permanently removed from the index. Always make a backup
    /// copy of your index before running this! Do not run this tool on an index that is actively being
    /// written to. You have been warned!
    /// 
    /// <p>Run without -exorcise, this tool will open the index, report version information and report
    /// any exceptions it hits and what action it would take if -exorcise were specified. With
    /// -exorcise, this tool will remove any segments that have issues and write a new segments_N file.
    /// This means all documents contained in the affected segments will be removed.
    /// 
    /// <p>This tool exits with exit code 1 if the index cannot be opened or has any corruption, else
    /// 0.
    /// </summary>
    //public static void Main(string[] args)
    //{
    //    int exitCode = DoMain(args);
    //    DummySystem.Exit(exitCode);
    //}

    /// <summary>
    /// Run-time configuration options for CheckIndex commands.
    /// </summary>
    public class Options
    {
        internal bool doExorcise = false;
        internal bool verbose = false;
        internal int level = Level.DEFAULT_VALUE;
        internal int threadCount;
        internal IList<string> onlySegments = new List<string>();
        internal string indexPath = null;
        internal string dirImpl = null;
        internal TextWriter @out = null;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Options()
        {
        }

        /// <summary>
        /// Get the name of the FSDirectory implementation class to use.
        /// </summary>
        public virtual string GetDirImpl()
        {
            return dirImpl;
        }

        /// <summary>
        /// Get the directory containing the index.
        /// </summary>
        public virtual string GetIndexPath()
        {
            return indexPath;
        }

        /// <summary>
        /// Set the PrintStream to use for reporting results.
        /// </summary>
        public virtual void SetOut(StreamWriter @out)
        {
            this.@out = @out;
        }
    }

    // actual main: returns exit code instead of terminating JVM (for easy testing)
    //[SuppressForbidden(reason: "System.out required: command line tool")]
    //private static int Main(string[] args)
    //{
    //    Options opts;
    //    try
    //    {
    //        opts = ParseOptions(args);
    //    }
    //    catch (ArgumentException e)
    //    {
    //        DummySystem.@out.Println(e.GetMessage());
    //        return 1;
    //    }

    //    if (AssertsOn() == false)
    //    {
    //        DummySystem.@out.Println("\nNOTE: testing will be more thorough if you run java with '-ea:lucene...', so assertions are enabled");
    //    }

    //    DummySystem.@out.Println("\nOpening index @ " + opts.indexPath + "\n");
    //    Lucene.Store.Directory directory;
    //    System.IO.FileSystemInfo path = new DirectoryInfo(opts.indexPath);
    //    try
    //    {
    //        if (opts.dirImpl == null)
    //        {
    //            directory = FSDirectory.Open(path);
    //        }
    //        else
    //        {
    //            directory = CommandLineUtil.NewFSDirectory(opts.dirImpl, path);
    //        }
    //    }
    //    catch (Exception t)
    //    {
    //        DummySystem.@out.Println("ERROR: could not open directory \"" + opts.indexPath + "\"; exiting");
    //        t.PrintStackTrace(DummySystem.@out);
    //        return 1;
    //    }

    //    using (Lucene.Store.Directory dir = directory)
    //    using (CheckIndex checker = new CheckIndex(dir))
    //    {
    //        opts.@out = DummySystem.@out;
    //        return checker.DoCheck(opts);
    //    }
    //}

    /// <summary>
    /// Class with static variables with information about CheckIndex's -level parameter.
    /// </summary>
    public class Level
    {
        private Level()
        {
        }

        /// <summary>
        /// Minimum valid level.
        /// </summary>
        public static readonly int MIN_VALUE = 1;
        /// <summary>
        /// Maximum valid level.
        /// </summary>
        public static readonly int MAX_VALUE = 3;
        /// <summary>
        /// The default level if none is specified.
        /// </summary>
        public static readonly int DEFAULT_VALUE = MIN_VALUE;
        /// <summary>
        /// Minimum level required to run checksum checks.
        /// </summary>
        public static readonly int MIN_LEVEL_FOR_CHECKSUM_CHECKS = 1;
        /// <summary>
        /// Minimum level required to run integrity checks.
        /// </summary>
        public static readonly int MIN_LEVEL_FOR_INTEGRITY_CHECKS = 2;
        /// <summary>
        /// Minimum level required to run slow checks.
        /// </summary>
        public static readonly int MIN_LEVEL_FOR_SLOW_CHECKS = 3;
        /// <summary>
        /// Checks if given level value is within the allowed bounds else it raises an Exception.
        /// </summary>
        public static void CheckIfLevelInBounds(int levelVal)
        {
            if (levelVal < Level.MIN_VALUE || levelVal > Level.MAX_VALUE)
            {
                throw new ArgumentException(String.Format(Locale.ROOT, "ERROR: given value: '{0}' for -level option is out of bounds. Please use a value from '{1}'->'{2}'", levelVal, Level.MIN_VALUE, Level.MAX_VALUE));
            }
        }
    }

    /// <summary>
    /// Parse command line args into fields
    /// </summary>
    /// <param name = "args">The command line arguments</param>
    /// <returns>An Options struct</returns>
    /// <exception cref = "IllegalArgumentException">if any of the CLI args are invalid</exception>
    [SuppressForbidden(reason: "System.err required: command line tool")]
    public static Options ParseOptions(string[] args)
    {
        Options opts = new Options();
        int i = 0;
        while (i < args.Length)
        {
            string arg = args[i];
            if ("-level".Equals(arg))
            {
                if (i == args.Length - 1)
                {
                    throw new ArgumentException("ERROR: missing value for -level option");
                }

                i++;
                int level = int.Parse(args[i], CultureInfo.InvariantCulture);
                Level.CheckIfLevelInBounds(level);
                opts.level = level;
            }
            else if ("-exorcise".Equals(arg))
            {
                opts.doExorcise = true;
            }
            else if (arg.Equals("-verbose"))
            {
                opts.verbose = true;
            }
            else if (arg.Equals("-segment"))
            {
                if (i == args.Length - 1)
                {
                    throw new ArgumentException("ERROR: missing name for -segment option");
                }

                i++;
                opts.onlySegments.Add(args[i]);
            }
            else if ("-dir-impl".Equals(arg))
            {
                if (i == args.Length - 1)
                {
                    throw new ArgumentException("ERROR: missing value for -dir-impl option");
                }

                i++;
                opts.dirImpl = args[i];
            }
            else if ("-threadCount".Equals(arg))
            {
                if (i == args.Length - 1)
                {
                    throw new ArgumentException("-threadCount requires a following number");
                }

                i++;
                opts.threadCount = int.Parse(args[i], CultureInfo.InvariantCulture);
                if (opts.threadCount <= 0)
                {
                    throw new ArgumentException("-threadCount requires a number larger than 0, but got: " + opts.threadCount);
                }
            }
            else
            {
                if (opts.indexPath != null)
                {
                    throw new ArgumentException("ERROR: unexpected extra argument '" + args[i] + "'");
                }

                opts.indexPath = args[i];
            }

            i++;
        }

        if (opts.indexPath == null)
        {
            throw new ArgumentException("\nERROR: index path not specified" + "\nUsage: java lucene.index.CheckIndex pathToIndex [-exorcise] [-level X] [-segment X] [-segment Y] [-threadCount X] [-dir-impl X]\n" + "\n" + "  -exorcise: actually write a new segments_N file, removing any problematic segments\n" + "  -level X: sets the detail level of the check. The higher the value, the more checks are done.\n" + "         1 - (Default) Checksum checks only.\n" + "         2 - All level 1 checks + logical integrity checks.\n" + "         3 - All level 2 checks + slow checks.\n" + "  -codec X: when exorcising, codec to write the new segments_N file with\n" + "  -verbose: print additional details\n" + "  -segment X: only check the specified segments.  This can be specified multiple\n" + "              times, to check more than one segment, e.g. '-segment _2 -segment _a'.\n" + "              You can't use this with the -exorcise option\n" + "  -threadCount X: number of threads used to check index concurrently.\n" + "                  When not specified, this will default to the number of CPU cores.\n" + "                  When '-threadCount 1' is used, index checking will be performed sequentially.\n" + "  -dir-impl X: use a specific " + typeof(FSDirectory).GetSimpleName() + " implementation. " + "If no package is specified the " + typeof(FSDirectory).Namespace + " package will be used.\n" + "CheckIndex only verifies file checksums as default.\n" + "Use -level with value of '2' or higher if you also want to check segment file contents.\n\n" + "**WARNING**: -exorcise *LOSES DATA*. This should only be used on an emergency basis as it will cause\n" + "documents (perhaps many) to be permanently removed from the index.  Always make\n" + "a backup copy of your index before running this!  Do not run this tool on an index\n" + "that is actively being written to.  You have been warned!\n" + "\n" + "Run without -exorcise, this tool will open the index, report version information\n" + "and report any exceptions it hits and what action it would take if -exorcise were\n" + "specified.  With -exorcise, this tool will remove any segments that have issues and\n" + "write a new segments_N file.  This means all documents contained in the affected\n" + "segments will be removed.\n" + "\n" + "This tool exits with exit code 1 if the index cannot be opened or has any\n" + "corruption, else 0.\n");
        }

        if (opts.onlySegments.IsEmpty())
        {
            opts.onlySegments = null;
        }
        else if (opts.doExorcise)
        {
            throw new ArgumentException("ERROR: cannot specify both -exorcise and -segment");
        }

        return opts;
    }

    /// <summary>
    /// Actually perform the index check
    /// </summary>
    /// <param name = "opts">The options to use for this check</param>
    /// <returns>0 iff the index is clean, 1 otherwise</returns>
    [SuppressForbidden(reason: "Thread sleep")]
    public int DoCheck(Options opts)
    {
        SetLevel(opts.level);
        SetInfoStream(opts.@out, opts.verbose);
        // user provided thread count via command line argument, overriding the default with user
        // provided value
        if (opts.threadCount > 0)
        {
            SetThreadCount(opts.threadCount);
        }

        Status result = DoCheckIndex(opts.onlySegments);
        if (result.missingSegments)
        {
            return 1;
        }

        if (result.clean == false)
        {
            if (opts.doExorcise == false)
            {
                opts.@out.Println("WARNING: would write new segments file, and " + result.totLoseDocCount + " documents would be lost, if -exorcise were specified\n");
            }
            else
            {
                opts.@out.Println("WARNING: " + result.totLoseDocCount + " documents will be lost\n");
                opts.@out.Println("NOTE: will write new segments file in 5 seconds; this will remove " + result.totLoseDocCount + " docs from the index. YOU WILL LOSE DATA. THIS IS YOUR LAST CHANCE TO CTRL+C!");
                for (int s = 0; s < 5; s++)
                {
                    Thread.Sleep(1000);
                    opts.@out.Println("  " + (5 - s) + "...");
                }

                opts.@out.Println("Writing...");
                ExorciseIndex(result);
                opts.@out.Println("OK");
                opts.@out.Println("Wrote new segments file \"" + result.newSegments.GetSegmentsFileName() + "\"");
            }
        }

        opts.@out.Println();
        return result.clean ? 0 : 1;
    }

    private static Status.SoftDeletesStatus CheckSoftDeletes(string softDeletesField, SegmentCommitInfo info, SegmentReader reader, TextWriter infoStream, bool failFast)
    {
        Status.SoftDeletesStatus status = new Status.SoftDeletesStatus();
        if (infoStream != null)
            infoStream.Print("    test: check soft deletes.....");
        try
        {
            int softDeletes = PendingSoftDeletes.CountSoftDeletes(FieldExistsQuery.GetDocValuesDocIdSetIterator(softDeletesField, reader), reader.GetLiveDocs());
            if (softDeletes != info.GetSoftDelCount())
            {
                throw new CheckIndexException("actual soft deletes: " + softDeletes + " but expected: " + info.GetSoftDelCount());
            }
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static double NsToSec(long ns)
    {
        return ns / (double)(TimeUnit.SECONDS.ToNanos(1));
    }

    /// <summary>
    /// The marker RuntimeException used by CheckIndex APIs when index integrity failure is detected.
    /// </summary>
    public class CheckIndexException : Exception
    {
        /// <summary>
        /// Constructs a new CheckIndexException with the error message
        /// </summary>
        /// <param name = "message">the detailed error message.</param>
        public CheckIndexException(string message) : base(message)
        {
        }

        /// <summary>
        /// Constructs a new CheckIndexException with the error message, and the root cause
        /// </summary>
        /// <param name = "message">the detailed error message.</param>
        /// <param name = "cause">the underlying cause.</param>
        public CheckIndexException(string message, Exception cause) : base(message, cause)
        {
        }
    }
}
