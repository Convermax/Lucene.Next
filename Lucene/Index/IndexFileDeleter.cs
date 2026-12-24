using System.Runtime.CompilerServices;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// This class keeps track of each SegmentInfos instance that is still "live", either because it
/// corresponds to a segments_N file in the Directory (a "commit", i.e. a committed SegmentInfos) or
/// because it's an in-memory SegmentInfos that a writer is actively updating but has not yet
/// committed. This class uses simple reference counting to map the live SegmentInfos instances to
/// individual files in the Directory.
/// </para>
/// <para>
/// The same directory file may be referenced by more than one IndexCommit, i.e. more than one
/// SegmentInfos. Therefore we count how many commits reference each file. When all the commits
/// referencing a certain file have been deleted, the refcount for that file becomes zero, and the
/// file is deleted.
/// </para>
/// <para>
/// A separate deletion policy interface (IndexDeletionPolicy) is consulted on creation (onInit)
/// and once per commit (onCommit), to decide when a commit should be removed.
/// </para>
/// <para>
/// It is the business of the IndexDeletionPolicy to choose when to delete commit points. The
/// actual mechanics of file deletion, retrying, etc, derived from the deletion of commit points is
/// the business of the IndexFileDeleter.
/// </para>
/// <para>
/// The current default deletion policy is <see cref="KeepOnlyLastCommitDeletionPolicy"/>, which removes
/// all prior commits when a new commit has completed. This matches the behavior before 2.2.
/// </para>
/// <para>
/// Note that you must hold the write.lock before instantiating this class. It opens segments_N
/// file(s) directly with no retry logic.
/// </para>
/// </summary>
internal sealed class IndexFileDeleter : IDisposable
{
    /* Holds all commits (segments_N) currently in the index.
     * This will have just 1 commit if you are using the
     * default delete policy (KeepOnlyLastCommitDeletionPolicy).
     * Other policies may leave commit points live for longer
     * in which case this list would be longer than 1: */
    private List<CommitPoint> commits = new List<CommitPoint>();
    /* Holds files we had incref'd from the previous
     * non-commit checkpoint: */
    private readonly IList<string> lastFiles = new List<string>();
    /* Commits that the IndexDeletionPolicy have decided to delete: */
    private IList<CommitPoint> commitsToDelete = new List<CommitPoint>();
    private readonly InfoStream infoStream;
    // for commit point metadata
    private readonly Directory directoryOrig;
    private readonly Directory directory;
    private readonly IndexDeletionPolicy policy;
    internal readonly bool startingCommitDeleted;
    private SegmentInfos lastSegmentInfos;
    private readonly FileDeleter fileDeleter;
    private readonly IndexWriter writer;
    // called only from assert
    private bool Locked()
    {
        return writer == null || ThreadingUtils.HoldsLock(writer);
    }

