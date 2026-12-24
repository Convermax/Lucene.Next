using System.Globalization;
using System.Runtime.CompilerServices;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A <see cref="SnapshotDeletionPolicy"/> which adds a persistence layer so that snapshots can be
/// maintained across the life of an application. The snapshots are persisted in a <see cref="Directory"/>
/// and are committed as soon as <c>Snapshot()</c> or <c>Release(IndexCommit)</c> is called.
/// </para>
/// <para>
/// <b>NOTE:</b> Sharing <see cref="PersistentSnapshotDeletionPolicy"/>s that write to the same
/// directory across <see cref="IndexWriter"/>s will corrupt snapshots. You should make sure every <see cref="IndexWriter"/> has its own <see cref="PersistentSnapshotDeletionPolicy"/> and that they all write to a
/// different <see cref="Directory"/>. It is OK to use the same Directory that holds the index.
/// </para>
/// <para>
/// This class adds a <c>Release(long)</c> method to release commits from a previous snapshot's
/// <see cref="IndexCommit.GetGeneration"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    private readonly Directory dir;
    /// <summary>
    /// <see cref="Lucene.Index.PersistentSnapshotDeletionPolicy"/> wraps another <see cref="IndexDeletionPolicy"/> to enable
    /// flexible snapshotting, passing <c>OpenMode.CREATE_OR_APPEND</c> by default.
    /// </summary>
    /// <param name="primary">the <see cref="IndexDeletionPolicy"/> that is used on non-snapshotted commits.
    ///     Snapshotted commits, by definition, are not deleted until explicitly released via <see cref="Release(long)"/>.</param>
    /// <param name="dir">the <see cref="Directory"/> which will be used to persist the snapshots information.</param>
    public PersistentSnapshotDeletionPolicy(IndexDeletionPolicy primary, Directory dir) : this(primary, dir, OpenMode.CREATE_OR_APPEND)
    {
    }

    /// <summary>
    /// <see cref="Lucene.Index.PersistentSnapshotDeletionPolicy"/> wraps another <see cref="IndexDeletionPolicy"/> to enable
    /// flexible snapshotting.
    /// </summary>
    /// <param name="primary">the <see cref="IndexDeletionPolicy"/> that is used on non-snapshotted commits.
    ///     Snapshotted commits, by definition, are not deleted until explicitly released via <see cref="Release(long)"/>.</param>
    /// <param name="dir">the <see cref="Directory"/> which will be used to persist the snapshots information.</param>
    /// <param name="mode">specifies whether a new index should be created, deleting all existing snapshots
    ///     information (immediately), or open an existing index, initializing the class with the
    ///     snapshots information.</param>
    public PersistentSnapshotDeletionPolicy(IndexDeletionPolicy primary, Directory dir, IndexWriterConfig.OpenMode mode) : base(primary)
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
    /// <seealso cref="SnapshotDeletionPolicy.Snapshot"/>
    public override IndexCommit Snapshot()
    {
        lock (this)
        {
            IndexCommit ic = base.Snapshot();
            try
            {
                Persist();
            }
            catch (Exception t)
            {
                try
                {
                    base.Release(ic);
                }
                catch (Exception e)
                {
                    t.AddSuppressed(e);
                }

                throw;
            }

            return ic;
        }
    }

    /// <summary>
    /// Deletes a snapshotted commit. Once this method returns, the snapshot information is persisted
    /// in the directory.
    /// </summary>
    /// <seealso cref="SnapshotDeletionPolicy.Release"/>
    public override void Release(IndexCommit commit)
    {
        lock (this)
        {
            base.Release(commit);
            try
            {
                Persist();
            }
            catch (Exception t)
            {
                try
                {
                    IncRef(commit);
                }
                catch (Exception e)
                {
                    t.AddSuppressed(e);
                }

                throw;
            }
        }
    }

    /// <summary>
    /// Deletes a snapshotted commit by generation. Once this method returns, the snapshot information
    /// is persisted in the directory.
    /// </summary>
    /// <seealso cref="IndexCommit.GetGeneration"/>
    /// <seealso cref="SnapshotDeletionPolicy.Release"/>
    public virtual void Release(long gen)
    {
        lock (this)
        {
            base.ReleaseGen(gen);
            Persist();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private void Persist()
    {
        lock (this)
        {
            string fileName = SNAPSHOTS_PREFIX + nextWriteGen;
            try
            {
                using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
                {
                    CodecUtil.WriteHeader(@out, CODEC_NAME, VERSION_CURRENT);
                    @out.WriteVInt(refCounts.Count);
                    foreach (KeyValuePair<long, int> ent in refCounts.EntrySet())
                    {
                        @out.WriteVLong(ent.GetKey());
                        @out.WriteVInt(ent.GetValue());
                    }
                }
            }
            catch (Exception t)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, dir, fileName);
                throw;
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
                if (file.StartsWith(SNAPSHOTS_PREFIX, StringComparison.Ordinal))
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
    /// Reads the snapshots information from the given <see cref="Directory"/>. This method can be used if
    /// the snapshots information is needed, however you cannot instantiate the deletion policy
    /// (because e.g., some other process keeps a lock on the snapshots directory).
    /// </summary>
    private void LoadPriorSnapshots()
    {
        lock (this)
        {
            long genLoaded = -1;
            IOException ioe = null;
            IList<string> snapshotFiles = new List<string>();
            foreach (string file in dir.ListAll())
            {
                if (file.StartsWith(SNAPSHOTS_PREFIX, StringComparison.Ordinal))
                {
                    long gen = long.Parse(file.Substring(SNAPSHOTS_PREFIX.Length), CultureInfo.InvariantCulture);
                    if (genLoaded == -1 || gen > genLoaded)
                    {
                        snapshotFiles.Add(file);
                        Dictionary<long, int> m = new Dictionary<long, int>();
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
                        catch (IOException ioe2)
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
                        refCounts.PutAll(m.ToDictionary(kv => kv.Key, kv => kv.Value));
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
