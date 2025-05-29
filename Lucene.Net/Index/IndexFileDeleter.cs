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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
internal sealed class IndexFileDeleter : IDisposable
{
    /* Holds all commits (segments_N) currently in the index.
     * This will have just 1 commit if you are using the
     * default delete policy (KeepOnlyLastCommitDeletionPolicy).
     * Other policies may leave commit points live for longer
     * in which case this list would be longer than 1: */
    private IList<CommitPoint> commits = new List();
    /* Holds files we had incref'd from the previous
     * non-commit checkpoint: */
    private readonly IList<string> lastFiles = new List();
    /* Commits that the IndexDeletionPolicy have decided to delete: */
    private IList<CommitPoint> commitsToDelete = new List();
    private readonly InfoStream infoStream;
    // for commit point metadata
    private readonly Org.Apache.Lucene.Store.Directory directoryOrig;
    private readonly Org.Apache.Lucene.Store.Directory directory;
    private readonly IndexDeletionPolicy policy;
    internal readonly bool startingCommitDeleted;
    private SegmentInfos lastSegmentInfos;
    /// <summary>
    /// Change to true to see details of reference counts when infoStream is enabled
    /// </summary>
    public static bool VERBOSE_REF_COUNTS = false;
    private readonly FileDeleter fileDeleter;
    private readonly Org.Apache.Lucene.Index.IndexWriter writer;
    // called only from assert
    private bool Locked()
    {
        return writer == null || Thread.HoldsLock(writer);
    }

    /// <summary>
    /// Initialize the deleter: find all previous commits in the Directory, incref the files they
    /// reference, call the policy to let it delete commits. This will remove any files not referenced
    /// by any of the commits.
    /// </summary>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public IndexFileDeleter(string[] files, Org.Apache.Lucene.Store.Directory directoryOrig, Org.Apache.Lucene.Store.Directory directory, IndexDeletionPolicy policy, SegmentInfos segmentInfos, InfoStream infoStream, Org.Apache.Lucene.Index.IndexWriter writer, bool initialIndexExists, bool isReaderInit)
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
        this.fileDeleter = new FileDeleter(directory, this.LogInfo());
        // First pass: walk the files and initialize our ref
        // counts:
        CommitPoint currentCommitPoint = null;
        if (currentSegmentsFile != null)
        {
            Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
            foreach (string fileName in files)
            {
                m.Reset(fileName);
                if (!fileName.EndsWith("write.lock") && (m.Matches() || fileName.StartsWith(IndexFileNames.SEGMENTS) || fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS)))
                {
                    // Add this file to refCounts with initial count 0:
                    fileDeleter.InitRefCount(fileName);
                    if (fileName.StartsWith(IndexFileNames.SEGMENTS))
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
            catch (System.IO.IOException e)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("unable to read current segments_N file", currentSegmentsFile, e);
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
        Collection<string> relevantFiles = new HashSet(fileDeleter.GetAllFiles());
        HashSet<string> pendingDeletions = directoryOrig.GetPendingDeletions();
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
            if (fileName.StartsWith(IndexFileNames.SEGMENTS))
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
    internal static void InflateGens(SegmentInfos infos, Collection<string> files, InfoStream infoStream)
    {
        long maxSegmentGen = long.MinValue;
        long maxSegmentName = long.MinValue;
        // Confusingly, this is the union of liveDocs, field infos, doc values
        // (and maybe others, in the future) gens.  This is somewhat messy,
        // since it means DV updates will suddenly write to the next gen after
        // live docs' gen, for example, but we don't have the APIs to ask the
        // codec which file is which:
        Dictionary<string, long> maxPerSegmentGen = new Dictionary();
        foreach (string fileName in files)
        {
            if (fileName.Equals(IndexWriter.WRITE_LOCK_NAME))
            {
            }
            else if (fileName.StartsWith(IndexFileNames.SEGMENTS))
            {
                try
                {
                    maxSegmentGen = Math.Max(SegmentInfos.GenerationFromSegmentsFileName(fileName), maxSegmentGen);
                }
                catch (NumberFormatException ignore)
                {
                }
            }
            else if (fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS))
            {
                try
                {
                    maxSegmentGen = Math.Max(SegmentInfos.GenerationFromSegmentsFileName(fileName.Substring(8)), maxSegmentGen);
                }
                catch (NumberFormatException ignore)
                {
                }
            }
            else
            {
                string segmentName = IndexFileNames.ParseSegmentName(fileName);
                if (!(segmentName.StartsWith("_")))
                    Debug.Fail("wtf? file=" + fileName);
                if (fileName.ToLowerCase(Locale.ROOT).EndsWith(".tmp"))
                {
                    // A temp file: don't try to look at its gen
                    continue;
                }

                maxSegmentName = Math.Max(maxSegmentName, long.Parse(segmentName.Substring(1), Character.MAX_RADIX));
                long curGen = maxPerSegmentGen[segmentName];
                if (curGen == null)
                {
                    curGen = 0L;
                }

                try
                {
                    curGen = Math.Max(curGen, IndexFileNames.ParseGeneration(fileName));
                }
                catch (NumberFormatException ignore)
                {
                }

                maxPerSegmentGen.Put(segmentName, curGen);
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
            if (!(gen != null))
                Debug.Fail("gen!=null");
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
        catch (ObjectDisposedException ace)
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
                commits.Remove(size - 1);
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
        if (!(Locked()))
            Debug.Fail("Locked()");
        HashSet<string> toDelete = new HashSet();
        string[] files = directory.ListAll();
        Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
        for (int i = 0; i < files.Length; i++)
        {
            string fileName = files[i];
            m.Reset(fileName);
            if (!fileName.EndsWith("write.lock") && fileDeleter.Exists(fileName) == false && (m.Matches() || fileName.StartsWith(IndexFileNames.SEGMENTS) || fileName.StartsWith(IndexFileNames.PENDING_SEGMENTS)))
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
        if (!(Locked()))
            Debug.Fail("Locked()");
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

    internal bool AssertCommitsAreNotDeleted(IList<CommitPoint> commits)
    {
        foreach (CommitPoint commit in commits)
        {
            if (!(commit.IsDeleted() == false))
                Debug.Fail("Commit [" + commit + "] was deleted already");
        }

        return true;
    }

    /// <summary>
    /// Revisits the {@link IndexDeletionPolicy} by calling its {@link
    /// IndexDeletionPolicy#onCommit(List)} again with the known commits. This is useful in cases where
    /// a deletion policy which holds onto index commits is used. The application may know that some
    /// commits are not held by the deletion policy anymore and call {@link
    /// IndexWriter#deleteUnusedFiles()}, which will attempt to delete the unused commits again.
    /// </summary>
    internal void RevisitPolicy()
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        if (infoStream.IsEnabled("IFD"))
        {
            infoStream.Message("IFD", "now revisitPolicy");
        }

        if (commits.Count > 0)
        {
            if (!(AssertCommitsAreNotDeleted(commits)))
                Debug.Fail("AssertCommitsAreNotDeleted(commits)");
            policy.OnCommit(commits);
            DeleteCommits();
        }
    }

    /// <summary>
    /// For definition of "check point" see IndexWriter comments: "Clarification: Check Points (and
    /// commits)".
    /// 
    /// <p>Writer calls this when it has made a "consistent change" to the index, meaning new files are
    /// written to the index and the in-memory SegmentInfos have been modified to point to those files.
    /// 
    /// <p>This may or may not be a commit (segments_N may or may not have been written).
    /// 
    /// <p>We simply incref the files referenced by the new SegmentInfos and decref the files we had
    /// previously seen (if any).
    /// 
    /// <p>If this is a commit, we also call the policy to give it a chance to remove other commits. If
    /// any commits are removed, we decref their files as well.
    /// </summary>
    public void Checkpoint(SegmentInfos segmentInfos, bool isCommit)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        if (!(Thread.HoldsLock(writer)))
            Debug.Fail("Thread.HoldsLock(writer)");
        long t0 = System.NanoTime();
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
            if (!(AssertCommitsAreNotDeleted(commits)))
                Debug.Fail("AssertCommitsAreNotDeleted(commits)");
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
            long t1 = System.NanoTime();
            infoStream.Message("IFD", TimeUnit.NANOSECONDS.ToMillis(t1 - t0) + " ms to checkpoint");
        }
    }

    private void LogInfo(FileDeleter.MsgType msgType, string msg)
    {
        if (msgType == FileDeleter.MsgType.REF && VERBOSE_REF_COUNTS == false)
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
        if (!(Locked()))
            Debug.Fail("Locked()");
        // If this is a commit point, also incRef the
        // segments_N file:
        foreach (string fileName in segmentInfos.Files(isCommit))
        {
            fileDeleter.IncRef(fileName);
        }
    }

    internal void IncRef(Collection<string> files)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        fileDeleter.IncRef(files);
    }

    /// <summary>
    /// Decrefs all provided files, even on exception; throws first exception hit, if any.
    /// </summary>
    internal void DecRef(Collection<string> files)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        fileDeleter.DecRef(files);
    }