    /// <summary>
    /// Initialize the deleter: find all previous commits in the Directory, incref the files they
    /// reference, call the policy to let it delete commits. This will remove any files not referenced
    /// by any of the commits.
    /// </summary>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public IndexFileDeleter(string[] files, Directory directoryOrig, Directory directory, IndexDeletionPolicy policy, SegmentInfos segmentInfos, InfoStream infoStream, IndexWriter writer, bool initialIndexExists, bool isReaderInit)
    {
        Objects.RequireNonNull(writer);
        this.infoStream = infoStream;
        this.writer = writer;
        string currentSegmentsFile = segmentInfos.GetSegmentsFileName();
        if (infoStream.IsEnabled("IFD"))
        {
            infoStream.Message("IFD", "init: current segments file is \"" + currentSegmentsFile + "\"; deletionPolicy=" + policy);
        }

        this.policy = policy;
        this.directoryOrig = directoryOrig;
        this.directory = directory;
        this.fileDeleter = new FileDeleter(directory, this.LogInfo);
        // First pass: walk the files and initialize our ref
        // counts:
        CommitPoint currentCommitPoint = null;
        if (currentSegmentsFile != null)
        {
            Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
            foreach (string fileName in files)
            {
                m.Reset(fileName);
                if (!fileName.EndsWith("write.lock", StringComparison.Ordinal) && (m.Matches() || fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) || fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS, StringComparison.Ordinal)))
                {
                    // Add this file to refCounts with initial count 0:
                    fileDeleter.InitRefCount(fileName);
                    if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
                    {
                        // This is a commit (segments or segments_N), and
                        // it's valid (<= the max gen).  Load it, then
                        // incref all files it refers to:
                        if (infoStream.IsEnabled("IFD"))
                        {
                            infoStream.Message("IFD", "init: load commit \"" + fileName + "\"");
                        }

                        SegmentInfos sis = SegmentInfos.ReadCommit(directoryOrig, fileName);
                        CommitPoint commitPoint = new CommitPoint(commitsToDelete, directoryOrig, sis);
                        if (sis.GetGeneration() == segmentInfos.GetGeneration())
                        {
                            currentCommitPoint = commitPoint;
                        }

                        commits.Add(commitPoint);
                        IncRef(sis, true);
                        if (lastSegmentInfos == null || sis.GetGeneration() > lastSegmentInfos.GetGeneration())
                        {
                            lastSegmentInfos = sis;
                        }
                    }
                }
            }
        }

        if (currentCommitPoint == null && currentSegmentsFile != null && initialIndexExists)
        {
            // We did not in fact see the segments_N file
            // corresponding to the segmentInfos that was passed
            // in.  Yet, it must exist, because our caller holds
            // the write lock.  This can happen when the directory
            // listing was stale (eg when index accessed via NFS
            // client with stale directory listing cache).  So we
            // try now to explicitly open this commit point:
            SegmentInfos sis = null;
            try
            {
                sis = SegmentInfos.ReadCommit(directoryOrig, currentSegmentsFile);
            }
            catch (IOException e)
            {
                throw new CorruptIndexException("unable to read current segments_N file", currentSegmentsFile, e);
            }

            if (infoStream.IsEnabled("IFD"))
            {
                infoStream.Message("IFD", "forced open of current segments file " + segmentInfos.GetSegmentsFileName());
            }

            currentCommitPoint = new CommitPoint(commitsToDelete, directoryOrig, sis);
            commits.Add(currentCommitPoint);
            IncRef(sis, true);
        }

        if (isReaderInit)
        {
            // Incoming SegmentInfos may have NRT changes not yet visible in the latest commit, so we have
            // to protect its files from deletion too:
            Checkpoint(segmentInfos, false);
        }

        // We keep commits list in sorted order (oldest to newest):
        CollectionUtil.TimSort(commits);
        ICollection<string> relevantFiles = new HashSet<string>(fileDeleter.GetAllFiles());
        ISet<string> pendingDeletions = directoryOrig.GetPendingDeletions();
        if (pendingDeletions.IsEmpty() == false)
        {
            relevantFiles.AddAll(pendingDeletions);
        }

        // refCounts only includes "normal" filenames (does not include write.lock)
        InflateGens(segmentInfos, relevantFiles, infoStream);
        // Now delete anything with ref count at 0.  These are
        // presumably abandoned files eg due to crash of
        // IndexWriter.
        HashSet<string> toDelete = fileDeleter.GetUnrefedFiles();
        foreach (string fileName in toDelete)
        {
            if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("file \"" + fileName + "\" has refCount=0, which should never happen on init");
            }

            if (infoStream.IsEnabled("IFD"))
            {
                infoStream.Message("IFD", "init: removing unreferenced file \"" + fileName + "\"");
            }
        }

        fileDeleter.DeleteFilesIfNoRef(toDelete);
        // Finally, give policy a chance to remove things on
        // startup:
        policy.OnInit(commits);
        // Always protect the incoming segmentInfos since
        // sometime it may not be the most recent commit
        Checkpoint(segmentInfos, false);
        if (currentCommitPoint == null)
        {
            startingCommitDeleted = false;
        }
        else
        {
            startingCommitDeleted = currentCommitPoint.IsDeleted();
        }

        DeleteCommits();
    }

    /// <summary>
    /// Set all gens beyond what we currently see in the directory, to avoid double-write in cases
    /// where the previous IndexWriter did not gracefully close/rollback (e.g. os/machine crashed or
    /// lost power).
    /// </summary>
    internal static void InflateGens(SegmentInfos infos, ICollection<string> files, InfoStream infoStream)
    {
        long maxSegmentGen = long.MinValue;
        long maxSegmentName = long.MinValue;
        // Confusingly, this is the union of liveDocs, field infos, doc values
        // (and maybe others, in the future) gens.  This is somewhat messy,
        // since it means DV updates will suddenly write to the next gen after
        // live docs' gen, for example, but we don't have the APIs to ask the
        // codec which file is which:
        Dictionary<string, long> maxPerSegmentGen = new Dictionary<string, long>();
        foreach (string fileName in files)
        {
            if (fileName.Equals(IndexWriter.WRITE_LOCK_NAME))
            {
            }
            else if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
            {
                try
                {
                    maxSegmentGen = Math.Max(SegmentInfos.GenerationFromSegmentsFileName(fileName), maxSegmentGen);
                }
                catch (Exception e) when (e is FormatException or OverflowException)
                {
                }
            }
            else if (fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS, StringComparison.Ordinal))
            {
                try
                {
                    maxSegmentGen = Math.Max(SegmentInfos.GenerationFromSegmentsFileName(fileName.Substring(8)), maxSegmentGen);
                }
                catch (Exception e) when (e is FormatException or OverflowException)
                {
                }
            }
            else
            {
                string segmentName = IndexFileNames.ParseSegmentName(fileName);
                if (Asserts.Enabled && !segmentName.StartsWith("_", StringComparison.Ordinal))
                    throw new InvalidOperationException("wtf? file=" + fileName);
                if (fileName.ToLowerCase(Locale.ROOT).EndsWith(".tmp", StringComparison.Ordinal))
                {
                    // A temp file: don't try to look at its gen
                    continue;
                }

                maxSegmentName = Math.Max(maxSegmentName, LongUtils.ToInt64(segmentName.Substring(1), Character.MaxRadix));
                long? curGen = maxPerSegmentGen.GetValueOrDefaultNullable(segmentName, null);
                if (curGen == null)
                {
                    curGen = 0L;
                }

                try
                {
                    curGen = Math.Max(curGen.Value, IndexFileNames.ParseGeneration(fileName));
                }
                catch (Exception e) when (e is FormatException or OverflowException)
                {
                }

                maxPerSegmentGen.Put(segmentName, curGen.Value);
            }
        }

        // Generation is advanced before write:
        infos.SetNextWriteGeneration(Math.Max(infos.GetGeneration(), maxSegmentGen));
        if (infos.counter < 1 + maxSegmentName)
        {
            if (infoStream.IsEnabled("IFD"))
            {
                infoStream.Message("IFD", "init: inflate infos.counter to " + (1 + maxSegmentName) + " vs current=" + infos.counter);
            }

            infos.counter = 1 + maxSegmentName;
        }

        foreach (SegmentCommitInfo info in infos)
        {
            long gen = maxPerSegmentGen[info.info.name];
            long genLong = gen;
            if (info.GetNextWriteDelGen() < genLong + 1)
            {
                if (infoStream.IsEnabled("IFD"))
                {
                    infoStream.Message("IFD", "init: seg=" + info.info.name + " set nextWriteDelGen=" + (genLong + 1) + " vs current=" + info.GetNextWriteDelGen());
                }

                info.SetNextWriteDelGen(genLong + 1);
            }

            if (info.GetNextWriteFieldInfosGen() < genLong + 1)
            {
                if (infoStream.IsEnabled("IFD"))
                {
                    infoStream.Message("IFD", "init: seg=" + info.info.name + " set nextWriteFieldInfosGen=" + (genLong + 1) + " vs current=" + info.GetNextWriteFieldInfosGen());
                }

                info.SetNextWriteFieldInfosGen(genLong + 1);
            }

            if (info.GetNextWriteDocValuesGen() < genLong + 1)
            {
                if (infoStream.IsEnabled("IFD"))
                {
                    infoStream.Message("IFD", "init: seg=" + info.info.name + " set nextWriteDocValuesGen=" + (genLong + 1) + " vs current=" + info.GetNextWriteDocValuesGen());
                }

                info.SetNextWriteDocValuesGen(genLong + 1);
            }
        }
    }

    internal void EnsureOpen()
    {
        writer.EnsureOpen(false);
        // since we allow 'closing' state, we must still check this, we could be closing because we hit
        // e.g. OOM
        if (writer.GetTragicException() != null)
        {
            throw new ObjectDisposedException("refusing to delete any files: this IndexWriter hit an unrecoverable exception", writer.GetTragicException());
        }
    }

    // for testing
    internal bool IsClosed()
    {
        try
        {
            EnsureOpen();
            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    /// <summary>
    /// Remove the CommitPoints in the commitsToDelete List by DecRef'ing all files from each
    /// SegmentInfos.
    /// </summary>
    private void DeleteCommits()
    {
        int size = commitsToDelete.Count;
        if (size > 0)
        {
            // First decref all files that had been referred to by
            // the now-deleted commits:
            Exception firstThrowable = null;
            for (int i = 0; i < size; i++)
            {
                CommitPoint commit = commitsToDelete[i];
                if (infoStream.IsEnabled("IFD"))
                {
                    infoStream.Message("IFD", "deleteCommits: now decRef commit \"" + commit.GetSegmentsFileName() + "\"");
                }

                try
                {
                    DecRef(commit.files);
                }
                catch (Exception t)
                {
                    firstThrowable = IOUtils.UseOrSuppress(firstThrowable, t);
                }
            }

            commitsToDelete.Clear();
            // Now compact commits to remove deleted ones (preserving the sort):
            size = commits.Count;
            int readFrom = 0;
            int writeTo = 0;
            while (readFrom < size)
            {
                CommitPoint commit = commits[readFrom];
                if (!commit.deleted)
                {
                    if (writeTo != readFrom)
                    {
                        commits[writeTo] = commits[readFrom];
                    }

                    writeTo++;
                }

                readFrom++;
            }

            while (size > writeTo)
            {
                commits.RemoveAt(size - 1);
                size--;
            }

            if (firstThrowable != null)
            {
                throw IOUtils.RethrowAlways(firstThrowable);
            }
        }
    }

    /// <summary>
    /// Writer calls this when it has hit an error and had to roll back, to tell us that there may now
    /// be unreferenced files in the filesystem. So we re-list the filesystem and delete such files. If
    /// segmentName is non-null, we will only delete files corresponding to that segment.
    /// </summary>
    internal void Refresh()
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        HashSet<string> toDelete = new HashSet<string>();
        string[] files = directory.ListAll();
        Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
        for (int i = 0; i < files.Length; i++)
        {
            string fileName = files[i];
            m.Reset(fileName);
            if (!fileName.EndsWith("write.lock", StringComparison.Ordinal) && fileDeleter.Exists(fileName) == false && (m.Matches() || fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) || fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS, StringComparison.Ordinal)))
            {
                // Unreferenced file, so remove it
                if (infoStream.IsEnabled("IFD"))
                {
                    infoStream.Message("IFD", "refresh: removing newly created unreferenced file \"" + fileName + "\"");
                }

                toDelete.Add(fileName);
            }
        }

        fileDeleter.DeleteFilesIfNoRef(toDelete);
    }

    public void Dispose()
    {
        // DecRef old files from the last checkpoint, if any:
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        if (!lastFiles.IsEmpty())
        {
            try
            {
                DecRef(lastFiles);
            }
            finally
            {
                lastFiles.Clear();
            }
        }
    }

    private bool AssertCommitsAreNotDeleted(IList<CommitPoint> commits)
    {
        foreach (CommitPoint commit in commits)
        {
            if (Asserts.Enabled && !(commit.IsDeleted() == false))
                throw new InvalidOperationException("Commit [" + commit + "] was deleted already");
        }

        return true;
    }

    /// <summary>
    /// Revisits the <see cref="IndexDeletionPolicy"/> by calling its <see cref="IndexDeletionPolicy.OnCommit(IReadOnlyList{IndexCommit})"/> again with the known commits. This is useful in cases where
    /// a deletion policy which holds onto index commits is used. The application may know that some
    /// commits are not held by the deletion policy anymore and call <see cref="IndexWriter.DeleteUnusedFiles()"/>, which will attempt to delete the unused commits again.
    /// </summary>
    internal void RevisitPolicy()
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        if (infoStream.IsEnabled("IFD"))
        {
            infoStream.Message("IFD", "now revisitPolicy");
        }

        if (commits.Count > 0)
        {
            if (Asserts.Enabled && !AssertCommitsAreNotDeleted(commits))
                throw new InvalidOperationException("AssertCommitsAreNotDeleted(commits)");
            policy.OnCommit(commits);
            DeleteCommits();
        }
    }

    /// <summary>
    /// <para>
    /// For definition of "check point" see IndexWriter comments: "Clarification: Check Points (and
    /// commits)".
    /// </para>
    /// <para>
    /// Writer calls this when it has made a "consistent change" to the index, meaning new files are
    /// written to the index and the in-memory SegmentInfos have been modified to point to those files.
    /// </para>
    /// <para>
    /// This may or may not be a commit (segments_N may or may not have been written).
    /// </para>
    /// <para>
    /// We simply incref the files referenced by the new SegmentInfos and decref the files we had
    /// previously seen (if any).
    /// </para>
    /// <para>
    /// If this is a commit, we also call the policy to give it a chance to remove other commits. If
    /// any commits are removed, we decref their files as well.
    /// </para>
    /// </summary>
    public void Checkpoint(SegmentInfos segmentInfos, bool isCommit)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(writer))
            throw new InvalidOperationException("Thread.HoldsLock(writer)");
        long t0 = JavaSystem.NanoTime();
        if (infoStream.IsEnabled("IFD"))
        {
            infoStream.Message("IFD", "now checkpoint \"" + writer.SegString(writer.ToLiveInfos(segmentInfos)) + "\" [" + segmentInfos.Count() + " segments " + "; isCommit = " + isCommit + "]");
        }

        // Incref the files:
        IncRef(segmentInfos, isCommit);
        if (isCommit)
        {
            // Append to our commits list:
            commits.Add(new CommitPoint(commitsToDelete, directoryOrig, segmentInfos));
            // Tell policy so it can remove commits:
            if (Asserts.Enabled && !AssertCommitsAreNotDeleted(commits))
                throw new InvalidOperationException("AssertCommitsAreNotDeleted(commits)");
            policy.OnCommit(commits);
            // Decref files for commits that were deleted by the policy:
            DeleteCommits();
        }
        else
        {
            // DecRef old files from the last checkpoint, if any:
            try
            {
                DecRef(lastFiles);
            }
            finally
            {
                lastFiles.Clear();
            }

            // Save files so we can decr on next checkpoint/commit:
            lastFiles.AddAll(segmentInfos.Files(false));
        }

        if (infoStream.IsEnabled("IFD"))
        {
            long t1 = JavaSystem.NanoTime();
            infoStream.Message("IFD", TimeUnit.NANOSECONDS.ToMillis(t1 - t0) + " ms to checkpoint");
        }
    }

    private void LogInfo(FileDeleter.MsgType msgType, string msg)
    {
        if (msgType == FileDeleter.MsgType.REF)
        {
        }
        else
        {
            if (infoStream.IsEnabled("IFD"))
            {
                infoStream.Message("IFD", msg);
            }
        }
    }

    internal void IncRef(SegmentInfos segmentInfos, bool isCommit)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        // If this is a commit point, also incRef the
        // segments_N file:
        foreach (string fileName in segmentInfos.Files(isCommit))
        {
            fileDeleter.IncRef(fileName);
        }
    }

    internal void IncRef(ICollection<string> files)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        fileDeleter.IncRef(files);
    }

    /// <summary>
    /// Decrefs all provided files, even on exception; throws first exception hit, if any.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal void DecRef(ICollection<string> files)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        fileDeleter.DecRef(files);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal void DecRef(SegmentInfos segmentInfos)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        DecRef(segmentInfos.Files(false));
    }

    public bool Exists(string fileName)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        return fileDeleter.Exists(fileName);
    }

    /// <summary>
    /// Deletes the specified files, but only if they are new (have not yet been incref'd).
    /// </summary>
    internal void DeleteNewFiles(ICollection<string> files)
    {
        if (Asserts.Enabled && !Locked())
            throw new InvalidOperationException("Locked()");
        fileDeleter.DeleteFilesIfNoRef(files);
    }

    /// <summary>
    /// Holds details for each commit point. This class is also passed to the deletion policy. Note:
    /// this class has a natural ordering that is inconsistent with equals.
    /// </summary>
    private sealed class CommitPoint : IndexCommit
    {
        internal ICollection<string> files;
        internal string segmentsFileName;
        internal bool deleted;
        internal Directory directoryOrig;
        internal ICollection<CommitPoint> commitsToDelete;
        internal long generation;
        internal readonly IDictionary<string, string> userData;
        private readonly int segmentCount;
        public CommitPoint(ICollection<CommitPoint> commitsToDelete, Directory directoryOrig, SegmentInfos segmentInfos)
        {
            this.directoryOrig = directoryOrig;
            this.commitsToDelete = commitsToDelete;
            userData = segmentInfos.GetUserData();
            segmentsFileName = segmentInfos.GetSegmentsFileName();
            generation = segmentInfos.GetGeneration();
            files = Collections.UnmodifiableCollection(segmentInfos.Files(true));
            segmentCount = segmentInfos.Count();
        }

        public override string ToString()
        {
            return "IndexFileDeleter.CommitPoint(" + segmentsFileName + ")";
        }

        public override int GetSegmentCount()
        {
            return segmentCount;
        }

        public override string GetSegmentsFileName()
        {
            return segmentsFileName;
        }

        public override ICollection<string> GetFileNames()
        {
            return files;
        }

        public override Directory GetDirectory()
        {
            return directoryOrig;
        }

        public override long GetGeneration()
        {
            return generation;
        }

        public override IDictionary<string, string> GetUserData()
        {
            return userData;
        }

        /// <summary>
        /// Called only be the deletion policy, to remove this commit point from the index.
        /// </summary>
        public override void Delete()
        {
            if (!deleted)
            {
                deleted = true;
                commitsToDelete.Add(this);
            }
        }

        public override bool IsDeleted()
        {
            return deleted;
        }
    }
}
