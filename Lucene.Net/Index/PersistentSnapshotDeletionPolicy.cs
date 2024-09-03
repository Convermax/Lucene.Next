using Org.Apache.Lucene.Codecs;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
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
public class PersistentSnapshotDeletionPolicy : SnapshotDeletionPolicy
{
    /// <summary>
    /// Prefix used for the save file.
    /// </summary>
    public static readonly string SNAPSHOTS_PREFIX = "snapshots_";
    private static readonly int VERSION_START = 0;
    private static readonly int VERSION_CURRENT = VERSION_START;
    private static readonly string CODEC_NAME = "snapshots";
    // The index writer which maintains the snapshots metadata
    private long nextWriteGen;
    private readonly Org.Apache.Lucene.Store.Directory dir;
    /// <summary>
    /// {@link PersistentSnapshotDeletionPolicy} wraps another {@link IndexDeletionPolicy} to enable
    /// flexible snapshotting, passing {@link OpenMode#CREATE_OR_APPEND} by default.
    /// </summary>
    /// <param name = "primary">the {@link IndexDeletionPolicy} that is used on non-snapshotted commits.
    ///     Snapshotted commits, by definition, are not deleted until explicitly released via {@link
    ///     #release}.</param>
    /// <param name = "dir">the {@link Directory} which will be used to persist the snapshots information.</param>
    public PersistentSnapshotDeletionPolicy(IndexDeletionPolicy primary, Org.Apache.Lucene.Store.Directory dir) : this(primary, dir, OpenMode.CREATE_OR_APPEND)
    {
    }

    /// <summary>
    /// {@link PersistentSnapshotDeletionPolicy} wraps another {@link IndexDeletionPolicy} to enable
    /// flexible snapshotting.
    /// </summary>
    /// <param name = "primary">the {@link IndexDeletionPolicy} that is used on non-snapshotted commits.
    ///     Snapshotted commits, by definition, are not deleted until explicitly released via {@link
    ///     #release}.</param>
    /// <param name = "dir">the {@link Directory} which will be used to persist the snapshots information.</param>
    /// <param name = "mode">specifies whether a new index should be created, deleting all existing snapshots
    ///     information (immediately), or open an existing index, initializing the class with the
    ///     snapshots information.</param>
    public PersistentSnapshotDeletionPolicy(IndexDeletionPolicy primary, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig.OpenMode mode) : base(primary)
    {
        this.dir = dir;
        if (mode == OpenMode.CREATE)
        {
            ClearPriorSnapshots();
        }

        LoadPriorSnapshots();
        if (mode == OpenMode.APPEND && nextWriteGen == 0)
        {
            throw new InvalidOperationException("no snapshots stored in this directory");
        }
    }

    /// <summary>
    /// Snapshots the last commit. Once this method returns, the snapshot information is persisted in
    /// the directory.
    /// </summary>
    /// <remarks>@seeSnapshotDeletionPolicy#snapshot</remarks>
    public override IndexCommit Snapshot()
    {
        lock (this)
        {
            IndexCommit ic = base.Snapshot();
            bool success = false;
            try
            {
                Persist();
                success = true;
            }
            finally
            {
                if (!success)
                {
                    try
                    {
                        base.Release(ic);
                    }
                    catch (Exception e)
                    {
                    }
                }
            }

            return ic;
        }
    }

    /// <summary>
    /// Deletes a snapshotted commit. Once this method returns, the snapshot information is persisted
    /// in the directory.
    /// </summary>
    /// <remarks>@seeSnapshotDeletionPolicy#release</remarks>
    public override void Release(IndexCommit commit)
    {
        lock (this)
        {
            base.Release(commit);
            bool success = false;
            try
            {
                Persist();
                success = true;
            }
            finally
            {
                if (!success)
                {
                    try
                    {
                        IncRef(commit);
                    }
                    catch (Exception e)
                    {
                    }
                }
            }
        }
    }

    /// <summary>
    /// Deletes a snapshotted commit by generation. Once this method returns, the snapshot information
    /// is persisted in the directory.
    /// </summary>
    /// <remarks>
    /// @seeIndexCommit#getGeneration
    /// @seeSnapshotDeletionPolicy#release
    /// </remarks>
    public virtual void Release(long gen)
    {
        lock (this)
        {
            base.ReleaseGen(gen);
            Persist();
        }
    }

