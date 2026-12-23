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
internal sealed class ReaderPool : IDisposable
{
    private readonly Dictionary<SegmentCommitInfo, ReadersAndUpdates> readerMap = new Dictionary<SegmentCommitInfo, ReadersAndUpdates>();
    private readonly Lucene.Store.Directory directory;
    private readonly Lucene.Store.Directory originalDirectory;
    private readonly FieldInfos.FieldNumbers fieldNumbers;
    private readonly LongSupplier completedDelGenSupplier;
    private readonly InfoStream infoStream;
    private readonly SegmentInfos segmentInfos;
    private readonly string softDeletesField;
    private readonly LiveIndexWriterConfig config;
    // This is a "write once" variable (like the organic dye
    // on a DVD-R that may or may not be heated by a laser and
    // then cooled to permanently record the event): it's
    // false, by default until {@link #enableReaderPooling()}
    // is called for the first time,
    // at which point it's switched to true and never changes
    // back to false.  Once this is true, we hold open and
    // reuse SegmentReader instances internally for applying
    // deletes, doing merges, and reopening near real-time
    // readers.
    // in practice this should be called once the readers are likely
    // to be needed and reused ie if IndexWriter#getReader is called.
    private volatile bool poolReaders;
    private readonly AtomicBoolean closed = new AtomicBoolean(false);
    internal ReaderPool(Lucene.Store.Directory directory, Lucene.Store.Directory originalDirectory, SegmentInfos segmentInfos, FieldInfos.FieldNumbers fieldNumbers, LongSupplier completedDelGenSupplier, InfoStream infoStream, string softDeletesField, StandardDirectoryReader reader, LiveIndexWriterConfig config)
    {
        this.directory = directory;
        this.originalDirectory = originalDirectory;
        this.segmentInfos = segmentInfos;
        this.fieldNumbers = fieldNumbers;
        this.completedDelGenSupplier = completedDelGenSupplier;
        this.infoStream = infoStream;
        this.softDeletesField = softDeletesField;
        this.config = config;
        if (reader != null)
        {
            // Pre-enroll all segment readers into the reader pool; this is necessary so
            // any in-memory NRT live docs are correctly carried over, and so NRT readers
            // pulled from this IW share the same segment reader:
            IList<LeafReaderContext> leaves = reader.Leaves();
            if (Asserts.Enabled && !(segmentInfos.Count() == leaves.Count()))
                throw new InvalidOperationException("segmentInfos.Count==leaves.Count");
            for (int i = 0; i < leaves.Count; i++)
            {
                LeafReaderContext leaf = leaves[i];
                SegmentReader segReader = (SegmentReader)(leaf.Reader());
                SegmentReader newReader = new SegmentReader(segmentInfos.Info(i), segReader, segReader.GetLiveDocs(), segReader.GetHardLiveDocs(), segReader.NumDocs(), true);
                readerMap.Put(newReader.GetOriginalSegmentInfo(), new ReadersAndUpdates(segmentInfos.GetIndexCreatedVersionMajor(), newReader, NewPendingDeletes(newReader, newReader.GetOriginalSegmentInfo()), config));
            }
        }
    }

    /// <summary>
    /// Asserts this info still exists in IW's segment infos
    /// </summary>
    internal bool AssertInfoIsLive(SegmentCommitInfo info)
    {
        lock (this)
        {
            int idx = segmentInfos.IndexOf(info);
            if (Asserts.Enabled && !(idx != -1))
                throw new InvalidOperationException("info=" + info + " isn't live");
            if (Asserts.Enabled && !(segmentInfos.Info(idx) == info))
                throw new InvalidOperationException("info=" + info + " doesn't match live info in segmentInfos");
            return true;
        }
    }

