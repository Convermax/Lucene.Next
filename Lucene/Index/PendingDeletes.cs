using System.Text;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This class handles accounting and applying pending deletes for live segment readers
/// </summary>
public class PendingDeletes
{
    internal readonly SegmentCommitInfo info;
    // Read-only live docs, null until live docs are initialized or if all docs are alive
    private IBits liveDocs;
    // Writable live docs, null if this instance is not ready to accept writes, in which
    // case getMutableBits needs to be called
    private FixedBitSet writableLiveDocs;
    protected internal int pendingDeleteCount;
    internal bool liveDocsInitialized;
    internal PendingDeletes(SegmentReader reader, SegmentCommitInfo info) : this(info, reader.GetLiveDocs(), true)
    {
        pendingDeleteCount = reader.NumDeletedDocs() - info.GetDelCount();
    }

    internal PendingDeletes(SegmentCommitInfo info) : this(info, null, info.HasDeletions() == false)
    {
    }

    internal PendingDeletes(SegmentCommitInfo info, IBits liveDocs, bool liveDocsInitialized)
    {
        this.info = info;
        this.liveDocs = liveDocs;
        pendingDeleteCount = 0;
        this.liveDocsInitialized = liveDocsInitialized;
    }

    protected virtual FixedBitSet GetMutableBits()
    {
        // if we pull mutable bits but we haven't been initialized something is completely off.
        // this means we receive deletes without having the bitset that is on-disk ready to be cloned
        if (Asserts.Enabled && !liveDocsInitialized)
            throw new InvalidOperationException("can't delete if liveDocs are not initialized");
        if (writableLiveDocs == null)
        {
            // Copy on write: this means we've cloned a
            // SegmentReader sharing the current liveDocs
            // instance; must now make a private clone so we can
            // change it:
            if (liveDocs != null)
            {
                writableLiveDocs = FixedBitSet.CopyOf(liveDocs);
            }
            else
            {
                writableLiveDocs = new FixedBitSet(info.info.MaxDoc());
                writableLiveDocs.Set(0, info.info.MaxDoc());
            }

            liveDocs = writableLiveDocs.AsReadOnlyBits();
        }

        return writableLiveDocs;
    }

    /// <summary>
    /// Marks a document as deleted in this segment and return true if a document got actually deleted
    /// or if the document was already deleted.
    /// </summary>
    internal virtual bool Delete(int docID)
    {
        if (Asserts.Enabled && !(info.info.MaxDoc() > 0))
            throw new InvalidOperationException("info.info.MaxDoc()>0");
        FixedBitSet mutableBits = GetMutableBits();
        if (Asserts.Enabled && !(mutableBits != null))
            throw new InvalidOperationException("mutableBits!=null");
        if (Asserts.Enabled && !(docID >= 0 && docID < mutableBits.Length()))
            throw new InvalidOperationException("out of bounds: docid=" + docID + " liveDocsLength=" + mutableBits.Length() + " seg=" + info.info.name + " maxDoc=" + info.info.MaxDoc());
        bool didDelete = mutableBits.GetAndClear(docID);
        if (didDelete)
        {
            pendingDeleteCount++;
        }

        return didDelete;
    }

    /// <summary>
    /// Returns a snapshot of the current live docs.
    /// </summary>
    internal virtual IBits GetLiveDocs()
    {
        // Prevent modifications to the returned live docs
        writableLiveDocs = null;
        return liveDocs;
    }

    /// <summary>
    /// Returns a snapshot of the hard live docs.
    /// </summary>
    internal virtual IBits GetHardLiveDocs()
    {
        return GetLiveDocs();
    }

    /// <summary>
    /// Returns the number of pending deletes that are not written to disk.
    /// </summary>
    internal virtual int NumPendingDeletes()
    {
        return pendingDeleteCount;
    }

    /// <summary>
    /// Called once a new reader is opened for this segment ie. when deletes or updates are applied.
    /// </summary>
    internal virtual void OnNewReader(CodecReader reader, SegmentCommitInfo info)
    {
        if (liveDocsInitialized == false)
        {
            if (Asserts.Enabled && !(writableLiveDocs == null))
                throw new InvalidOperationException("writableLiveDocs==null");
            if (reader.HasDeletions())
            {
                // we only initialize this once either in the ctor or here
                // if we use the live docs from a reader it has to be in a situation where we don't
                // have any existing live docs
                if (Asserts.Enabled && !(pendingDeleteCount == 0))
                    throw new InvalidOperationException("pendingDeleteCount: " + pendingDeleteCount);
                liveDocs = reader.GetLiveDocs();
                if (Asserts.Enabled && !(liveDocs == null || AssertCheckLiveDocs(liveDocs, info.info.MaxDoc(), info.GetDelCount())))
                    throw new InvalidOperationException("liveDocs==null||AssertCheckLiveDocs(liveDocs,info.info.MaxDoc(),info.GetDelCount())");
            }

            liveDocsInitialized = true;
        }
    }

    private bool AssertCheckLiveDocs(IBits bits, int expectedLength, int expectedDeleteCount)
    {
        if (Asserts.Enabled && !(bits.Length() == expectedLength))
            throw new InvalidOperationException("bits.Length()==expectedLength");
        int deletedCount = 0;
        for (int i = 0; i < bits.Length(); i++)
        {
            if (bits[i] == false)
            {
                deletedCount++;
            }
        }

        if (Asserts.Enabled && !(deletedCount == expectedDeleteCount))
            throw new InvalidOperationException("deleted: " + deletedCount + " != expected: " + expectedDeleteCount);
        return true;
    }