    private void Persist()
    {
        lock (this)
        {
            string fileName = SNAPSHOTS_PREFIX + nextWriteGen;
            bool success = false;
            try
            {
                using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
                {
                    CodecUtil.WriteHeader(@out, CODEC_NAME, VERSION_CURRENT);
                    @out.WriteVInt(refCounts.Count);
                    foreach (Org.Apache.Lucene.Util.BaseSortTestCase.Entry<long, int> ent in refCounts.EntrySet())
                    {
                        @out.WriteVLong(ent.GetKey());
                        @out.WriteVInt(ent.GetValue());
                    }

                    success = true;
                }
            }
            finally
            {
                if (!success)
                {
                    IOUtils.DeleteFilesIgnoringExceptions(dir, fileName);
                }
            }

            dir.Sync(Collections.SingletonList(fileName));
            if (nextWriteGen > 0)
            {
                string lastSaveFile = SNAPSHOTS_PREFIX + (nextWriteGen - 1);
                // exception OK: likely it didn't exist
                IOUtils.DeleteFilesIgnoringExceptions(dir, lastSaveFile);
            }

            nextWriteGen++;
        }
    }

    private void ClearPriorSnapshots()
    {
        lock (this)
        {
            foreach (string file in dir.ListAll())
            {
                if (file.StartsWith(SNAPSHOTS_PREFIX))
                {
                    dir.DeleteFile(file);
                }
            }
        }
    }

    /// <summary>
    /// Returns the file name the snapshots are currently saved to, or null if no snapshots have been
    /// saved.
    /// </summary>
    public virtual string GetLastSaveFile()
    {
        if (nextWriteGen == 0)
        {
            return null;
        }
        else
        {
            return SNAPSHOTS_PREFIX + (nextWriteGen - 1);
        }
    }

    /// <summary>
    /// Reads the snapshots information from the given {@link Directory}. This method can be used if
    /// the snapshots information is needed, however you cannot instantiate the deletion policy
    /// (because e.g., some other process keeps a lock on the snapshots directory).
    /// </summary>
    private void LoadPriorSnapshots()
    {
        lock (this)
        {
            long genLoaded = -1;
            System.IO.IOException ioe = null;
            IList<string> snapshotFiles = new List();
            foreach (string file in dir.ListAll())
            {
                if (file.StartsWith(SNAPSHOTS_PREFIX))
                {
                    long gen = long.Parse(file.Substring(SNAPSHOTS_PREFIX.Length()));
                    if (genLoaded == -1 || gen > genLoaded)
                    {
                        snapshotFiles.Add(file);
                        Dictionary<long, int> m = new Dictionary();
                        IndexInput @in = dir.OpenInput(file, IOContext.DEFAULT);
                        try
                        {
                            CodecUtil.CheckHeader(@in, CODEC_NAME, VERSION_START, VERSION_START);
                            int count = @in.ReadVInt();
                            for (int i = 0; i < count; i++)
                            {
                                long commitGen = @in.ReadVLong();
                                int refCount = @in.ReadVInt();
                                m.Put(commitGen, refCount);
                            }
                        }
                        catch (System.IO.IOException ioe2)
                        {
                            // Save first exception & throw in the end
                            if (ioe == null)
                            {
                                ioe = ioe2;
                            }
                        }
                        finally
                        {
                            @in.Dispose();
                        }

                        genLoaded = gen;
                        refCounts.Clear();
                        refCounts.PutAll(m);
                    }
                }
            }

            if (genLoaded == -1)
            {
                // Nothing was loaded...
                if (ioe != null)
                {
                    // ... not for lack of trying:
                    throw ioe;
                }
            }
            else
            {
                if (snapshotFiles.Count > 1)
                {
                    // Remove any broken / old snapshot files:
                    string curFileName = SNAPSHOTS_PREFIX + genLoaded;
                    foreach (string file in snapshotFiles)
                    {
                        if (!curFileName.Equals(file))
                        {
                            IOUtils.DeleteFilesIgnoringExceptions(dir, file);
                        }
                    }
                }

                nextWriteGen = 1 + genLoaded;
            }
        }
    }
}