    /// <summary>
    /// Drops reader for the given {@link SegmentCommitInfo} if it's pooled
    /// </summary>
    /// <returns><code>true</code> if a reader is pooled</returns>
    internal bool Drop(SegmentCommitInfo info)
    {
        lock (this)
        {
            ReadersAndUpdates? rld = readerMap.GetValueOrDefault(info);
            if (rld != null)
            {
                if (Asserts.Enabled && !(info == rld.info))
                    throw new InvalidOperationException("info==rld.info");
                readerMap.Remove(info);
                rld.DropReaders();
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Returns the sum of the ram used by all the buffered readers and updates in MB
    /// </summary>
    internal long RamBytesUsed()
    {
        lock (this)
        {
            long bytes = 0;
            foreach (ReadersAndUpdates rld in readerMap.Values())
            {
                bytes += rld.ramBytesUsed.Get();
            }

            return bytes;
        }
    }

    /// <summary>
    /// Returns <code>true</code> iff any of the buffered readers and updates has at least one pending
    /// delete
    /// </summary>
    internal bool AnyDeletions()
    {
        lock (this)
        {
            foreach (ReadersAndUpdates rld in readerMap.Values())
            {
                if (rld.GetDelCount() > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Enables reader pooling for this pool. This should be called once the readers in this pool are
    /// shared with an outside resource like an NRT reader. Once reader pooling is enabled a {@link
    /// ReadersAndUpdates} will be kept around in the reader pool on calling {@link
    /// #release(ReadersAndUpdates, boolean)} until the segment get dropped via calls to {@link
    /// #drop(SegmentCommitInfo)} or {@link #dropAll()} or {@link #close()}. Reader pooling is disabled
    /// upon construction but can't be disabled again once it's enabled.
    /// </summary>
    internal void EnableReaderPooling()
    {
        poolReaders = true;
    }

    internal bool IsReaderPoolingEnabled()
    {
        return poolReaders;
    }

    /// <summary>
    /// Releases the {@link ReadersAndUpdates}. This should only be called if the {@link
    /// #get(SegmentCommitInfo, boolean)} is called with the 'create' parameter set to true.
    /// </summary>
    /// <returns><code>true</code> if any files were written by this release call.</returns>
    internal bool Release(ReadersAndUpdates rld, bool assertInfoLive)
    {
        lock (this)
        {
            bool changed = false;
            // Matches incRef in get:
            rld.DecRef();
            if (rld.RefCount() == 0)
            {
                // This happens if the segment was just merged away,
                // while a buffered deletes packet was still applying deletes/updates to it.
                if (Asserts.Enabled && !(readerMap.ContainsKey(rld.info) == false))
                    throw new InvalidOperationException("seg=" + rld.info + " has refCount 0 but still unexpectedly exists in the reader pool");
            }
            else
            {
                // Pool still holds a ref:
                if (Asserts.Enabled && !(rld.RefCount() > 0))
                    throw new InvalidOperationException("refCount=" + rld.RefCount() + " reader=" + rld.info);
                if (poolReaders == false && rld.RefCount() == 1 && readerMap.ContainsKey(rld.info))
                {
                    // This is the last ref to this RLD, and we're not
                    // pooling, so remove it:
                    if (rld.WriteLiveDocs(directory))
                    {
                        // Make sure we only write del docs for a live segment:
                        if (Asserts.Enabled && !(assertInfoLive == false || AssertInfoIsLive(rld.info)))
                            throw new InvalidOperationException("assertInfoLive==false||AssertInfoIsLive(rld.info)");
                        // Must checkpoint because we just
                        // created new _X_N.del and field updates files;
                        // don't call IW.checkpoint because that also
                        // increments SIS.version, which we do not want to
                        // do here: it was done previously (after we
                        // invoked BDS.applyDeletes), whereas here all we
                        // did was move the state to disk:
                        changed = true;
                    }

                    if (rld.WriteFieldUpdates(directory, fieldNumbers, completedDelGenSupplier(), infoStream))
                    {
                        changed = true;
                    }

                    if (rld.GetNumDVUpdates() == 0)
                    {
                        rld.DropReaders();
                        readerMap.Remove(rld.info);
                    }
                    else
                    {
                    }
                }
            }

            return changed;
        }
    }

    public void Dispose()
    {
        lock (this)
        {
            if (closed.CompareAndSet(false, true))
            {
                DropAll();
            }
        }
    }

    /// <summary>
    /// Writes all doc values updates to disk if there are any.
    /// </summary>
    /// <returns><code>true</code> iff any files where written</returns>
    internal bool WriteAllDocValuesUpdates()
    {
        ICollection<ReadersAndUpdates> copy;
        lock (this)
        {
            // this needs to be protected by the reader pool lock otherwise we hit
            // ConcurrentModificationException
            copy = new HashSet<ReadersAndUpdates>(readerMap.Values());
        }

        bool any = false;
        foreach (ReadersAndUpdates rld in copy)
        {
            any |= rld.WriteFieldUpdates(directory, fieldNumbers, completedDelGenSupplier(), infoStream);
        }

        return any;
    }

    /// <summary>
    /// Writes all doc values updates to disk if there are any.
    /// </summary>
    /// <returns><code>true</code> iff any files where written</returns>
    internal bool WriteDocValuesUpdatesForMerge(IList<SegmentCommitInfo> infos)
    {
        bool any = false;
        foreach (SegmentCommitInfo info in infos)
        {
            ReadersAndUpdates rld = Get(info, false);
            if (rld != null)
            {
                any |= rld.WriteFieldUpdates(directory, fieldNumbers, completedDelGenSupplier(), infoStream);
            }
        }

        return any;
    }

    /// <summary>
    /// Returns a list of all currently maintained ReadersAndUpdates sorted by their ram consumption
    /// largest to smallest. This list can also contain readers that don't consume any ram at this
    /// point i.e. don't have any updates buffered.
    /// </summary>
    internal IList<ReadersAndUpdates> GetReadersByRam()
    {
        lock (this)
        {
            List<RamRecordingHolder> readersByRam;
            lock (this)
            {
                if (readerMap.IsEmpty())
                {
                    return Collections.EmptyList<ReadersAndUpdates>();
                }

                readersByRam = new List<RamRecordingHolder>(readerMap.Count);
                foreach (ReadersAndUpdates rld in readerMap.Values())
                {
                    // we have to record the RAM usage once and then sort
                    // since the RAM usage can change concurrently and that will confuse the sort or hit an
                    // assertion
                    // the we can acquire here is not enough we would need to lock all ReadersAndUpdates to make
                    // sure it doesn't change
                    readersByRam.Add(new RamRecordingHolder(rld));
                }
            }

            // Sort this outside of the lock by largest ramBytesUsed:
            CollectionUtil.IntroSort(readersByRam,WrapperUtils.Create<RamRecordingHolder>((a, b) => b.ramBytesUsed.CompareTo(a.ramBytesUsed)));
            return readersByRam.Stream().Map(((h) => h.updates)).ToList();
        }
    }

    internal class RamRecordingHolder
    {
        internal readonly ReadersAndUpdates updates;
        internal readonly long ramBytesUsed;
        internal RamRecordingHolder(ReadersAndUpdates updates)
        {
            this.updates = updates;
            this.ramBytesUsed = updates.ramBytesUsed.Get();
        }
    }

    /// <summary>
    /// Remove all our references to readers, and commits any pending changes.
    /// </summary>
    internal void DropAll()
    {
        lock (this)
        {
            Exception priorE = null;
            IEnumerator<KeyValuePair<SegmentCommitInfo, ReadersAndUpdates>> it = readerMap.EntrySet().GetEnumerator();
            while (it.MoveNext())
            {
                ReadersAndUpdates rld = it.Current.GetValue();
                // Important to remove as-we-go, not with .clear()
                // in the end, in case we hit an exception;
                // otherwise we could over-decref if close() is
                // called again:
                //it.Remove();
                // NOTE: it is allowed that these decRefs do not
                // actually close the SRs; this happens when a
                // near real-time reader is kept open after the
                // IndexWriter instance is closed:
                try
                {
                    rld.DropReaders();
                }
                catch (Exception t)
                {
                    priorE = IOUtils.UseOrSuppress(priorE, t);
                }
            }
            readerMap.Clear();

            if (Asserts.Enabled && !(readerMap.IsEmpty()))
                throw new InvalidOperationException("readerMap.IsEmpty()");
            if (priorE != null)
            {
                throw IOUtils.RethrowAlways(priorE);
            }
        }
    }

    /// <summary>
    /// Commit live docs changes for the segment readers for the provided infos.
    /// </summary>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    internal bool Commit(SegmentInfos infos)
    {
        lock (this)
        {
            bool atLeastOneChange = false;
            foreach (SegmentCommitInfo info in infos)
            {
                ReadersAndUpdates? rld = readerMap.GetValueOrDefault(info);
                if (rld != null)
                {
                    if (Asserts.Enabled && !(rld.info == info))
                        throw new InvalidOperationException("rld.info==info");
                    bool changed = rld.WriteLiveDocs(directory);
                    changed |= rld.WriteFieldUpdates(directory, fieldNumbers, completedDelGenSupplier(), infoStream);
                    if (changed)
                    {
                        // Make sure we only write del docs for a live segment:
                        if (Asserts.Enabled && !(AssertInfoIsLive(info)))
                            throw new InvalidOperationException("AssertInfoIsLive(info)");
                        // Must checkpoint because we just
                        // created new _X_N.del and field updates files;
                        // don't call IW.checkpoint because that also
                        // increments SIS.version, which we do not want to
                        // do here: it was done previously (after we
                        // invoked BDS.applyDeletes), whereas here all we
                        // did was move the state to disk:
                        atLeastOneChange = true;
                    }
                }
            }

            return atLeastOneChange;
        }
    }

    /// <summary>
    /// Returns <code>true</code> iff there are any buffered doc values updates. Otherwise <code>false
    /// </code>.
    /// </summary>
    internal bool AnyDocValuesChanges()
    {
        lock (this)
        {
            foreach (ReadersAndUpdates rld in readerMap.Values())
            {
                // NOTE: we don't check for pending deletes because deletes carry over in RAM to NRT readers
                if (rld.GetNumDVUpdates() != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Obtain a ReadersAndLiveDocs instance from the readerPool. If create is true, you must later
    /// call {@link #release(ReadersAndUpdates, boolean)}.
    /// </summary>
    internal ReadersAndUpdates? Get(SegmentCommitInfo info, bool create)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(info.info.dir == originalDirectory))
                throw new InvalidOperationException("info.dir=" + info.info.dir + " vs " + originalDirectory);
            if (closed.Get())
            {
                if (Asserts.Enabled && !(readerMap.IsEmpty()))
                    throw new InvalidOperationException("Reader map is not empty: " + readerMap);
                throw new ObjectDisposedException("ReaderPool is already closed");
            }

            ReadersAndUpdates? rld = readerMap.GetValueOrDefault(info);
            if (rld == null)
            {
                if (create == false)
                {
                    return null;
                }

                rld = new ReadersAndUpdates(segmentInfos.GetIndexCreatedVersionMajor(), info, NewPendingDeletes(info), config);
                // Steal initial reference:
                readerMap.Put(info, rld);
            }
            else
            {
                if (Asserts.Enabled && !(rld.info == info))
                    throw new InvalidOperationException("rld.info=" + rld.info + " info=" + info + " isLive?=" + AssertInfoIsLive(rld.info) + " vs " + AssertInfoIsLive(info));
            }

            if (create)
            {
                // Return ref to caller:
                rld.IncRef();
            }

            if (Asserts.Enabled && !(NoDups()))
                throw new InvalidOperationException("NoDups()");
            return rld;
        }
    }

    private PendingDeletes NewPendingDeletes(SegmentCommitInfo info)
    {
        return softDeletesField == null ? new PendingDeletes(info) : new PendingSoftDeletes(softDeletesField, info);
    }

    private PendingDeletes NewPendingDeletes(SegmentReader reader, SegmentCommitInfo info)
    {
        return softDeletesField == null ? new PendingDeletes(reader, info) : new PendingSoftDeletes(softDeletesField, reader, info);
    }

    // Make sure that every segment appears only once in the
    // pool:
    private bool NoDups()
    {
        HashSet<string> seen = new HashSet<string>();
        foreach (SegmentCommitInfo info in readerMap.KeySet())
        {
            if (Asserts.Enabled && !(!seen.Contains(info.info.name)))
                throw new InvalidOperationException("seen twice: " + info.info.name);
            seen.Add(info.info.name);
        }

        return true;
    }
}