    internal void DecRef(SegmentInfos segmentInfos)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        DecRef(segmentInfos.Files(false));
    }

    public bool Exists(string fileName)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        return fileDeleter.Exists(fileName);
    }

    /// <summary>
    /// Deletes the specified files, but only if they are new (have not yet been incref'd).
    /// </summary>
    internal void DeleteNewFiles(Collection<string> files)
    {
        if (!(Locked()))
            Debug.Fail("Locked()");
        fileDeleter.DeleteFilesIfNoRef(files);
    }

    /// <summary>
    /// Holds details for each commit point. This class is also passed to the deletion policy. Note:
    /// this class has a natural ordering that is inconsistent with equals.
    /// </summary>
    private sealed class CommitPoint : IndexCommit
    {
        internal Collection<string> files;
        internal string segmentsFileName;
        internal bool deleted;
        internal Org.Apache.Lucene.Store.Directory directoryOrig;
        internal Collection<CommitPoint> commitsToDelete;
        internal long generation;
        internal readonly Dictionary<string, string> userData;
        private readonly int segmentCount;
        public CommitPoint(Collection<CommitPoint> commitsToDelete, Org.Apache.Lucene.Store.Directory directoryOrig, SegmentInfos segmentInfos)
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

        public override Collection<string> GetFileNames()
        {
            return files;
        }

        public override Org.Apache.Lucene.Store.Directory GetDirectory()
        {
            return directoryOrig;
        }

        public override long GetGeneration()
        {
            return generation;
        }

        public override Dictionary<string, string> GetUserData()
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