    /// <summary>
    /// Resets the pending docs
    /// </summary>
    internal virtual void DropChanges()
    {
        pendingDeleteCount = 0;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("PendingDeletes(seg=").Append(info);
        sb.Append(" numPendingDeletes=").Append(pendingDeleteCount);
        sb.Append(" writable=").Append(writableLiveDocs != null);
        return sb.ToString();
    }

    /// <summary>
    /// Writes the live docs to disk and returns <c>true</c> if any new docs were written.
    /// </summary>
    internal virtual bool WriteLiveDocs(Directory dir)
    {
        if (pendingDeleteCount == 0)
        {
            return false;
        }

        IBits liveDocs = this.liveDocs;
        if (Asserts.Enabled && !(liveDocs != null))
            throw new InvalidOperationException("liveDocs!=null");
        // We have new deletes
        if (Asserts.Enabled && !(liveDocs.Length() == info.info.MaxDoc()))
            throw new InvalidOperationException("liveDocs.Length()==info.info.MaxDoc()");
        // Do this so we can delete any created files on
        // exception; this saves all codecs from having to do
        // it:
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
        // We can write directly to the actual name (vs to a
        // .tmp & renaming it) because the file is not live
        // until segments file is written:
        try
        {
            Codec codec = info.info.GetCodec();
            codec.LiveDocsFormat().WriteLiveDocs(liveDocs, trackingDir, info, pendingDeleteCount, IOContext.DEFAULT);
        }
        catch (Exception)
        {
            // Advance only the nextWriteDelGen so that a 2nd
            // attempt to write will write to a new file
            info.AdvanceNextWriteDelGen();
            // Delete any partially created file(s):
            foreach (string fileName in trackingDir.GetCreatedFiles())
            {
                IOUtils.DeleteFilesIgnoringExceptions(dir, fileName);
            }

            throw;
        }

        // If we hit an exc in the line above (eg disk full)
        // then info's delGen remains pointing to the previous
        // (successfully written) del docs:
        info.AdvanceDelGen();
        info.SetDelCount(info.GetDelCount() + pendingDeleteCount);
        DropChanges();
        return true;
    }

    /// <summary>
    /// Returns <c>true</c> iff the segment represented by this <see cref="Lucene.Index.PendingDeletes"/> is fully
    /// deleted
    /// </summary>
    internal virtual bool IsFullyDeleted(IOSupplier<CodecReader> readerIOSupplier)
    {
        return GetDelCount() == info.info.MaxDoc();
    }

    /// <summary>
    /// Called for every field update for the given field at flush time
    /// </summary>
    /// <param name = "info">the field info of the field that's updated</param>
    /// <param name = "iterator">the values to apply</param>
    internal virtual void OnDocValuesUpdate(FieldInfo info, DocValuesFieldUpdates.Iterator iterator)
    {
    }

    internal virtual int NumDeletesToMerge(MergePolicy policy, IOSupplier<CodecReader> readerIOSupplier)
    {
        return policy.NumDeletesToMerge(info, GetDelCount(), readerIOSupplier);
    }

    /// <summary>
    /// Returns true if the given reader needs to be refreshed in order to see the latest deletes
    /// </summary>
    internal bool NeedsRefresh(CodecReader reader)
    {
        return reader.GetLiveDocs() != GetLiveDocs() || reader.NumDeletedDocs() != GetDelCount();
    }

    /// <summary>
    /// Returns the number of deleted docs in the segment.
    /// </summary>
    internal int GetDelCount()
    {
        int delCount = info.GetDelCount() + info.GetSoftDelCount() + NumPendingDeletes();
        return delCount;
    }

    /// <summary>
    /// Returns the number of live documents in this segment
    /// </summary>
    internal int NumDocs()
    {
        return info.info.MaxDoc() - GetDelCount();
    }

    // Call only from assert!
    internal virtual bool VerifyDocCounts(CodecReader reader)
    {
        int count = 0;
        IBits liveDocs = GetLiveDocs();
        if (liveDocs != null)
        {
            for (int docID = 0; docID < info.info.MaxDoc(); docID++)
            {
                if (liveDocs[docID])
                {
                    count++;
                }
            }
        }
        else
        {
            count = info.info.MaxDoc();
        }

        if (Asserts.Enabled && !(NumDocs() == count))
            throw new InvalidOperationException("info.maxDoc=" + info.info.MaxDoc() + " info.getDelCount()=" + info.GetDelCount() + " info.getSoftDelCount()=" + info.GetSoftDelCount() + " pendingDeletes=" + ToString() + " count=" + count + " numDocs: " + NumDocs());
        if (Asserts.Enabled && !(reader.NumDocs() == NumDocs()))
            throw new InvalidOperationException("reader.numDocs() = " + reader.NumDocs() + " numDocs() " + NumDocs());
        if (Asserts.Enabled && !(reader.NumDeletedDocs() <= info.info.MaxDoc()))
            throw new InvalidOperationException("delCount=" + reader.NumDeletedDocs() + " info.maxDoc=" + info.info.MaxDoc() + " rld.pendingDeleteCount=" + NumPendingDeletes() + " info.getDelCount()=" + info.GetDelCount());
        return true;
    }

    /// <summary>
    /// Returns <c>true</c> if we have to initialize this PendingDeletes before <see cref="Delete(int)"/>;
    /// otherwise this PendingDeletes is ready to accept deletes. A PendingDeletes can be initialized
    /// by providing it a reader via <see cref="OnNewReader(CodecReader, SegmentCommitInfo)"/>.
    /// </summary>
    internal virtual bool MustInitOnDelete()
    {
        return false;
    }
}
