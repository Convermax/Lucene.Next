using System.Globalization;
using System.Text;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Documents;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Hnsw;
using static Lucene.Index.CheckIndex.Status;
using static Lucene.Index.PointValues;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Basic tool and API to check the health of an index and write a new segments file that removes
/// reference to problematic segments.
/// </para>
/// <para>
/// As this tool checks every byte in the index, on a large index it can take quite a long time to
/// run.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CheckIndex : IDisposable
{
    private readonly Directory dir;
    private readonly Lucene.Store.Lock writeLock;
    private readonly NumberFormat nf = NumberFormat.GetInstance(Locale.Root);
    private TextWriter infoStream;
    private volatile bool closed;
    /// <summary>
    /// Returned from <see cref="CheckIndex"/> detailing the health and status of the index.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class Status
    {
        internal Status()
        {
        }

        /// <summary>
        /// True if no problems were found with the index.
        /// </summary>
        public bool Clean;
        /// <summary>
        /// True if we were unable to locate and load the segments_N file.
        /// </summary>
        public bool MissingSegments;

        /// <summary>
        /// Name of the segment whose <c>.si</c> file could not be read, when that is why <c>MissingSegments</c> is set; null when the commit point itself could not be parsed far enough to
        /// name a segment.
        /// </summary>
        public string BrokenSegmentName;

        /// <summary>
        /// Name of latest segments_N file in the index.
        /// </summary>
        public string SegmentsFileName;
        /// <summary>
        /// Number of segments in the index.
        /// </summary>
        public int NumSegments;
        /// <summary>
        /// Empty unless you passed specific segments list to check as optional 3rd argument.
        /// </summary>
        /// <seealso cref="CheckIndex.CheckIndex(Directory)"/>
        public IList<string> SegmentsChecked = new List<string>();
        /// <summary>
        /// True if the index was created with a newer version of Lucene than the CheckIndex tool.
        /// </summary>
        public bool ToolOutOfDate;
        /// <summary>
        /// List of <see cref="SegmentInfoStatus"/> instances, detailing status of each segment.
        /// </summary>
        public IList<SegmentInfoStatus> SegmentInfos = new List<SegmentInfoStatus>();
        /// <summary>
        /// Directory index is in.
        /// </summary>
        public Directory Dir;
        /// <summary>
        /// SegmentInfos instance containing only segments that had no problems (this is used with the
        /// <see cref="CheckIndex.ExorciseIndex"/> method to repair the index).
        /// </summary>
        internal SegmentInfos newSegments;
        /// <summary>
        /// How many documents will be lost to bad segments.
        /// </summary>
        public int TotLoseDocCount;
        /// <summary>
        /// How many bad segments were found.
        /// </summary>
        public int NumBadSegments;
        /// <summary>
        /// True if we checked only specific segments (<c>CheckIndex(IList)</c> was called with non-null
        /// argument).
        /// </summary>
        public bool Partial;
        /// <summary>
        /// The greatest segment name.
        /// </summary>
        public long MaxSegmentName;
        /// <summary>
        /// Whether the SegmentInfos.counter is greater than any of the segments' names.
        /// </summary>
        public bool ValidCounter;
        /// <summary>
        /// Holds the userData of the last commit in the index
        /// </summary>
        public IDictionary<string, string> UserData;
        /// <summary>
        /// Holds the status of each segment in the index. See <c>SegmentInfos</c>.
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public class SegmentInfoStatus
        {
            internal SegmentInfoStatus()
            {
            }

            /// <summary>
            /// Name of the segment.
            /// </summary>
            public string Name;
            /// <summary>
            /// Codec used to read this segment.
            /// </summary>
            public Codec Codec;
            /// <summary>
            /// Document count (does not take deletions into account).
            /// </summary>
            public int MaxDoc;
            /// <summary>
            /// True if segment is compound file format.
            /// </summary>
            public bool Compound;
            /// <summary>
            /// Number of files referenced by this segment.
            /// </summary>
            public int NumFiles;
            /// <summary>
            /// Net size (MB) of the files referenced by this segment.
            /// </summary>
            public double SizeMB;
            /// <summary>
            /// True if this segment has pending deletions.
            /// </summary>
            public bool HasDeletions;
            /// <summary>
            /// Current deletions generation.
            /// </summary>
            public long DeletionsGen;
            /// <summary>
            /// True if we were able to open a CodecReader on this segment.
            /// </summary>
            public bool OpenReaderPassed;
            /// <summary>
            /// doc count in this segment
            /// </summary>
            public int ToLoseDocCount;
            /// <summary>
            /// Map that includes certain debugging details that IndexWriter records into each segment it
            /// creates
            /// </summary>
            public IDictionary<string, string> Diagnostics;
            /// <summary>
            /// Status for testing of livedocs
            /// </summary>
            public LiveDocStatus LiveDocStatus;
            /// <summary>
            /// Status for testing of field infos
            /// </summary>
            public FieldInfoStatus FieldInfoStatus;
            /// <summary>
            /// Status for testing of field norms (null if field norms could not be tested).
            /// </summary>
            public FieldNormStatus FieldNormStatus;
            /// <summary>
            /// Status for testing of indexed terms (null if indexed terms could not be tested).
            /// </summary>
            public TermIndexStatus TermIndexStatus;
            /// <summary>
            /// Status for testing of stored fields (null if stored fields could not be tested).
            /// </summary>
            public StoredFieldStatus StoredFieldStatus;
            /// <summary>
            /// Status for testing of term vectors (null if term vectors could not be tested).
            /// </summary>
            public TermVectorStatus TermVectorStatus;
            /// <summary>
            /// Status for testing of DocValues (null if DocValues could not be tested).
            /// </summary>
            public CheckIndex.Status.DocValuesStatus DocValuesStatus;
            /// <summary>
            /// Status for testing of PointValues (null if PointValues could not be tested).
            /// </summary>
            public PointsStatus PointsStatus;
            /// <summary>
            /// Status of index sort
            /// </summary>
            public IndexSortStatus IndexSortStatus;
            /// <summary>
            /// Status of vectors
            /// </summary>
            public VectorValuesStatus VectorValuesStatus;
            /// <summary>
            /// Status of HNSW graph
            /// </summary>
            public HnswGraphsStatus HnswGraphsStatus;
            /// <summary>
            /// Status of soft deletes
            /// </summary>
            public SoftDeletesStatus SoftDeletesStatus;
            /// <summary>
            /// Exception thrown during segment test (null on success)
            /// </summary>
            public Exception Error;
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
            public int NumDeleted;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TotFields = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TotFields = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TermCount = 0L;
            /// <summary>
            /// Number of terms with zero live docs.
            /// </summary>
            public long DelTermCount = 0L;
            /// <summary>
            /// Total frequency across all terms.
            /// </summary>
            public long TotFreq = 0L;
            /// <summary>
            /// Total number of positions.
            /// </summary>
            public long TotPos = 0L;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception Error;
            /// <summary>
            /// Holds details of block allocations in the block tree terms dictionary (this is only set if
            /// the <see cref="PostingsFormat"/> for this segment uses block tree).
            /// </summary>
            public Dictionary<string, object> BlockTreeStats = null;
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
            public int DocCount = 0;
            /// <summary>
            /// Total number of stored fields tested.
            /// </summary>
            public long TotFields = 0;
            /// <summary>
            /// Exception thrown during stored fields test (null on success)
            /// </summary>
            public Exception Error;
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
            public int DocCount = 0;
            /// <summary>
            /// Total number of term vectors tested.
            /// </summary>
            public long TotVectors = 0;
            /// <summary>
            /// Exception thrown during term vector test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TotalValueFields;
            /// <summary>
            /// Total number of numeric fields
            /// </summary>
            public long TotalNumericFields;
            /// <summary>
            /// Total number of binary fields
            /// </summary>
            public long TotalBinaryFields;
            /// <summary>
            /// Total number of sorted fields
            /// </summary>
            public long TotalSortedFields;
            /// <summary>
            /// Total number of sortednumeric fields
            /// </summary>
            public long TotalSortedNumericFields;
            /// <summary>
            /// Total number of sortedset fields
            /// </summary>
            public long TotalSortedSetFields;
            /// <summary>
            /// Total number of skipping index tested.
            /// </summary>
            public long TotalSkippingIndex;
            /// <summary>
            /// Exception thrown during doc values test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TotalValuePoints;
            /// <summary>
            /// Total number of fields with points.
            /// </summary>
            public int TotalValueFields;
            /// <summary>
            /// Exception thrown during point values test (null on success)
            /// </summary>
            public Exception Error;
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
            public long TotalVectorValues;
            /// <summary>
            /// Total number of fields with vectors.
            /// </summary>
            public int TotalKnnVectorFields;
            /// <summary>
            /// Exception thrown during vector values test (null on success)
            /// </summary>
            public Exception Error;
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
            public IList<int?> NumNodesAtLevel;
            /// <summary>
            /// Connectedness at each level represented as a fraction
            /// </summary>
            public IList<string> ConnectednessAtLevel;
        }

        /// <summary>
        /// Status from testing all HNSW graphs
        /// </summary>
        public sealed class HnswGraphsStatus
        {
            internal HnswGraphsStatus()
            {
                this.HnswGraphsStatusByField = new Dictionary<string, HnswGraphStatus>();
            }

            /// <summary>
            /// Status of the HNSW graph keyed with field name
            /// </summary>
            public Dictionary<string, HnswGraphStatus> HnswGraphsStatusByField;
            /// <summary>
            /// Exception thrown during term index test (null on success)
            /// </summary>
            public Exception Error;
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
            public Exception Error;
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
            public Exception Error;
        }
    }

    /// <summary>
    /// Create a new CheckIndex on the directory.
    /// </summary>
    public CheckIndex(Directory dir) : this(dir, dir.ObtainLock(IndexWriter.WriteLockName))
    {
    }

    /// <summary>
    /// Expert: create a directory with the specified lock. This should really not be used except for
    /// unit tests!!!! It exists only to support special tests (such as TestIndexWriterExceptions*),
    /// that would otherwise be more complicated to debug if they had to close the writer for each
    /// check.
    /// </summary>
    public CheckIndex(Directory dir, Lucene.Store.Lock writeLock)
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
    /// Gets or sets Level, the higher the value, the more additional checks are performed. This will likely
    /// drastically increase time it takes to run CheckIndex! See <see cref="CheckIndexLevel"/>
    /// </summary>
    public int Level
    {
        get => level;
        set
        {
            CheckIndexLevel.CheckIfLevelInBounds(value);
            level = value;
        }
    }

    private bool failFast;

    /// <summary>
    /// If true, just throw the original exception immediately when corruption is detected, rather than
    /// continuing to iterate to other segments looking for more corruption.
    /// </summary>
    public bool FailFast
    {
        get => failFast;
        set => failFast = value;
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
    /// Set infoStream where messages should go. See <see cref="SetInfoStream(TextWriter, bool)"/>.
    /// </summary>
    public void SetInfoStream(TextWriter @out)
    {
        SetInfoStream(@out, false);
    }

    private static void Msg(TextWriter @out, MemoryStream msg)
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
    /// <para>
    /// Returns a <see cref="Status"/> instance detailing the state of the index.
    /// </para>
    /// <para>
    /// As this method checks every byte in the index, on a large index it can take quite a long
    /// time to run.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: make sure you only call this when the index is not opened by any writer.
    /// </para>
    /// </summary>
    public Status DoCheckIndex()
    {
        return DoCheckIndex(null);
    }

    /// <summary>
    /// Returns a <see cref="Status"/> instance detailing the state of the index.
    /// </summary>
    /// <param name="onlySegments"><para>
    /// list of specific segment names to check
    /// </para>
    /// <para>
    /// As this method checks every byte in the specified segments, on a large index it can take
    ///     quite a long time to run.
    /// </para></param>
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
                    executorService.AwaitTermination(5, TimeUnit.Seconds);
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
    /// <para>
    /// Returns a <see cref="Status"/> instance detailing the state of the index.
    /// </para>
    /// <para>
    /// This method allows caller to pass in customized ExecutorService to speed up the check.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: make sure you only call this when the index is not opened by any writer.
    /// </para>
    /// </summary>
    public Status DoCheckIndex(IList<string> onlySegments, ExecutorService executorService)
    {
        EnsureOpen();
        long startNS = JavaSystem.NanoTime();
        Status result = new Status();
        result.Dir = dir;
        string[] files = dir.ListAll();
        string lastSegmentsFile = SegmentInfos.GetLastCommitSegmentsFileName(files);
        if (lastSegmentsFile == null)
        {
            throw new IndexNotFoundException("no segments* file found in " + dir + ": files: " + Arrays.ToString(files));
        }

        SegmentInfos lastCommit = null;
        IList<string> allSegmentsFiles = new List<string>();
        foreach (string fileName in files)
        {
            if (fileName.StartsWith(IndexFileNames.Segments, StringComparison.Ordinal) && fileName.Equals(SegmentInfos.OldSegmentsGen) == false)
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
                    result.BrokenSegmentName = corrupt.SegmentName;
                    message = "ERROR: could not read segment \"" + corrupt.SegmentName + "\" referenced by the " + which + " commit point in segments file \"" + fileName + "\": its " + corrupt.SegmentName + ".si is missing or corrupt";
                }
                else
                {
                    message = "ERROR: could not read " + which + " commit point from segments file \"" + fileName + "\" in directory";
                }

                Msg(infoStream, message);
                result.MissingSegments = true;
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
            result.MissingSegments = true;
            return result;
        }

        if (infoStream != null)
        {
            int maxDoc = 0;
            int delCount = 0;
            foreach (SegmentCommitInfo info in lastCommit)
            {
                maxDoc += info.Info.MaxDoc + info.DelCount;
                delCount += info.DelCount;
            }

            infoStream.Printf(Locale.Root, "%.2f%% total deletions; %d documents; %d deletions%n", maxDoc == 0 ? 0 : 100.0 * delCount / maxDoc, maxDoc, delCount);
        }

        // find the oldest and newest segment versions
        Version oldest = null;
        Version newest = null;
        string oldSegs = null;
        foreach (SegmentCommitInfo si in lastCommit)
        {
            Version version = si.Info.Version;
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
        string segmentsFileName = lastCommit.SegmentsFileName;
        result.SegmentsFileName = segmentsFileName;
        result.NumSegments = numSegments;
        result.UserData = lastCommit.UserData;
        string userDataString;
        if (lastCommit.UserData.Count > 0)
        {
            userDataString = " userData=" + JavaText.Format(lastCommit.UserData);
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

        Msg(infoStream, "Segments file=" + segmentsFileName + " numSegments=" + numSegments + " " + versionString + " id=" + StringHelper.IdToString(lastCommit.Id) + userDataString);
        if (onlySegments != null)
        {
            result.Partial = true;
            if (infoStream != null)
            {
                infoStream.Print("\nChecking only these segments:");
                foreach (string s in onlySegments)
                {
                    infoStream.Print(" " + s);
                }
            }

            result.SegmentsChecked.AddAll(onlySegments);
            Msg(infoStream, ":");
        }

        result.newSegments = lastCommit.Clone();
        result.newSegments.Clear();
        result.MaxSegmentName = -1;
        // checks segments sequentially
        if (executorService == null)
        {
            for (int i = 0; i < numSegments; i++)
            {
                SegmentCommitInfo info = lastCommit.GetInfo(i);
                UpdateMaxSegmentName(result, info);
                if (onlySegments != null && !onlySegments.Contains(info.Info.Name))
                {
                    continue;
                }

                Msg(infoStream, (1 + i) + " of " + numSegments + ": name=" + info.Info.Name + " maxDoc=" + info.Info.MaxDoc);
                Status.SegmentInfoStatus segmentInfoStatus = TestSegment(lastCommit, info, infoStream);
                ProcessSegmentInfoStatusResult(result, info, segmentInfoStatus);
            }
        }
        else
        {
            MemoryStream[] outputs = new MemoryStream[numSegments];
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
                    return info1.SizeInBytes.CompareTo(info2.SizeInBytes);
                }
                catch (IOException e)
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
                if (onlySegments != null && !onlySegments.Contains(info.Info.Name))
                {
                    continue;
                }

                SegmentInfos finalSis = lastCommit;
                MemoryStream output = new MemoryStream();
                StreamWriter stream = new StreamWriter(output, Encoding.UTF8);
                stream.AutoFlush = true;
                Msg(stream, (1 + i) + " of " + numSegments + ": name=" + info.Info.Name + " maxDoc=" + info.Info.MaxDoc);
                outputs[i] = output;
                futures[i] = RunAsyncSegmentCheck<SegmentInfoStatus>(() => TestSegment(finalSis, info, stream), executorService);
            }

            for (int i = 0; i < numSegments; i++)
            {
                SegmentCommitInfo info = segmentCommitInfos[i];
                if (onlySegments != null && !onlySegments.Contains(info.Info.Name))
                {
                    continue;
                }

                MemoryStream output = outputs[i];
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
                    Msg(infoStream, "ERROR: Interrupted exception occurred when getting segment check result for segment " + info.Info.Name);
                    if (infoStream != null)
                        e.PrintStackTrace(infoStream);
                }
                catch (ExecutionException e)
                {
                    Msg(infoStream, output.ToString(Encoding.UTF8));
                    if (Asserts.Enabled && !failFast)
                        throw new InvalidOperationException("failFast");
                    throw new CheckIndexException("Segment " + info.Info.Name + " check failed.", e.GetCause());
                }

                Msg(infoStream, output);
                ProcessSegmentInfoStatusResult(result, info, segmentInfoStatus);
            }
        }

        if (0 == result.NumBadSegments)
        {
            result.Clean = true;
        }
        else
        {
            Msg(infoStream, "WARNING: " + result.NumBadSegments + " broken segments (containing " + result.TotLoseDocCount + " documents) detected");
        }

        result.ValidCounter = result.MaxSegmentName < lastCommit.Counter;
        if (result.ValidCounter == false)
        {
            result.Clean = false;
            result.newSegments.Counter = result.MaxSegmentName + 1;
            Msg(infoStream, "ERROR: Next segment name counter " + lastCommit.Counter + " is not greater than max segment name " + result.MaxSegmentName);
        }

        if (result.Clean)
        {
            Msg(infoStream, "No problems were detected with this index.\n");
        }

        Msg(infoStream, String.Format(Locale.Root, "Took {0:F3} sec total.", NsToSec(JavaSystem.NanoTime() - startNS)));
        return result;
    }

    private void UpdateMaxSegmentName(Status result, SegmentCommitInfo info)
    {
        long segmentName = LongUtils.ToInt64(info.Info.Name.Substring(1), Character.MaxRadix);
        if (segmentName > result.MaxSegmentName)
        {
            result.MaxSegmentName = segmentName;
        }
    }

    private void ProcessSegmentInfoStatusResult(Status result, SegmentCommitInfo info, Status.SegmentInfoStatus segmentInfoStatus)
    {
        result.SegmentInfos.Add(segmentInfoStatus);
        if (segmentInfoStatus.Error != null)
        {
            result.TotLoseDocCount += segmentInfoStatus.ToLoseDocCount;
            result.NumBadSegments++;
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
        return () =>
        {
            try
            {
                return callable();
            }
            catch (Exception e)
            {
                throw new CompletionException(nameof(Exception), e);
            }
        };
    }

    private Status.SegmentInfoStatus TestSegment(SegmentInfos sis, SegmentCommitInfo info, TextWriter infoStream)
    {
        Status.SegmentInfoStatus segInfoStat = new Status.SegmentInfoStatus();
        segInfoStat.Name = info.Info.Name;
        segInfoStat.MaxDoc = info.Info.MaxDoc;
        Version version = info.Info.Version;
        if (info.Info.MaxDoc <= 0)
        {
            throw new CheckIndexException("illegal number of documents: maxDoc=" + info.Info.MaxDoc);
        }

        int toLoseDocCount = info.Info.MaxDoc;
        SegmentReader reader = null;
        try
        {
            Msg(infoStream, "    version=" + (version == null ? "3.0" : version));
            Msg(infoStream, "    id=" + StringHelper.IdToString(info.Info.Id));
            Codec codec = info.Info.Codec;
            Msg(infoStream, "    codec=" + codec);
            segInfoStat.Codec = codec;
            Msg(infoStream, "    compound=" + info.Info.UseCompoundFile);
            segInfoStat.Compound = info.Info.UseCompoundFile;
            Msg(infoStream, "    numFiles=" + info.GetFiles().Count);
            Sort indexSort = info.Info.IndexSort;
            if (indexSort != null)
            {
                Msg(infoStream, "    sort=" + indexSort);
            }

            segInfoStat.NumFiles = info.GetFiles().Count;
            segInfoStat.SizeMB = info.SizeInBytes / (1024.0 * 1024.0);
            // nf#format is not thread-safe, and would generate random non-valid results in concurrent
            // setting
            lock (nf)
            {
                Msg(infoStream, "    size (MB)=" + nf.Format(segInfoStat.SizeMB));
            }

            IDictionary<string, string> diagnostics = info.Info.Diagnostics;
            segInfoStat.Diagnostics = diagnostics;
            if (diagnostics.Count > 0)
            {
                Msg(infoStream, "    diagnostics = " + JavaText.Format(diagnostics));
            }

            if (info.HasDeletions == false)
            {
                Msg(infoStream, "    no deletions");
                segInfoStat.HasDeletions = false;
            }
            else
            {
                Msg(infoStream, "    has deletions [delGen=" + info.DelGen + "]");
                segInfoStat.HasDeletions = true;
                segInfoStat.DeletionsGen = info.DelGen;
            }

            long startOpenReaderNS = JavaSystem.NanoTime();
            if (infoStream != null)
                infoStream.Print("    test: open reader.........");
            reader = new SegmentReader(info, sis.IndexCreatedVersionMajor, IOContext.Default);
            Msg(infoStream, String.Format(Locale.Root, "OK [took {0:F3} sec]", NsToSec(JavaSystem.NanoTime() - startOpenReaderNS)));
            segInfoStat.OpenReaderPassed = true;
            long startIntegrityNS = JavaSystem.NanoTime();
            if (infoStream != null)
                infoStream.Print("    test: check integrity.....");
            reader.CheckIntegrity();
            Msg(infoStream, String.Format(Locale.Root, "OK [took {0:F3} sec]", NsToSec(JavaSystem.NanoTime() - startIntegrityNS)));
            if (reader.MaxDoc != info.Info.MaxDoc)
            {
                throw new CheckIndexException("SegmentReader.maxDoc() " + reader.MaxDoc + " != SegmentInfo.maxDoc " + info.Info.MaxDoc);
            }

            int numDocs = reader.NumDocs;
            toLoseDocCount = numDocs;
            if (reader.HasDeletions)
            {
                if (numDocs != info.Info.MaxDoc - info.DelCount)
                {
                    throw new CheckIndexException("delete count mismatch: info=" + (info.Info.MaxDoc - info.DelCount) + " vs reader=" + numDocs);
                }

                if ((info.Info.MaxDoc - numDocs) > reader.MaxDoc)
                {
                    throw new CheckIndexException("too many deleted docs: maxDoc()=" + reader.MaxDoc + " vs del count=" + (info.Info.MaxDoc - numDocs));
                }

                if (info.Info.MaxDoc - numDocs != info.DelCount)
                {
                    throw new CheckIndexException("delete count mismatch: info=" + info.DelCount + " vs reader=" + (info.Info.MaxDoc - numDocs));
                }
            }
            else
            {
                if (info.DelCount != 0)
                {
                    throw new CheckIndexException("delete count mismatch: info=" + info.DelCount + " vs reader=" + (info.Info.MaxDoc - numDocs));
                }
            }

            if (level >= CheckIndexLevel.MinLevelForIntegrityChecks)
            {
                // Test Livedocs
                segInfoStat.LiveDocStatus = TestLiveDocs(reader, infoStream, failFast);
                // Test Fieldinfos
                segInfoStat.FieldInfoStatus = TestFieldInfos(reader, infoStream, failFast);
                // Test Field Norms
                segInfoStat.FieldNormStatus = TestFieldNorms(reader, infoStream, failFast);
                // Test the Term Index
                segInfoStat.TermIndexStatus = TestPostings(reader, infoStream, verbose, level, failFast);
                // Test Stored Fields
                segInfoStat.StoredFieldStatus = TestStoredFields(reader, infoStream, failFast);
                // Test Term Vectors
                segInfoStat.TermVectorStatus = TestTermVectors(reader, infoStream, verbose, level, failFast);
                // Test DocValues
                segInfoStat.DocValuesStatus = TestDocValues(reader, infoStream, failFast);
                // Test PointValues
                segInfoStat.PointsStatus = TestPoints(reader, infoStream, failFast);
                // Test FloatVectorValues and ByteVectorValues
                segInfoStat.VectorValuesStatus = TestVectors(reader, infoStream, failFast);
                // Test HNSW graph
                segInfoStat.HnswGraphsStatus = TestHnswGraphs(reader, infoStream, failFast);
                // Test Index Sort
                if (indexSort != null)
                {
                    segInfoStat.IndexSortStatus = TestSort(reader, indexSort, infoStream, failFast);
                }

                // Test Soft Deletes
                string softDeletesField = reader.FieldInfos.SoftDeletesField;
                if (softDeletesField != null)
                {
                    segInfoStat.SoftDeletesStatus = CheckSoftDeletes(softDeletesField, info, reader, infoStream, failFast);
                }

                // Rethrow the first exception we encountered
                //  This will cause stats for failed segments to be incremented properly
                // We won't be able to (easily) stop check running in another thread, so we may as well
                // wait for all of them to complete before we proceed, and that we don't throw
                // CheckIndexException
                // below while the segment part check may still print out messages
                if (segInfoStat.LiveDocStatus.Error != null)
                {
                    throw new CheckIndexException("Live docs test failed", segInfoStat.LiveDocStatus.Error);
                }
                else if (segInfoStat.FieldInfoStatus.Error != null)
                {
                    throw new CheckIndexException("Field Info test failed", segInfoStat.FieldInfoStatus.Error);
                }
                else if (segInfoStat.FieldNormStatus.Error != null)
                {
                    throw new CheckIndexException("Field Norm test failed", segInfoStat.FieldNormStatus.Error);
                }
                else if (segInfoStat.TermIndexStatus.Error != null)
                {
                    throw new CheckIndexException("Term Index test failed", segInfoStat.TermIndexStatus.Error);
                }
                else if (segInfoStat.StoredFieldStatus.Error != null)
                {
                    throw new CheckIndexException("Stored Field test failed", segInfoStat.StoredFieldStatus.Error);
                }
                else if (segInfoStat.TermVectorStatus.Error != null)
                {
                    throw new CheckIndexException("Term Vector test failed", segInfoStat.TermVectorStatus.Error);
                }
                else if (segInfoStat.DocValuesStatus.Error != null)
                {
                    throw new CheckIndexException("DocValues test failed", segInfoStat.DocValuesStatus.Error);
                }
                else if (segInfoStat.PointsStatus.Error != null)
                {
                    throw new CheckIndexException("Points test failed", segInfoStat.PointsStatus.Error);
                }
                else if (segInfoStat.VectorValuesStatus.Error != null)
                {
                    throw new CheckIndexException("Vectors test failed", segInfoStat.VectorValuesStatus.Error);
                }
                else if (segInfoStat.IndexSortStatus != null && segInfoStat.IndexSortStatus.Error != null)
                {
                    throw new CheckIndexException("Index Sort test failed", segInfoStat.IndexSortStatus.Error);
                }
                else if (segInfoStat.SoftDeletesStatus != null && segInfoStat.SoftDeletesStatus.Error != null)
                {
                    throw new CheckIndexException("Soft Deletes test failed", segInfoStat.SoftDeletesStatus.Error);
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

            segInfoStat.Error = t;
            segInfoStat.ToLoseDocCount = toLoseDocCount;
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
        long startNS = JavaSystem.NanoTime();
        Status.IndexSortStatus status = new Status.IndexSortStatus();
        if (sort != null)
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: index sort..........");
            }

            SortField[] fields = sort.GetSort();
            int[] reverseMul = new int[fields.Length];
            ILeafFieldComparator[] comparators = new ILeafFieldComparator[fields.Length];
            LeafReaderContext readerContext = new LeafReaderContext(reader);
            for (int i = 0; i < fields.Length; i++)
            {
                reverseMul[i] = fields[i].Reverse ? -1 : 1;
                comparators[i] = fields[i].GetComparator(1, Pruning.None).GetLeafComparator(readerContext);
            }

            try
            {
                LeafMetaData metaData = reader.MetaData;
                FieldInfos fieldInfos = reader.FieldInfos;
                if (metaData.HasBlocks && fieldInfos.ParentField == null && metaData.CreatedVersionMajor >= Version.Lucene10_0_0.Major)
                {
                    throw new InvalidOperationException("parent field is not set but the index has document blocks and was created with version: " + metaData.CreatedVersionMajor);
                }

                DocIdSetIterator iter;
                if (metaData.HasBlocks && fieldInfos.ParentField != null)
                {
                    iter = reader.GetNumericDocValues(fieldInfos.ParentField);
                }
                else
                {
                    iter = DocIdSetIterator.All(reader.MaxDoc);
                }

                int prevDoc = iter.NextDoc();
                int nextDoc;
                while ((nextDoc = iter.NextDoc()) != NoMoreDocs)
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
                        throw new CheckIndexException("segment has indexSort=" + sort + " but docID=" + prevDoc + " sorts after docID=" + nextDoc);
                    }

                    prevDoc = nextDoc;
                }

                Msg(infoStream, String.Format(Locale.Root, "OK [took {0:F3} sec]", NsToSec(JavaSystem.NanoTime() - startNS)));
            }
            catch (Exception e)
            {
                if (failFast)
                {
                    throw IOUtils.RethrowAlways(e);
                }

                Msg(infoStream, "ERROR [" + e.Message + "]");
                status.Error = e;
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
        long startNS = JavaSystem.NanoTime();
        Status.LiveDocStatus status = new Status.LiveDocStatus();
        try
        {
            if (infoStream != null)
                infoStream.Print("    test: check live docs.....");
            int numDocs = reader.NumDocs;
            if (reader.HasDeletions)
            {
                IBits liveDocs = reader.LiveDocs;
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

                status.NumDeleted = reader.NumDeletedDocs;
                Msg(infoStream, String.Format(Locale.Root, "OK [{0} deleted docs] [took {1:F3} sec]", status.NumDeleted, NsToSec(JavaSystem.NanoTime() - startNS)));
            }
            else
            {
                IBits liveDocs = reader.LiveDocs;
                if (liveDocs != null)
                {
                    // it's ok for it to be non-null here, as long as none are set right?
                    for (int j = 0; j < liveDocs.Length; j++)
                    {
                        if (liveDocs[j] == false)
                        {
                            throw new CheckIndexException("liveDocs mismatch: info says no deletions but doc " + j + " is deleted.");
                        }
                    }
                }

                Msg(infoStream, String.Format(Locale.Root, "OK [took {0:F3} sec]", NsToSec(JavaSystem.NanoTime() - startNS)));
            }
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// <para>
    /// Returns the cardinality of the given <c>Bits</c>.
    /// </para>
    /// <para>
    /// This method processes bits in batches of 1024 using <c>Bits.ApplyMask</c> and <c>FixedBitSet.Cardinality</c>, which is faster than checking bits one by one.
    /// </para>
    /// </summary>
    internal static int BitsCardinality(IBits bits)
    {
        int cardinality = 0;
        FixedBitSet copy = new FixedBitSet(1024);
        for (int offset = 0; offset < bits.Length; offset += copy.Length)
        {
            int numBitsToCopy = Math.Min(bits.Length - offset, copy.Length);
            copy.Set(0, copy.Length);
            if (numBitsToCopy < copy.Length)
            {
                // Clear ghost bits
                copy.Clear(numBitsToCopy, copy.Length);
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
        long startNS = JavaSystem.NanoTime();
        Status.FieldInfoStatus status = new Status.FieldInfoStatus();
        try
        {
            // Test Field Infos
            if (infoStream != null)
            {
                infoStream.Print("    test: field infos.........");
            }

            FieldInfos fieldInfos = reader.FieldInfos;
            foreach (FieldInfo f in fieldInfos)
            {
                f.CheckConsistency();
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} fields] [took {1:F3} sec]", fieldInfos.Count, NsToSec(JavaSystem.NanoTime() - startNS)));
            status.TotFields = fieldInfos.Count();
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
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
        long startNS = JavaSystem.NanoTime();
        Status.FieldNormStatus status = new Status.FieldNormStatus();
        try
        {
            // Test Field Norms
            if (infoStream != null)
            {
                infoStream.Print("    test: field norms.........");
            }

            NormsProducer normsReader = reader.NormsReader;
            if (normsReader != null)
            {
                normsReader = normsReader.GetMergeInstance();
            }

            foreach (FieldInfo info in reader.FieldInfos)
            {
                if (info.HasNorms)
                {
                    CheckNumericDocValues(info.Name, normsReader.GetNorms(info), normsReader.GetNorms(info));
                    CheckBulkFetchNumericDocValues(info.Name, normsReader.GetNorms(info), normsReader.GetNorms(info), reader.MaxDoc);
                    ++status.TotFields;
                }
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} fields] [took {1:F3} sec]", status.TotFields, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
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
    private static Status.TermIndexStatus CheckFields(Fields fields, IBits liveDocs, int maxDoc, FieldInfos fieldInfos, NormsProducer normsProducer, bool doPrint, bool isVectors, TextWriter infoStream, bool verbose, int level)
    {
        // TODO: we should probably return our own stats thing...?!
        long startNS;
        if (doPrint)
        {
            startNS = JavaSystem.NanoTime();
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
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(field);
            if (fieldInfo == null)
            {
                throw new CheckIndexException("fieldsEnum inconsistent with fieldInfos, no fieldInfos for: " + field);
            }

            if (fieldInfo.IndexOptions == IndexOptions.None)
            {
                throw new CheckIndexException("fieldsEnum inconsistent with fieldInfos, isIndexed == false for: " + field);
            }

            // TODO: really the codec should not return a field
            // from FieldsEnum if it has no Terms... but we do
            // this today:
            // assert fields.terms(field) != null;
            computedFieldCount++;
            Terms terms = fields.GetTerms(field);
            if (terms == null)
            {
                continue;
            }

            if (terms.DocCount > maxDoc)
            {
                throw new CheckIndexException("docCount > maxDoc for field: " + field + ", docCount=" + terms.DocCount + ", maxDoc=" + maxDoc);
            }

            bool hasFreqs = terms.HasFreqs;
            bool hasPositions = terms.HasPositions;
            bool hasPayloads = terms.HasPayloads;
            bool hasOffsets = terms.HasOffsets;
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
                BytesRef bb = terms.Min;
                if (bb != null)
                {
                    if (Asserts.Enabled && !bb.IsValid())
                        throw new InvalidOperationException("bb.IsValid()");
                    minTerm = BytesRef.DeepCopyOf(bb);
                }
                else
                {
                    minTerm = null;
                }

                bb = terms.Max;
                if (bb != null)
                {
                    if (Asserts.Enabled && !bb.IsValid())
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
            bool expectedHasFreqs = (isVectors || fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs));
            if (hasFreqs != expectedHasFreqs)
            {
                throw new CheckIndexException("field \"" + field + "\" should have hasFreqs=" + JavaText.Format(expectedHasFreqs) + " but got " + JavaText.Format(hasFreqs));
            }

            if (isVectors == false)
            {
                bool expectedHasPositions = fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
                if (hasPositions != expectedHasPositions)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasPositions=" + JavaText.Format(expectedHasPositions) + " but got " + JavaText.Format(hasPositions));
                }

                bool expectedHasPayloads = fieldInfo.HasPayloads;
                if (hasPayloads != expectedHasPayloads)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasPayloads=" + JavaText.Format(expectedHasPayloads) + " but got " + JavaText.Format(hasPayloads));
                }

                bool expectedHasOffsets = fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
                if (hasOffsets != expectedHasOffsets)
                {
                    throw new CheckIndexException("field \"" + field + "\" should have hasOffsets=" + JavaText.Format(expectedHasOffsets) + " but got " + JavaText.Format(hasOffsets));
                }
            }

            TermsEnum termsEnum = terms.GetIterator();
            bool hasOrd = true;
            long termCountStart = status.DelTermCount + status.TermCount;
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

                if (Asserts.Enabled && !term.IsValid())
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

                int docFreq = termsEnum.DocFreq;
                if (docFreq <= 0)
                {
                    throw new CheckIndexException("docfreq: " + docFreq + " is out of bounds");
                }

                sumDocFreq += docFreq;
                postings = termsEnum.GetPostings(postings, PostingsEnum.All);
                bulkPostings = termsEnum.GetPostings(bulkPostings, PostingsEnum.All);
                bulkPostings.NextDoc();
                DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
                int bufferIndex = 0;
                if (hasFreqs == false)
                {
                    if (termsEnum.TotalTermFreq != termsEnum.DocFreq)
                    {
                        throw new CheckIndexException("field \"" + field + "\" hasFreqs is false, but TermsEnum.totalTermFreq()=" + termsEnum.TotalTermFreq + " (should be " + termsEnum.DocFreq + ")");
                    }
                }

                if (hasOrd)
                {
                    long ord = -1;
                    try
                    {
                        ord = termsEnum.Ord;
                    }
                    catch (NotSupportedException)
                    {
                        hasOrd = false;
                    }

                    if (hasOrd)
                    {
                        long ordExpected = status.DelTermCount + status.TermCount - termCountStart;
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
                    if (doc == DocIdSetIterator.NoMoreDocs)
                    {
                        break;
                    }

                    visitedDocs.Set(doc);
                    int freq = postings.Freq;
                    if (freq <= 0)
                    {
                        throw new CheckIndexException("term " + term + ": doc " + doc + ": freq " + freq + " is out of bounds");
                    }

                    if (bufferIndex == buffer.Size)
                    {
                        bulkPostings.NextPostings((int)Math.Min(int.MaxValue, bulkPostings.DocID + 64L), buffer);
                        bufferIndex = 0;
                    }

                    if (bufferIndex >= buffer.Size)
                    {
                        throw new CheckIndexException("Doc " + doc + " not found by PostingsEnum#nextPostings");
                    }

                    if (doc != buffer.Docs[bufferIndex])
                    {
                        throw new CheckIndexException("PostingsEnum#nextPostings returns " + buffer.Docs[bufferIndex] + " as next doc while PostingsEnum#nextDoc returns " + doc);
                    }

                    if (freq != buffer.Features[bufferIndex])
                    {
                        throw new CheckIndexException("PostingsEnum#nextPostings returns " + buffer.Features[bufferIndex] + " as term freq while PostingsEnum#freq returns " + freq);
                    }

                    bufferIndex++;
                    if (hasFreqs == false)
                    {
                        // When a field didn't index freq, it must
                        // consistently "lie" and pretend that freq was
                        // 1:
                        if (postings.Freq != 1)
                        {
                            throw new CheckIndexException("term " + term + ": doc " + doc + ": freq " + freq + " != 1 when Terms.hasFreqs() is false");
                        }
                    }

                    totalTermFreq += freq;
                    if (liveDocs == null || liveDocs[doc])
                    {
                        hasNonDeletedDocs = true;
                        status.TotFreq++;
                        if (freq >= 0)
                        {
                            status.TotPos += freq;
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

                            if (pos > IndexWriter.MaxPosition)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " > IndexWriter.MAX_POSITION=" + IndexWriter.MaxPosition);
                            }

                            if (pos < lastPos)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " < lastPos " + lastPos);
                            }

                            lastPos = pos;
                            BytesRef payload = postings.GetPayload();
                            if (payload != null)
                            {
                                if (Asserts.Enabled && !payload.IsValid())
                                    throw new InvalidOperationException("payload.IsValid()");
                            }

                            if (payload != null && payload.Length < 1)
                            {
                                throw new CheckIndexException("term " + term + ": doc " + doc + ": pos " + pos + " payload length is out of bounds " + payload.Length);
                            }

                            if (hasOffsets)
                            {
                                int startOffset = postings.StartOffset;
                                int endOffset = postings.EndOffset;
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
                    status.TermCount++;
                }
                else
                {
                    status.DelTermCount++;
                }

                long totalTermFreq2 = termsEnum.TotalTermFreq;
                if (docCount != docFreq)
                {
                    throw new CheckIndexException("term " + term + " docFreq=" + docFreq + " != tot docs w/o deletions " + docCount);
                }

                if (docFreq > terms.DocCount)
                {
                    throw new CheckIndexException("term " + term + " docFreq=" + docFreq + " > docCount=" + terms.DocCount);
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
                        int skipDocID = (int)(((idx + 1) * (long)maxDoc) / 8);
                        postings = termsEnum.GetPostings(postings, PostingsEnum.All);
                        int docID = postings.Advance(skipDocID);
                        if (docID == DocIdSetIterator.NoMoreDocs)
                        {
                            break;
                        }
                        else
                        {
                            if (docID < skipDocID)
                            {
                                throw new CheckIndexException("term " + term + ": advance(docID=" + skipDocID + ") returned docID=" + docID);
                            }

                            int freq = postings.Freq;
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
                                    int startOffset = postings.StartOffset;
                                    int endOffset = postings.EndOffset;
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
                            if (nextDocID == DocIdSetIterator.NoMoreDocs)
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
                        int skipDocID = (int)(((idx + 1) * (long)maxDoc) / 8);
                        postings = termsEnum.GetPostings(postings, PostingsEnum.None);
                        int docID = postings.Advance(skipDocID);
                        if (docID == DocIdSetIterator.NoMoreDocs)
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
                            if (nextDocID == DocIdSetIterator.NoMoreDocs)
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
                if (level >= CheckIndexLevel.MinLevelForSlowChecks || docFreq > 1024 || (status.TermCount + status.DelTermCount) % 1024 == 0)
                {
                    postings = termsEnum.GetPostings(postings, PostingsEnum.None);
                    CheckDocIDRuns(postings);
                    if (hasFreqs)
                    {
                        postings = termsEnum.GetPostings(postings, PostingsEnum.Freqs);
                        CheckDocIDRuns(postings);
                    }

                    if (hasPositions)
                    {
                        postings = termsEnum.GetPostings(postings, PostingsEnum.Positions);
                        CheckDocIDRuns(postings);
                    }

                    // First check max scores and block uptos
                    // But only if slow checks are enabled since we visit all docs
                    if (level >= CheckIndexLevel.MinLevelForSlowChecks)
                    {
                        int maxDocId = -1;
                        int maxImpFreq = 0;
                        ImpactsEnum termimpactsEnum = termsEnum.GetImpacts(PostingsEnum.Freqs);
                        postings = termsEnum.GetPostings(postings, PostingsEnum.Freqs);
                        for (int doc = termimpactsEnum.NextDoc(); ; doc = termimpactsEnum.NextDoc())
                        {
                            if (postings.NextDoc() != doc)
                            {
                                throw new CheckIndexException("Wrong next doc: " + doc + ", expected " + postings.DocID);
                            }

                            if (doc == DocIdSetIterator.NoMoreDocs)
                            {
                                break;
                            }

                            if (postings.Freq != termimpactsEnum.Freq)
                            {
                                throw new CheckIndexException("Wrong freq, expected " + postings.Freq + ", but got " + termimpactsEnum.Freq);
                            }

                            if (doc > maxDocId)
                            {
                                termimpactsEnum.AdvanceShallow(doc);
                                Impacts impacts = termimpactsEnum.GetImpacts();
                                CheckImpacts(impacts, doc);
                                maxDocId = impacts.GetDocIdUpTo(0);
                                FreqAndNormBuffer impacts0 = impacts.GetImpacts(0);
                                maxImpFreq = impacts0.Freqs[impacts0.Size - 1];
                            }

                            if (termimpactsEnum.Freq > maxImpFreq)
                            {
                                throw new CheckIndexException("freq " + termimpactsEnum.Freq + " is greater than the max freq according to impacts " + maxImpFreq);
                            }
                        }
                    }
                    {
                        // Now check advancing
                        ImpactsEnum impactsEnum = termsEnum.GetImpacts(PostingsEnum.Freqs);
                        postings = termsEnum.GetPostings(postings, PostingsEnum.Freqs);
                        int max = -1;
                        int maxFreq = 0;
                        while (true)
                        {
                            int doc = impactsEnum.DocID;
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
                                int delta = Math.Min(1 + ((31 * field.GetHashCode() + doc) & 0x1ff), DocIdSetIterator.NoMoreDocs - doc);
                                target = impactsEnum.DocID + delta;
                            }

                            if (target > max && target % 2 == 1)
                            {
                                int delta = Math.Min((31 * field.GetHashCode() + target) & 0x1ff, DocIdSetIterator.NoMoreDocs - target);
                                max = target + delta;
                                impactsEnum.AdvanceShallow(target);
                                Impacts impacts = impactsEnum.GetImpacts();
                                CheckImpacts(impacts, doc);
                                maxFreq = int.MaxValue;
                                for (int impactsLevel = 0; impactsLevel < impacts.NumLevels; ++impactsLevel)
                                {
                                    if (impacts.GetDocIdUpTo(impactsLevel) >= max)
                                    {
                                        FreqAndNormBuffer perLevelImpacts = impacts.GetImpacts(impactsLevel);
                                        maxFreq = perLevelImpacts.Freqs[perLevelImpacts.Size - 1];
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
                                throw new CheckIndexException("Impacts do not advance to the same document as postings for target " + target + ", postings: " + postings.DocID + ", impacts: " + doc);
                            }

                            if (doc == DocIdSetIterator.NoMoreDocs)
                            {
                                break;
                            }

                            if (postings.Freq != impactsEnum.Freq)
                            {
                                throw new CheckIndexException("Wrong freq, expected " + postings.Freq + ", but got " + impactsEnum.Freq);
                            }

                            if (doc >= max)
                            {
                                int delta = Math.Min(31 * field.GetHashCode() + target & 0x1ff, DocIdSetIterator.NoMoreDocs - doc);
                                max = doc + delta;
                                impactsEnum.AdvanceShallow(doc);
                                Impacts impacts = impactsEnum.GetImpacts();
                                CheckImpacts(impacts, doc);
                                maxFreq = int.MaxValue;
                                for (int impactsLevel = 0; impactsLevel < impacts.NumLevels; ++impactsLevel)
                                {
                                    if (impacts.GetDocIdUpTo(impactsLevel) >= max)
                                    {
                                        FreqAndNormBuffer perLevelImpacts = impacts.GetImpacts(impactsLevel);
                                        maxFreq = perLevelImpacts.Freqs[perLevelImpacts.Size - 1];
                                        break;
                                    }
                                }
                            }

                            if (impactsEnum.Freq > maxFreq)
                            {
                                throw new CheckIndexException("Term frequency " + impactsEnum.Freq + " is greater than the max freq according to impacts " + maxFreq);
                            }
                        }
                    }
                }
            }

            if (minTerm != null && status.TermCount + status.DelTermCount == 0)
            {
                throw new CheckIndexException("field=\"" + field + "\": minTerm is non-null yet we saw no terms: " + minTerm);
            }

            Terms fieldTerms = fields.GetTerms(field);
            if (fieldTerms == null)
            {
            }
            else
            {
                long fieldTermCount = (status.DelTermCount + status.TermCount) - termCountStart;
                object stats = fieldTerms.GetStats();
                if (Asserts.Enabled && !(stats != null))
                    throw new InvalidOperationException("stats!=null");
                if (status.BlockTreeStats == null)
                {
                    status.BlockTreeStats = new Dictionary<string, object>();
                }

                status.BlockTreeStats.Put(field, stats);
                long actualSumDocFreq = fields.GetTerms(field).SumDocFreq;
                if (sumDocFreq != actualSumDocFreq)
                {
                    throw new CheckIndexException("sumDocFreq for field " + field + "=" + actualSumDocFreq + " != recomputed sumDocFreq=" + sumDocFreq);
                }

                long actualSumTotalTermFreq = fields.GetTerms(field).SumTotalTermFreq;
                if (sumTotalTermFreq != actualSumTotalTermFreq)
                {
                    throw new CheckIndexException("sumTotalTermFreq for field " + field + "=" + actualSumTotalTermFreq + " != recomputed sumTotalTermFreq=" + sumTotalTermFreq);
                }

                if (hasFreqs == false && sumTotalTermFreq != sumDocFreq)
                {
                    throw new CheckIndexException("sumTotalTermFreq for field " + field + " should be " + sumDocFreq + ", got sumTotalTermFreq=" + sumTotalTermFreq);
                }

                int v = fieldTerms.DocCount;
                if (visitedDocs.Cardinality() != v)
                {
                    throw new CheckIndexException("docCount for field " + field + "=" + v + " != recomputed docCount=" + visitedDocs.Cardinality());
                }

                if (fieldInfo.HasNorms && isVectors == false)
                {
                    NumericDocValues norms = normsProducer.GetNorms(fieldInfo);
                    // count of valid norm values found for the field
                    int actualCount = 0;
                    // Cross-check terms with norms
                    for (int doc = norms.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = norms.NextDoc())
                    {
                        if (liveDocs != null && liveDocs[doc] == false)
                        {
                            // Norms may only be out of sync with terms on deleted documents.
                            // This happens when a document fails indexing and in that case it
                            // should be immediately marked as deleted by the IndexWriter.
                            continue;
                        }

                        long norm = norms.LongValue;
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
                    for (int doc = visitedDocs.NextSetBit(0); doc != DocIdSetIterator.NoMoreDocs; doc = doc + 1 >= visitedDocs.Length ? DocIdSetIterator.NoMoreDocs : visitedDocs.NextSetBit(doc + 1))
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
                    if (termsEnum.SeekCeil(lastTerm.Get()) != TermsEnum.SeekStatus.Found)
                    {
                        throw new CheckIndexException("seek to last term " + lastTerm.Get() + " failed");
                    }

                    if (termsEnum.Term.Equals(lastTerm.Get()) == false)
                    {
                        throw new CheckIndexException("seek to last term " + lastTerm.Get() + " returned FOUND but seeked to the wrong term " + termsEnum.Term);
                    }

                    int expectedDocFreq = termsEnum.DocFreq;
                    PostingsEnum d = termsEnum.GetPostings(null, PostingsEnum.None);
                    int docFreq = 0;
                    while (d.NextDoc() != DocIdSetIterator.NoMoreDocs)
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
                    termCount = fields.GetTerms(field).Count;
                    if (termCount != -1 && termCount != fieldTermCount)
                    {
                        throw new CheckIndexException("termCount mismatch " + termCount + " vs " + fieldTermCount);
                    }
                }

                // Test seeking by ord
                if (hasOrd && status.TermCount - termCountStart > 0)
                {
                    int seekCount = (int)Math.Min(10000L, termCount);
                    if (seekCount > 0)
                    {
                        BytesRef[] seekTerms = new BytesRef[seekCount];
                        // Seek by ord
                        for (int i = seekCount - 1; i >= 0; i--)
                        {
                            long ord = i * (termCount / seekCount);
                            termsEnum.SeekExact(ord);
                            long actualOrd = termsEnum.Ord;
                            if (actualOrd != ord)
                            {
                                throw new CheckIndexException("seek to ord " + ord + " returned ord " + actualOrd);
                            }

                            seekTerms[i] = BytesRef.DeepCopyOf(termsEnum.Term);
                        }

                        // Seek by term
                        for (int i = seekCount - 1; i >= 0; i--)
                        {
                            if (termsEnum.SeekCeil(seekTerms[i]) != TermsEnum.SeekStatus.Found)
                            {
                                throw new CheckIndexException("seek to existing term " + seekTerms[i] + " failed");
                            }

                            if (termsEnum.Term.Equals(seekTerms[i]) == false)
                            {
                                throw new CheckIndexException("seek to existing term " + seekTerms[i] + " returned FOUND but seeked to the wrong term " + termsEnum.Term);
                            }

                            postings = termsEnum.GetPostings(postings, PostingsEnum.None);
                            if (postings == null)
                            {
                                throw new CheckIndexException("null DocsEnum from to existing term " + seekTerms[i]);
                            }
                        }
                    }
                }

                // Test Terms#intersect
                // An automaton that should match a good number of terms
                Automaton automaton = Operations.Concatenate(Arrays.AsList(Automata.MakeAnyBinary(), Automata.MakeCharRange('a', 'e'), Automata.MakeAnyBinary()));
                BytesRef startTerm = null;
                CheckTermsIntersect(terms, automaton, startTerm);
                startTerm = new BytesRef();
                CheckTermsIntersect(terms, automaton, startTerm);
                automaton = Automata.MakeNonEmptyBinary();
                startTerm = new BytesRef(new byte[] { (byte)'l' });
                CheckTermsIntersect(terms, automaton, startTerm);
                // a term that likely compares greater than every other term in the dictionary
                startTerm = new BytesRef(new byte[] { (byte)0xFF, (byte)0xFF, (byte)0xFF, (byte)0xFF });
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
            Msg(infoStream, String.Format(Locale.Root, "OK [{0} terms; {1} terms/docs pairs; {2} tokens] [took {3:F3} sec]", status.TermCount, status.TotFreq, status.TotPos, NsToSec(JavaSystem.NanoTime() - startNS)));
        }

        if (verbose && status.BlockTreeStats != null && infoStream != null && status.TermCount > 0)
        {
            foreach (KeyValuePair<string, object> ent in status.BlockTreeStats.GetEntrySet())
            {
                infoStream.Println("      field \"" + ent.GetKey() + "\":");
                infoStream.Println("      " + ent.GetValue().ToString().Replace("\n", "\n      "));
            }
        }

        return status;
    }

    private static void CheckTermsIntersect(Terms terms, Automaton automaton, BytesRef startTerm)
    {
        TermsEnum allTerms = terms.GetIterator();
        automaton = Operations.Determinize(automaton, Operations.DefaultDeterminizeWorkLimit);
        CompiledAutomaton compiledAutomaton = new CompiledAutomaton(automaton, false, true, true);
        ByteRunAutomaton runAutomaton = new ByteRunAutomaton(automaton, true);
        TermsEnum filteredTerms = terms.Intersect(compiledAutomaton, startTerm);
        BytesRef term;
        if (startTerm != null)
        {
            switch (allTerms.SeekCeil(startTerm))
            {
                case TermsEnum.SeekStatus.Found:
                    term = allTerms.Next();
                    break;
                case TermsEnum.SeekStatus.NotFound:
                    term = allTerms.Term;
                    break;
                case TermsEnum.SeekStatus.End:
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
            if (((IByteRunnable)runAutomaton).Run(term.Bytes, term.Offset, term.Length))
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
        for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iterator.NextDoc())
        {
            if (prevDoc + 1 < runEnd && doc != prevDoc + 1)
            {
                throw new CheckIndexException("Run end is " + runEnd + " but next doc after " + prevDoc + " is " + doc);
            }

            int newRunEnd = iterator.DocIDRunEnd;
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
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal static void CheckImpacts(Impacts impacts, int lastTarget)
    {
        int numLevels = impacts.NumLevels;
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
            if (perLevelImpacts.Size <= 0)
            {
                throw new CheckIndexException("Got empty list of impacts on level " + impactsLevel);
            }

            int firstFreq = perLevelImpacts.Freqs[0];
            long firstNorm = perLevelImpacts.Norms[0];
            if (perLevelImpacts.Freqs[0] < 1)
            {
                throw new CheckIndexException("First impact had a freq <= 0: " + firstFreq);
            }

            if (perLevelImpacts.Norms[0] == 0)
            {
                throw new CheckIndexException("First impact had a norm == 0: " + firstNorm);
            }

            // Impacts must be in increasing order of norm AND freq
            int prevFreq = firstFreq;
            long prevNorm = firstNorm;
            for (int i = 1; i < perLevelImpacts.Size; ++i)
            {
                int freq = perLevelImpacts.Freqs[i];
                long norm = perLevelImpacts.Norms[i];
                if (freq <= prevFreq || LongUtils.CompareUnsigned(norm, prevNorm) <= 0)
                {
                    throw new CheckIndexException("Impacts are not ordered or contain dups, got (" + prevFreq + "," + prevNorm + ") then (" + freq + "," + norm + ")");
                }
            }

            if (impactsLevel > 0)
            {
                // Make sure that impacts at level N trigger better scores than an impactsLevel N-1
                int size = perLevelImpacts.Size;
                int[] freqs = ArrayUtil.CopyOfSubArray(perLevelImpacts.Freqs, 0, size);
                long[] norms = ArrayUtil.CopyOfSubArray(perLevelImpacts.Norms, 0, size);
                perLevelImpacts = impacts.GetImpacts(impactsLevel - 1);
                int prevSize = perLevelImpacts.Size;
                int[] prevFreqs = ArrayUtil.CopyOfSubArray(perLevelImpacts.Freqs, 0, prevSize);
                long[] prevNorms = ArrayUtil.CopyOfSubArray(perLevelImpacts.Norms, 0, prevSize);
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
                        throw new CheckIndexException("Found impact (" + prevFreq + "," + prevNorm + ")" + " on level " + (impactsLevel - 1) + " but no impact on level " + impactsLevel + " triggers a better score: freqs=" + Arrays.ToString(freqs) + " norms=" + Arrays.ToString(norms));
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
        return TestPostings(reader, infoStream, false, CheckIndexLevel.MinLevelForSlowChecks, false);
    }

    /// <summary>
    /// Test the term index.
    /// </summary>
    public static Status.TermIndexStatus TestPostings(CodecReader reader, TextWriter infoStream, bool verbose, int level, bool failFast)
    {
        // TODO: we should go and verify term vectors match, if the Level is high enough to
        // include slow checks
        Status.TermIndexStatus status;
        int maxDoc = reader.MaxDoc;
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: terms, freq, prox...");
            }

            FieldsProducer fields = reader.PostingsReader;
            if (fields != null)
            {
                fields = fields.GetMergeInstance();
            }
            else
            {
                return new Status.TermIndexStatus();
            }

            FieldInfos fieldInfos = reader.FieldInfos;
            NormsProducer normsProducer = reader.NormsReader;
            if (normsProducer != null)
            {
                normsProducer = normsProducer.GetMergeInstance();
            }

            status = CheckFields(fields, reader.LiveDocs, maxDoc, fieldInfos, normsProducer, true, false, infoStream, verbose, level);
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status = new Status.TermIndexStatus();
            status.Error = e;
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

        long startNS = JavaSystem.NanoTime();
        FieldInfos fieldInfos = reader.FieldInfos;
        Status.PointsStatus status = new Status.PointsStatus();
        try
        {
            if (fieldInfos.HasPointValues)
            {
                PointsReader pointsReader = reader.PointsReader;
                if (pointsReader == null)
                {
                    throw new CheckIndexException("there are fields with points, but reader.getPointsReader() is null");
                }

                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.PointDimensionCount > 0)
                    {
                        PointValues values = pointsReader.GetValues(fieldInfo.Name);
                        if (values == null)
                        {
                            continue;
                        }

                        status.TotalValueFields++;
                        long size = values.Count;
                        int docCount = values.DocCount;
                        long crossCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CellCrossesQuery));
                        if (crossCost < size / 2)
                        {
                            throw new CheckIndexException("estimatePointCount should return >= size/2 when all cells match");
                        }

                        long insideCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CellInsideQuery));
                        if (insideCost < size)
                        {
                            throw new CheckIndexException("estimatePointCount should return >= size when all cells fully match");
                        }

                        long outsideCost = values.EstimatePointCount(new ConstantRelationIntersectVisitor(Relation.CellOutsideQuery));
                        if (outsideCost != 0)
                        {
                            throw new CheckIndexException("estimatePointCount should return 0 when no cells match");
                        }

                        VerifyPointsVisitor visitor = new VerifyPointsVisitor(fieldInfo.Name, reader.MaxDoc, values);
                        values.Intersect(visitor);
                        if (visitor.PointCountSeen != size)
                        {
                            throw new CheckIndexException("point values for field \"" + fieldInfo.Name + "\" claims to have size=" + size + " points, but in fact has " + visitor.PointCountSeen);
                        }

                        if (visitor.DocCountSeen != docCount)
                        {
                            throw new CheckIndexException("point values for field \"" + fieldInfo.Name + "\" claims to have docCount=" + docCount + " but in fact has " + visitor.DocCountSeen);
                        }

                        status.TotalValuePoints += visitor.PointCountSeen;
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} fields, {1} points] [took {2:F3} sec]", status.TotalValueFields, status.TotalValuePoints, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.Error = e;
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

        long startNS = JavaSystem.NanoTime();
        FieldInfos fieldInfos = reader.FieldInfos;
        Status.VectorValuesStatus status = new Status.VectorValuesStatus();
        try
        {
            if (fieldInfos.HasVectorValues)
            {
                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.HasVectorValues)
                    {
                        int dimension = fieldInfo.VectorDimension;
                        if (dimension <= 0)
                        {
                            throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has vector values but dimension is " + dimension);
                        }

                        if (reader.GetFloatVectorValues(fieldInfo.Name) == null && reader.GetByteVectorValues(fieldInfo.Name) == null)
                        {
                            continue;
                        }

                        status.TotalKnnVectorFields++;
                        switch (fieldInfo.VectorEncoding)
                        {
                            case VectorEncoding.Byte:
                                CheckByteVectorValues(Objects.RequireNonNull(reader.GetByteVectorValues(fieldInfo.Name)), fieldInfo, status, reader);
                                break;
                            case VectorEncoding.Float16:
                                CheckFloat16VectorValues(Objects.RequireNonNull(reader.GetFloat16VectorValues(fieldInfo.Name)), fieldInfo, status, reader);
                                break;
                            case VectorEncoding.Float32:
                                CheckFloatVectorValues(Objects.RequireNonNull(reader.GetFloatVectorValues(fieldInfo.Name)), fieldInfo, status, reader);
                                break;
                            default:
                                throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has unexpected vector encoding: " + fieldInfo.VectorEncoding.Name());
                        }
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} fields, {1} vectors] [took {2:F3} sec]", status.TotalKnnVectorFields, status.TotalVectorValues, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.Error = e;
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
    public static Status.HnswGraphsStatus TestHnswGraphs(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        if (infoStream != null)
        {
            infoStream.Print("    test: hnsw graphs.........");
        }

        long startNS = JavaSystem.NanoTime();
        Status.HnswGraphsStatus status = new Status.HnswGraphsStatus();
        KnnVectorsReader vectorsReader = reader.VectorReader;
        FieldInfos fieldInfos = reader.FieldInfos;
        try
        {
            if (fieldInfos.HasVectorValues)
            {
                foreach (FieldInfo fieldInfo in fieldInfos)
                {
                    if (fieldInfo.HasVectorValues)
                    {
                        KnnVectorsReader fieldReader = vectorsReader.UnwrapReaderForField(fieldInfo.Name);
                        if (fieldReader is IHnswGraphProvider graphProvider)
                        {
                            HnswGraph hnswGraph = graphProvider.GetGraph(fieldInfo.Name);
                            TestHnswGraph(hnswGraph, fieldInfo.Name, status);
                        }
                    }
                }
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} fields] [took {1:F3} sec]", status.HnswGraphsStatusByField.Count, NsToSec(JavaSystem.NanoTime() - startNS)));
            PrintHnswInfo(infoStream, status.HnswGraphsStatusByField);
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR: " + e);
            status.Error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static void PrintHnswInfo(TextWriter infoStream, Dictionary<string, CheckIndex.Status.HnswGraphStatus> fieldsStatus)
    {
        foreach (KeyValuePair<string, CheckIndex.Status.HnswGraphStatus> entry in fieldsStatus.GetEntrySet())
        {
            string fieldName = entry.GetKey();
            CheckIndex.Status.HnswGraphStatus status = entry.GetValue();
            Msg(infoStream, "      hnsw field name: " + fieldName);
            int numLevels = Math.Min(status.NumNodesAtLevel.Count, status.ConnectednessAtLevel.Count);
            for (int level = numLevels - 1; level >= 0; level--)
            {
                int? numNodes = status.NumNodesAtLevel[level];
                string connectedness = status.ConnectednessAtLevel[level];
                Msg(infoStream, String.Format(Locale.Root, "        level {0}: {1} nodes, {2} connected", level, numNodes, connectedness));
            }
        }
    }

    private static void TestHnswGraph(HnswGraph hnswGraph, string fieldName, Status.HnswGraphsStatus status)
    {
        if (hnswGraph != null)
        {
            status.HnswGraphsStatusByField.Put(fieldName, new Status.HnswGraphStatus());
            int numLevels = hnswGraph.NumLevels;
            status.HnswGraphsStatusByField[fieldName].NumNodesAtLevel = new List<int?>(Collections.NCopies<int?>(numLevels, null));
            status.HnswGraphsStatusByField[fieldName].ConnectednessAtLevel = new List<string>(Collections.NCopies<string>(numLevels, null));
            // Perform checks on each level of the HNSW graph
            for (int level = numLevels - 1; level >= 0; level--)
            {
                // Collect BitSet of all nodes on this level
                BitSet nodesOnThisLevel = new FixedBitSet(hnswGraph.Count);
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
                    if (node < 0 || node > hnswGraph.Count - 1)
                    {
                        throw new CheckIndexException("Field \"" + fieldName + "\" has node: " + node + " not in the expected range [0, " + (hnswGraph.Count - 1) + "]");
                    }

                    // Perform checks on the node's neighbors
                    hnswGraph.Seek(level, node);
                    int nbr, lastNeighbor = -1, firstNeighbor = -1;
                    while ((nbr = hnswGraph.NextNeighbor()) != NoMoreDocs)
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

                int numNodesOnLayer = nodesIterator.Count;
                status.HnswGraphsStatusByField[fieldName].NumNodesAtLevel[level] = numNodesOnLayer;
                // Evaluate connectedness at this level by measuring the number of nodes reachable from the
                // entry point
                IntIntHashMap connectedNodes = GetConnectedNodesOnLevel(hnswGraph, numNodesOnLayer, level);
                status.HnswGraphsStatusByField[fieldName].ConnectednessAtLevel[level] = connectedNodes.Count() + "/" + numNodesOnLayer;
            }
        }
    }

    private static IntIntHashMap GetConnectedNodesOnLevel(HnswGraph hnswGraph, int numNodesOnLayer, int level)
    {
        IntIntHashMap connectedNodes = new IntIntHashMap(numNodesOnLayer);
        int entryPoint = hnswGraph.EntryNode;
        ArrayDeque<int> stack = new ArrayDeque<int>();
        stack.Push(entryPoint);
        while (!stack.IsEmpty)
        {
            int node = stack.Pop();
            if (connectedNodes.ContainsKey(node))
            {
                continue;
            }

            connectedNodes.Put(node, 1);
            hnswGraph.Seek(level, node);
            int friendOrd;
            while ((friendOrd = hnswGraph.NextNeighbor()) != NoMoreDocs)
            {
                stack.Push(friendOrd);
            }
        }

        return connectedNodes;
    }

    private static bool VectorsReaderSupportsSearch(CodecReader codecReader, string fieldName)
    {
        KnnVectorsReader vectorsReader = codecReader.VectorReader;
        vectorsReader = vectorsReader.UnwrapReaderForField(fieldName);
        return (vectorsReader is FlatVectorsReader) == false;
    }

    private static void CheckFloatVectorValues(FloatVectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Count / 64, 1);
        while (count < values.Count)
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (values.OrdToDoc(count) % everyNdoc == 0)
            {
                IKnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                if (VectorsReaderSupportsSearch(codecReader, fieldInfo.Name))
                {
                    codecReader.VectorReader.Search(fieldInfo.Name, values.GetVectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc));
                    TopDocs docs = collector.GetTopDocs();
                    if (docs.ScoreDocs.Length == 0)
                    {
                        throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" failed to search k nearest neighbors");
                    }
                }
            }

            int valueLength = values.GetVectorValue(count).Length;
            if (valueLength != fieldInfo.VectorDimension)
            {
                throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.VectorDimension);
            }

            ++count;
        }

        if (count != values.Count)
        {
            throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has size=" + values.Count + " but when iterated, returns " + count + " docs with values");
        }

        status.TotalVectorValues += count;
    }

    private static void CheckFloat16VectorValues(Float16VectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Count / 64, 1);
        while (count < values.Count)
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (values.OrdToDoc(count) % everyNdoc == 0)
            {
                IKnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                if (VectorsReaderSupportsSearch(codecReader, fieldInfo.Name))
                {
                    codecReader.VectorReader.Search(fieldInfo.Name, values.GetVectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc));
                    TopDocs docs = collector.GetTopDocs();
                    if (docs.ScoreDocs.Length == 0)
                    {
                        throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" failed to search k nearest neighbors");
                    }
                }
            }

            int valueLength = values.GetVectorValue(count).Length;
            if (valueLength != fieldInfo.VectorDimension)
            {
                throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.VectorDimension);
            }

            ++count;
        }

        if (count != values.Count)
        {
            throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has size=" + values.Count + " but when iterated, returns " + count + " docs with values");
        }

        status.TotalVectorValues += count;
    }

    private static void CheckByteVectorValues(ByteVectorValues values, FieldInfo fieldInfo, CheckIndex.Status.VectorValuesStatus status, CodecReader codecReader)
    {
        int count = 0;
        int everyNdoc = Math.Max(values.Count / 64, 1);
        bool supportsSearch = VectorsReaderSupportsSearch(codecReader, fieldInfo.Name);
        while (count < values.Count)
        {
            // search the first maxNumSearches vectors to exercise the graph
            if (supportsSearch && values.OrdToDoc(count) % everyNdoc == 0)
            {
                IKnnCollector collector = new TopKnnCollector(10, int.MaxValue);
                codecReader.VectorReader.Search(fieldInfo.Name, values.GetVectorValue(count), collector, AcceptDocs.FromLiveDocs(null, codecReader.MaxDoc));
                TopDocs docs = collector.GetTopDocs();
                if (docs.ScoreDocs.Length == 0)
                {
                    throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" failed to search k nearest neighbors");
                }
            }

            int valueLength = values.GetVectorValue(count).Length;
            if (valueLength != fieldInfo.VectorDimension)
            {
                throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has a value whose dimension=" + valueLength + " not matching the field's dimension=" + fieldInfo.VectorDimension);
            }

            ++count;
        }

        if (count != values.Count)
        {
            throw new CheckIndexException("Field \"" + fieldInfo.Name + "\" has size=" + values.Count + " but when iterated, returns " + count + " docs with values");
        }

        status.TotalVectorValues += count;
    }

    /// <summary>
    /// Walks the entire N-dimensional points space, verifying that all points fall within the last
    /// cell's boundaries.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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
        private readonly ArrayUtil.ByteArrayComparator comparator;
        private readonly string fieldName;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public VerifyPointsVisitor(string fieldName, int maxDoc, PointValues values)
        {
            this.fieldName = fieldName;
            numDataDims = values.NumDimensions;
            numIndexDims = values.NumIndexDimensions;
            bytesPerDim = values.BytesPerDimension;
            comparator = ArrayUtil.GetUnsignedComparator(bytesPerDim);
            packedBytesCount = numDataDims * bytesPerDim;
            packedIndexBytesCount = numIndexDims * bytesPerDim;
            globalMinPackedValue = values.MinPackedValue;
            globalMaxPackedValue = values.MaxPackedValue;
            docsSeen = new FixedBitSet(maxDoc);
            lastMinPackedValue = new byte[packedIndexBytesCount];
            lastMaxPackedValue = new byte[packedIndexBytesCount];
            lastPackedValue = new byte[packedBytesCount];
            if (values.DocCount > values.Count)
            {
                throw new CheckIndexException("point values for field \"" + fieldName + "\" claims to have size=" + values.Count + " points and inconsistent docCount=" + values.DocCount);
            }

            if (values.DocCount > maxDoc)
            {
                throw new CheckIndexException("point values for field \"" + fieldName + "\" claims to have docCount=" + values.DocCount + " but that's greater than maxDoc=" + maxDoc);
            }

            if (globalMinPackedValue == null)
            {
                if (values.Count != 0)
                {
                    throw new CheckIndexException("getMinPackedValue is null points for field \"" + fieldName + "\" yet size=" + values.Count);
                }
            }
            else if (globalMinPackedValue.Length != packedIndexBytesCount)
            {
                throw new CheckIndexException("getMinPackedValue for field \"" + fieldName + "\" return length=" + globalMinPackedValue.Length + " array, but should be " + packedBytesCount);
            }

            if (globalMaxPackedValue == null)
            {
                if (values.Count != 0)
                {
                    throw new CheckIndexException("getMaxPackedValue is null points for field \"" + fieldName + "\" yet size=" + values.Count);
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
        public virtual long PointCountSeen => pointCountSeen;

        /// <summary>
        /// Returns total number of unique docIDs in this BKD tree
        /// </summary>
        public virtual long DocCountSeen => docsSeen.Cardinality();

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
                    throw new CheckIndexException("packed points value " + Arrays.ToString(packedValue) + " for field=\"" + fieldName + "\", docID=" + docID + " is out-of-bounds of the last cell min=" + Arrays.ToString(lastMinPackedValue) + " max=" + Arrays.ToString(lastMaxPackedValue) + " dim=" + dim);
                }

                if (comparator(packedValue, offset, lastMaxPackedValue, offset) > 0)
                {
                    // This doc's point, in this dimension, is greater than the maximum value of the last cell
                    // checked:
                    throw new CheckIndexException("packed points value " + Arrays.ToString(packedValue) + " for field=\"" + fieldName + "\", docID=" + docID + " is out-of-bounds of the last cell min=" + Arrays.ToString(lastMinPackedValue) + " max=" + Arrays.ToString(lastMaxPackedValue) + " dim=" + dim);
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
                    throw new CheckIndexException("packed points value " + Arrays.ToString(packedValue) + " for field=\"" + fieldName + "\", for docID=" + docID + " is out-of-order vs the previous document's value " + Arrays.ToString(lastPackedValue));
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
                    throw new CheckIndexException("packed points cell minPackedValue " + Arrays.ToString(minPackedValue) + " is out-of-bounds of the cell's maxPackedValue " + Arrays.ToString(maxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                // Make sure this cell is not outside the global min/max:
                if (comparator(minPackedValue, offset, globalMinPackedValue, offset) < 0)
                {
                    throw new CheckIndexException("packed points cell minPackedValue " + Arrays.ToString(minPackedValue) + " is out-of-bounds of the global minimum " + Arrays.ToString(globalMinPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(maxPackedValue, offset, globalMinPackedValue, offset) < 0)
                {
                    throw new CheckIndexException("packed points cell maxPackedValue " + Arrays.ToString(maxPackedValue) + " is out-of-bounds of the global minimum " + Arrays.ToString(globalMinPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(minPackedValue, offset, globalMaxPackedValue, offset) > 0)
                {
                    throw new CheckIndexException("packed points cell minPackedValue " + Arrays.ToString(minPackedValue) + " is out-of-bounds of the global maximum " + Arrays.ToString(globalMaxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }

                if (comparator(maxPackedValue, offset, globalMaxPackedValue, offset) > 0)
                {
                    throw new CheckIndexException("packed points cell maxPackedValue " + Arrays.ToString(maxPackedValue) + " is out-of-bounds of the global maximum " + Arrays.ToString(globalMaxPackedValue) + " dim=" + dim + " field=\"" + fieldName + "\"");
                }
            }

            // We always pretend the query shape is so complex that it crosses every cell, so
            // that packedValue is passed for every document
            return PointValues.Relation.CellCrossesQuery;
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

    private class ConstantRelationIntersectVisitor(PointValues.Relation relation) : PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            throw new NotSupportedException();
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return relation;
        }
    }

    /// <summary>
    /// Test stored fields.
    /// </summary>
    public static Status.StoredFieldStatus TestStoredFields(CodecReader reader, TextWriter infoStream, bool failFast)
    {
        long startNS = JavaSystem.NanoTime();
        Status.StoredFieldStatus status = new Status.StoredFieldStatus();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: stored fields.......");
            }

            // Scan stored fields for all documents
            IBits liveDocs = reader.LiveDocs;
            StoredFieldsReader storedFields = reader.FieldsReader.GetMergeInstance();
            for (int j = 0; j < reader.MaxDoc; ++j)
            {
                // Intentionally pull even deleted documents to
                // make sure they too are not corrupt:
                DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor();
                if ((j & 0x03) == 0)
                {
                    storedFields.Prefetch(j);
                }

                storedFields.VisitDocument(j, visitor);
                Document doc = visitor.Document;
                if (liveDocs == null || liveDocs[j])
                {
                    status.DocCount++;
                    status.TotFields += doc.Fields.Count;
                }
            }

            // Validate docCount
            if (status.DocCount != reader.NumDocs)
            {
                throw new CheckIndexException("docCount=" + status.DocCount + " but saw " + status.DocCount + " undeleted docs");
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} total field count; avg {1:F1} fields per doc] [took {2:F3} sec]", status.TotFields, ((float)status.TotFields) / status.DocCount, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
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
        long startNS = JavaSystem.NanoTime();
        Status.DocValuesStatus status = new Status.DocValuesStatus();
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: docvalues...........");
            }

            DocValuesProducer dvReader = reader.DocValuesReader;
            if (dvReader != null)
            {
                dvReader = dvReader.GetMergeInstance();
            }

            foreach (FieldInfo fieldInfo in reader.FieldInfos)
            {
                if (fieldInfo.DocValuesType != DocValuesType.None)
                {
                    status.TotalValueFields++;
                    CheckDocValues(fieldInfo, reader.MaxDoc, dvReader, status);
                }
            }

            Msg(infoStream, String.Format(Locale.Root, "OK [{0} docvalues fields; {1} BINARY; {2} NUMERIC; {3} SORTED; {4} SORTED_NUMERIC; {5} SORTED_SET; {6} SKIPPING INDEX] [took {7:F3} sec]", status.TotalValueFields, status.TotalBinaryFields, status.TotalNumericFields, status.TotalSortedFields, status.TotalSortedNumericFields, status.TotalSortedSetFields, status.TotalSkippingIndex, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static void CheckDocValueSkipper(FieldInfo fi, DocValuesSkipper skipper)
    {
        string fieldName = fi.Name;
        if (skipper.GetMaxDocID(0) != -1)
        {
            throw new CheckIndexException("binary dv iterator for field: " + fieldName + " should start at docID=-1, but got " + skipper.GetMaxDocID(0));
        }

        if (skipper.DocCount > 0 && skipper.MinValue > skipper.MaxValue)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong global value range, got  " + skipper.MinValue + " > " + skipper.MaxValue);
        }

        if (skipper.MaxValueCount < -1)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports invalid maxValueCount, got " + skipper.MaxValueCount);
        }

        if (skipper.DocCount == 0 && skipper.MaxValueCount != 0)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports maxValueCount for an empty field, got " + skipper.MaxValueCount);
        }

        int docCount = 0;
        int doc;
        while (true)
        {
            doc = skipper.GetMaxDocID(0) + 1;
            skipper.Advance(doc);
            if (skipper.GetMaxDocID(0) == NoMoreDocs)
            {
                break;
            }

            if (skipper.GetMinDocID(0) < doc)
            {
                throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong minDocID, got " + skipper.GetMinDocID(0) + " < " + doc);
            }

            int levels = skipper.NumLevels;
            for (int level = 0; level < levels; level++)
            {
                if (skipper.GetMinDocID(level) > skipper.GetMaxDocID(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong doc range, got " + skipper.GetMinDocID(level) + " > " + skipper.GetMaxDocID(level));
                }

                if (skipper.MinValue > skipper.GetMinValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " : global minValue  " + skipper.MinValue + " , got  " + skipper.GetMinValue(level));
                }

                if (skipper.MaxValue < skipper.GetMaxValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " : global maxValue  " + skipper.MaxValue + " , got  " + skipper.GetMaxValue(level));
                }

                if (skipper.GetMinValue(level) > skipper.GetMaxValue(level))
                {
                    throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " reports wrong value range, got  " + skipper.GetMinValue(level) + " > " + skipper.GetMaxValue(level));
                }
            }

            docCount += skipper.GetDocCount(0);
        }

        if (skipper.DocCount != docCount)
        {
            throw new CheckIndexException("skipper dv iterator for field: " + fieldName + " inconsistent docCount, got " + skipper.DocCount + " != " + docCount);
        }
    }

    private static void CheckDVIterator(FieldInfo fi, IOFunction<FieldInfo, DocValuesIterator> producer)
    {
        string field = fi.Name;
        // Check advance
        DocValuesIterator it1 = producer(fi);
        DocValuesIterator it2 = producer(fi);
        int i = 0;
        for (int doc = it1.NextDoc(); ; doc = it1.NextDoc())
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

                if (it2.DocID != doc)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " reports wrong doc ID (got: " + it2.DocID + ")");
                }
            }

            if (doc == NoMoreDocs)
            {
                break;
            }
        }

        // Check advanceExact
        it1 = producer(fi);
        it2 = producer(fi);
        i = 0;
        int lastDoc = -1;
        for (int doc = it1.NextDoc(); doc != NoMoreDocs; doc = it1.NextDoc())
        {
            if (i++ % 13 == 1)
            {
                bool found = it2.AdvanceExact(doc - 1);
                if ((doc - 1 == lastDoc) != found)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " disagrees about whether document exists (got: " + JavaText.Format(found) + ")");
                }

                if (it2.DocID != doc - 1)
                {
                    throw new CheckIndexException("dv iterator field=" + field + ": doc=" + (doc - 1) + " reports wrong doc ID (got: " + it2.DocID + ")");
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

                    if (it2.DocID != doc)
                    {
                        throw new CheckIndexException("dv iterator field=" + field + ": doc=" + doc + " reports wrong doc ID (got: " + it2.DocID + ")");
                    }
                }
            }

            lastDoc = doc;
        }
    }

    private static void CheckBinaryDocValues(string fieldName, BinaryDocValues bdv, BinaryDocValues bdv2)
    {
        if (bdv.DocID != -1)
        {
            throw new CheckIndexException("binary dv iterator for field: " + fieldName + " should start at docID=-1, but got " + bdv.DocID);
        }

        // TODO: we could add stats to DVs, e.g. total doc count w/ a value for this field
        for (int doc = bdv.NextDoc(); doc != NoMoreDocs; doc = bdv.NextDoc())
        {
            BytesRef value = bdv.BinaryValue;
            value.IsValid();
            if (bdv2.AdvanceExact(doc) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + doc);
            }

            BytesRef value2 = bdv2.BinaryValue;
            if (value.Equals(value2) == false)
            {
                throw new CheckIndexException("nextDoc and advanceExact report different values: " + value + " != " + value2);
            }
        }
    }

    private static void CheckSortedDocValues(string fieldName, SortedDocValues dv, SortedDocValues dv2)
    {
        if (dv.DocID != -1)
        {
            throw new CheckIndexException("sorted dv iterator for field: " + fieldName + " should start at docID=-1, but got " + dv.DocID);
        }

        int maxOrd = dv.ValueCount - 1;
        FixedBitSet seenOrds = new FixedBitSet(dv.ValueCount);
        int maxOrd2 = -1;
        for (int doc = dv.NextDoc(); doc != NoMoreDocs; doc = dv.NextDoc())
        {
            int ord = dv.OrdValue;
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

            int ord2 = dv2.OrdValue;
            if (ord != ord2)
            {
                throw new CheckIndexException("nextDoc and advanceExact report different ords: " + ord + " != " + ord2);
            }
        }

        if (maxOrd != maxOrd2)
        {
            throw new CheckIndexException("dv for field: " + fieldName + " reports wrong maxOrd=" + maxOrd + " but this is not the case: " + maxOrd2);
        }

        if (seenOrds.Cardinality() != dv.ValueCount)
        {
            throw new CheckIndexException("dv for field: " + fieldName + " has holes in its ords, valueCount=" + dv.ValueCount + " but only used: " + seenOrds.Cardinality());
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
        long maxOrd = dv.ValueCount - 1;
        LongBitSet seenOrds = new LongBitSet(dv.ValueCount);
        long maxOrd2 = -1;
        for (int docID = dv.NextDoc(); docID != NoMoreDocs; docID = dv.NextDoc())
        {
            int count = dv.DocValueCount;
            if (count == 0)
            {
                throw new CheckIndexException("sortedset dv for field: " + fieldName + " returned docValueCount=0 for docID=" + docID);
            }

            if (dv2.AdvanceExact(docID) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + docID);
            }

            int count2 = dv2.DocValueCount;
            if (count != count2)
            {
                throw new CheckIndexException("advanceExact reports different value count: " + count + " != " + count2);
            }

            long lastOrd = -1;
            int ordCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (count != dv.DocValueCount)
                {
                    throw new CheckIndexException("value count changed from " + count + " to " + dv.DocValueCount + " during iterating over all values");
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

            if (dv.DocValueCount != dv2.DocValueCount)
            {
                throw new CheckIndexException("dv and dv2 report different values count after iterating over all values: " + dv.DocValueCount + " != " + dv2.DocValueCount);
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

        if (seenOrds.Cardinality() != dv.ValueCount)
        {
            throw new CheckIndexException("dv for field: " + fieldName + " has holes in its ords, valueCount=" + dv.ValueCount + " but only used: " + seenOrds.Cardinality());
        }

        BytesRef lastValue = null;
        for (long i = 0; i <= maxOrd; i++)
        {
            BytesRef term = dv.LookupOrd(i);
            if (Asserts.Enabled && !term.IsValid())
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
        if (ndv.DocID != -1)
        {
            throw new CheckIndexException("dv iterator for field: " + fieldName + " should start at docID=-1, but got " + ndv.DocID);
        }

        for (int docID = ndv.NextDoc(); docID != NoMoreDocs; docID = ndv.NextDoc())
        {
            int count = ndv.DocValueCount;
            if (count == 0)
            {
                throw new CheckIndexException("sorted numeric dv for field: " + fieldName + " returned docValueCount=0 for docID=" + docID);
            }

            if (ndv2.AdvanceExact(docID) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + docID);
            }

            int count2 = ndv2.DocValueCount;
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
        if (ndv.DocID != -1)
        {
            throw new CheckIndexException("dv iterator for field: " + fieldName + " should start at docID=-1, but got " + ndv.DocID);
        }

        // TODO: we could add stats to DVs, e.g. total doc count w/ a value for this field
        for (int doc = ndv.NextDoc(); doc != NoMoreDocs; doc = ndv.NextDoc())
        {
            long value = ndv.LongValue;
            if (ndv2.AdvanceExact(doc) == false)
            {
                throw new CheckIndexException("advanceExact did not find matching doc ID: " + doc);
            }

            long value2 = ndv2.LongValue;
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
                    expected = ndv2.LongValue;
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

    private static void CheckDocValues(FieldInfo fi, int maxDoc, DocValuesProducer dvReader, CheckIndex.Status.DocValuesStatus status)
    {
        if (fi.DocValuesSkipIndexType != DocValuesSkipIndexType.None)
        {
            status.TotalSkippingIndex++;
            CheckDocValueSkipper(fi, dvReader.GetSkipper(fi));
        }

        switch (fi.DocValuesType)
        {
            case DocValuesType.Sorted:
                status.TotalSortedFields++;
                CheckDVIterator(fi, dvReader.GetSorted);
                CheckSortedDocValues(fi.Name, dvReader.GetSorted(fi), dvReader.GetSorted(fi));
                break;
            case DocValuesType.SortedNumeric:
                status.TotalSortedNumericFields++;
                CheckDVIterator(fi, dvReader.GetSortedNumeric);
                CheckSortedNumericDocValues(fi.Name, dvReader.GetSortedNumeric(fi), dvReader.GetSortedNumeric(fi));
                break;
            case DocValuesType.SortedSet:
                status.TotalSortedSetFields++;
                CheckDVIterator(fi, dvReader.GetSortedSet);
                CheckSortedSetDocValues(fi.Name, dvReader.GetSortedSet(fi), dvReader.GetSortedSet(fi));
                break;
            case DocValuesType.Binary:
                status.TotalBinaryFields++;
                CheckDVIterator(fi, dvReader.GetBinary);
                CheckBinaryDocValues(fi.Name, dvReader.GetBinary(fi), dvReader.GetBinary(fi));
                break;
            case DocValuesType.Numeric:
                status.TotalNumericFields++;
                CheckDVIterator(fi, dvReader.GetNumeric);
                CheckNumericDocValues(fi.Name, dvReader.GetNumeric(fi), dvReader.GetNumeric(fi));
                CheckBulkFetchNumericDocValues(fi.Name, dvReader.GetNumeric(fi), dvReader.GetNumeric(fi), maxDoc);
                break;
            case DocValuesType.None:
            default:
                throw new InvalidOperationException();
        }
    }

    /// <summary>
    /// Test term vectors.
    /// </summary>
    public static Status.TermVectorStatus TestTermVectors(CodecReader reader, TextWriter infoStream)
    {
        return TestTermVectors(reader, infoStream, false, CheckIndexLevel.MinLevelForIntegrityChecks, false);
    }

    /// <summary>
    /// Test term vectors.
    /// </summary>
    public static Status.TermVectorStatus TestTermVectors(CodecReader reader, TextWriter infoStream, bool verbose, int level, bool failFast)
    {
        long startNS = JavaSystem.NanoTime();
        Status.TermVectorStatus status = new Status.TermVectorStatus();
        FieldInfos fieldInfos = reader.FieldInfos;
        try
        {
            if (infoStream != null)
            {
                infoStream.Print("    test: term vectors........");
            }

            PostingsEnum postings = null;
            // Only used if the Level is high enough to include slow checks:
            PostingsEnum postingsDocs = null;
            IBits liveDocs = reader.LiveDocs;
            FieldsProducer postingsFields;
            // TODO: testTermsIndex
            if (level >= CheckIndexLevel.MinLevelForSlowChecks)
            {
                postingsFields = reader.PostingsReader;
                if (postingsFields != null)
                {
                    postingsFields = postingsFields.GetMergeInstance();
                }
            }
            else
            {
                postingsFields = null;
            }

            TermVectorsReader vectorsReader = reader.TermVectorsReader;
            if (vectorsReader != null)
            {
                vectorsReader = vectorsReader.GetMergeInstance();
                for (int j = 0; j < reader.MaxDoc; ++j)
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
                            status.DocCount++;
                        }

                        foreach (string field in tfv)
                        {
                            if (doStats)
                            {
                                status.TotVectors++;
                            }

                            // Make sure FieldInfo thinks this field is vector'd:
                            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(field);
                            if (fieldInfo.HasTermVectors == false)
                            {
                                throw new CheckIndexException("docID=" + j + " has term vectors for field=" + field + " but FieldInfo has storeTermVector=false");
                            }

                            if (level >= CheckIndexLevel.MinLevelForSlowChecks)
                            {
                                Terms terms = tfv.GetTerms(field);
                                TermsEnum termsEnum = terms.GetIterator();
                                bool postingsHasFreq = fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs);
                                bool postingsHasPayload = fieldInfo.HasPayloads;
                                bool vectorsHasPayload = terms.HasPayloads;
                                if (postingsFields == null)
                                {
                                    throw new CheckIndexException("vector field=" + field + " does not exist in postings; doc=" + j);
                                }

                                Terms postingsTerms = postingsFields.GetTerms(field);
                                if (postingsTerms == null)
                                {
                                    throw new CheckIndexException("vector field=" + field + " does not exist in postings; doc=" + j);
                                }

                                TermsEnum postingsTermsEnum = postingsTerms.GetIterator();
                                bool hasProx = terms.HasOffsets || terms.HasPositions;
                                int seekExactCounter = 0;
                                BytesRef term;
                                while ((term = termsEnum.Next()) != null)
                                {
                                    // This is the term vectors:
                                    postings = termsEnum.GetPostings(postings, PostingsEnum.All);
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
                                    postingsDocs = postingsTermsEnum.GetPostings(postingsDocs, PostingsEnum.All);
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
                                        int tf = postings.Freq;
                                        if (postingsHasFreq && postingsDocs.Freq != tf)
                                        {
                                            throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": freq=" + tf + " differs from postings freq=" + postingsDocs.Freq);
                                        }

                                        // Term vectors has prox?
                                        if (hasProx)
                                        {
                                            for (int i = 0; i < tf; i++)
                                            {
                                                int pos = postings.NextPosition();
                                                if (postingsTerms.HasPositions)
                                                {
                                                    int postingsPos = postingsDocs.NextPosition();
                                                    if (terms.HasPositions && pos != postingsPos)
                                                    {
                                                        throw new CheckIndexException("vector term=" + term + " field=" + field + " doc=" + j + ": pos=" + pos + " differs from postings pos=" + postingsPos);
                                                    }
                                                }

                                                // Call the methods to at least make
                                                // sure they don't throw exc:
                                                int startOffset = postings.StartOffset;
                                                int endOffset = postings.EndOffset;
                                                if (startOffset != -1 && endOffset != -1 && postingsTerms.HasOffsets)
                                                {
                                                    int postingsStartOffset = postingsDocs.StartOffset;
                                                    int postingsEndOffset = postingsDocs.EndOffset;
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
                                                    if (Asserts.Enabled && !vectorsHasPayload)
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

            float vectorAvg = status.DocCount == 0 ? 0 : status.TotVectors / (float)status.DocCount;
            Msg(infoStream, String.Format(Locale.Root, "OK [{0} total term vector count; avg {1:F1} term/freq vector fields per doc] [took {2:F3} sec]", status.TotVectors, vectorAvg, NsToSec(JavaSystem.NanoTime() - startNS)));
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw;
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    /// <summary>
    /// <para>
    /// Repairs the index using previously returned result from <see cref="CheckIndex"/>. Note that this
    /// does not remove any of the unreferenced files after it's done; you must separately open an
    /// <see cref="IndexWriter"/>, which deletes unreferenced files when it's created.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: this writes a new segments file into the index, effectively removing all
    /// documents in broken segments from the index. BE CAREFUL.
    /// </para>
    /// </summary>
    public void ExorciseIndex(Status result)
    {
        EnsureOpen();
        if (result.Partial)
        {
            throw new ArgumentException("can only exorcise an index that was fully checked (this status checked a subset of segments)");
        }

        result.newSegments.Changed();
        result.newSegments.Commit(result.Dir);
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
        if (Asserts.Enabled && !TestAsserts())
            throw new InvalidOperationException("TestAsserts()");
        return assertsOn;
    }

    // Command-line interface to check and exorcise corrupt segments from an index.
    //
    // <p>Run it like this:
    //
    // <pre>
    // java -ea:lucene... lucene.index.CheckIndex pathToIndex [-exorcise] [-verbose] [-segment X] [-segment Y]
    // </pre>
    //
    // <ul>
    //   <li><code>-exorcise</code>: actually write a new segments_N file, removing any problematic
    //       segments. *LOSES DATA*
    //   <li><code>-segment X</code>: only check the specified segment(s). This can be specified
    //       multiple times, to check more than one segment: <code>-segment _2 * -segment _a</code>.
    //       You can't use this with the -exorcise option.
    // </ul>
    //
    // <p><b>WARNING</b>: <code>-exorcise</code> should only be used on an emergency basis as it will
    // cause documents (perhaps many) to be permanently removed from the index. Always make a backup
    // copy of your index before running this! Do not run this tool on an index that is actively being
    // written to. You have been warned!
    //
    // <p>Run without -exorcise, this tool will open the index, report version information and report
    // any exceptions it hits and what action it would take if -exorcise were specified. With
    // -exorcise, this tool will remove any segments that have issues and write a new segments_N file.
    // This means all documents contained in the affected segments will be removed.
    //
    // <p>This tool exits with exit code 1 if the index cannot be opened or has any corruption, else
    // 0.
    //public static void Main(string[] args)
    //{
    //    int exitCode = DoMain(args);
    //    JavaSystem.Exit(exitCode);
    //}

    /// <summary>
    /// Run-time configuration options for CheckIndex commands.
    /// </summary>
    public class Options
    {
        internal bool doExorcise = false;
        internal bool verbose = false;
        internal int level = CheckIndexLevel.DefaultValue;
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
        public virtual string DirImpl => dirImpl;

        /// <summary>
        /// Get the directory containing the index.
        /// </summary>
        public virtual string IndexPath => indexPath;

        /// <summary>
        /// Set the PrintStream to use for reporting results.
        /// </summary>
        public virtual void SetOut(StreamWriter @out)
        {
            this.@out = @out;
        }
    }

    /// <summary>
    /// Parse command line args into fields
    /// </summary>
    /// <param name="args">The command line arguments</param>
    /// <returns>An Options struct</returns>
    /// <exception cref="ArgumentException">if any of the CLI args are invalid</exception>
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
                CheckIndexLevel.CheckIfLevelInBounds(level);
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
        Level = opts.level;
        SetInfoStream(opts.@out, opts.verbose);
        // user provided thread count via command line argument, overriding the default with user
        // provided value
        if (opts.threadCount > 0)
        {
            SetThreadCount(opts.threadCount);
        }

        Status result = DoCheckIndex(opts.onlySegments);
        if (result.MissingSegments)
        {
            return 1;
        }

        if (result.Clean == false)
        {
            if (opts.doExorcise == false)
            {
                opts.@out.Println("WARNING: would write new segments file, and " + result.TotLoseDocCount + " documents would be lost, if -exorcise were specified\n");
            }
            else
            {
                opts.@out.Println("WARNING: " + result.TotLoseDocCount + " documents will be lost\n");
                opts.@out.Println("NOTE: will write new segments file in 5 seconds; this will remove " + result.TotLoseDocCount + " docs from the index. YOU WILL LOSE DATA. THIS IS YOUR LAST CHANCE TO CTRL+C!");
                for (int s = 0; s < 5; s++)
                {
                    Thread.Sleep(1000);
                    opts.@out.Println("  " + (5 - s) + "...");
                }

                opts.@out.Println("Writing...");
                ExorciseIndex(result);
                opts.@out.Println("OK");
                opts.@out.Println("Wrote new segments file \"" + result.newSegments.SegmentsFileName + "\"");
            }
        }

        opts.@out.Println();
        return result.Clean ? 0 : 1;
    }

    private static Status.SoftDeletesStatus CheckSoftDeletes(string softDeletesField, SegmentCommitInfo info, SegmentReader reader, TextWriter infoStream, bool failFast)
    {
        Status.SoftDeletesStatus status = new Status.SoftDeletesStatus();
        if (infoStream != null)
            infoStream.Print("    test: check soft deletes.....");
        try
        {
            int softDeletes = PendingSoftDeletes.CountSoftDeletes(FieldExistsQuery.GetDocValuesDocIdSetIterator(softDeletesField, reader), reader.LiveDocs);
            if (softDeletes != info.SoftDelCount)
            {
                throw new CheckIndexException("actual soft deletes: " + softDeletes + " but expected: " + info.SoftDelCount);
            }
        }
        catch (Exception e)
        {
            if (failFast)
            {
                throw IOUtils.RethrowAlways(e);
            }

            Msg(infoStream, "ERROR [" + e.Message + "]");
            status.Error = e;
            if (infoStream != null)
            {
                e.PrintStackTrace(infoStream);
            }
        }

        return status;
    }

    private static double NsToSec(long ns)
    {
        return ns / (double)TimeUnit.Seconds.ToNanos(1);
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
//        JavaSystem.Out.Println(e.GetMessage());
//        return 1;
//    }

//    if (AssertsOn() == false)
//    {
//        JavaSystem.Out.Println("\nNOTE: testing will be more thorough if you run java with '-ea:lucene...', so assertions are enabled");
//    }

//    JavaSystem.Out.Println("\nOpening index @ " + opts.indexPath + "\n");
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
//        JavaSystem.Out.Println("ERROR: could not open directory \"" + opts.indexPath + "\"; exiting");
//        t.PrintStackTrace(JavaSystem.Out);
//        return 1;
//    }

//    using (Lucene.Store.Directory dir = directory)
//    using (CheckIndex checker = new CheckIndex(dir))
//    {
//        opts.@out = JavaSystem.Out;
//        return checker.DoCheck(opts);
//    }
//}

/// <summary>
/// Class with static variables with information about CheckIndex's -level parameter.
/// </summary>
public class CheckIndexLevel
{
    private CheckIndexLevel()
    {
    }

    /// <summary>
    /// Minimum valid level.
    /// </summary>
    public static readonly int MinValue = 1;
    /// <summary>
    /// Maximum valid level.
    /// </summary>
    public static readonly int MaxValue = 3;
    /// <summary>
    /// The default level if none is specified.
    /// </summary>
    public static readonly int DefaultValue = MinValue;
    /// <summary>
    /// Minimum level required to run checksum checks.
    /// </summary>
    public static readonly int MinLevelForChecksumChecks = 1;
    /// <summary>
    /// Minimum level required to run integrity checks.
    /// </summary>
    public static readonly int MinLevelForIntegrityChecks = 2;
    /// <summary>
    /// Minimum level required to run slow checks.
    /// </summary>
    public static readonly int MinLevelForSlowChecks = 3;
    /// <summary>
    /// Checks if given level value is within the allowed bounds else it raises an Exception.
    /// </summary>
    public static void CheckIfLevelInBounds(int levelVal)
    {
        if (levelVal < CheckIndexLevel.MinValue || levelVal > CheckIndexLevel.MaxValue)
        {
            throw new ArgumentException(String.Format(Locale.Root, "ERROR: given value: '{0}' for -level option is out of bounds. Please use a value from '{1}'->'{2}'", levelVal, CheckIndexLevel.MinValue, CheckIndexLevel.MaxValue));
        }
    }
}
