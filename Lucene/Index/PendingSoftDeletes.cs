using Lucene.Codecs;
using Lucene.Search;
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
public sealed class PendingSoftDeletes : PendingDeletes
{
    private readonly string field;
    private long dvGeneration = -2;
    private readonly PendingDeletes hardDeletes;
    internal PendingSoftDeletes(string field, SegmentCommitInfo info) : base(info, null, info.GetDelCount(true) == 0)
    {
        this.field = field;
        hardDeletes = new PendingDeletes(info);
    }

    internal PendingSoftDeletes(string field, SegmentReader reader, SegmentCommitInfo info) : base(reader, info)
    {
        this.field = field;
        hardDeletes = new PendingDeletes(reader, info);
    }

    internal override bool Delete(int docID)
    {
        // we need to fetch this first it might be a shared instance with
        FixedBitSet mutableBits = GetMutableBits();
        // hardDeletes
        if (hardDeletes.Delete(docID))
        {
            if (mutableBits.GetAndClear(docID))
            {
                // delete it here too!
                if (Asserts.Enabled && !(hardDeletes.Delete(docID) == false))
                    throw new InvalidOperationException("hardDeletes.Delete(docID)==false");
            }
            else
            {
                // if it was deleted subtract the delCount
                pendingDeleteCount--;
                if (Asserts.Enabled && !(AssertPendingDeletes()))
                    throw new InvalidOperationException("AssertPendingDeletes()");
            }

            return true;
        }

        return false;
    }

    internal override int NumPendingDeletes()
    {
        return base.NumPendingDeletes() + hardDeletes.NumPendingDeletes();
    }

    internal override void OnNewReader(CodecReader reader, SegmentCommitInfo info)
    {
        base.OnNewReader(reader, info);
        hardDeletes.OnNewReader(reader, info);
        // only re-calculate this if we haven't seen this generation
        if (dvGeneration < info.GetDocValuesGen())
        {
            int newDelCount;
            var iterator = FieldExistsQuery.GetDocValuesDocIdSetIterator(field, reader);
            if (iterator != null && iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                iterator = FieldExistsQuery.GetDocValuesDocIdSetIterator(field, reader);
                newDelCount = ApplySoftDeletes(iterator, GetMutableBits());
                if (Asserts.Enabled && !(newDelCount >= 0))
                    throw new InvalidOperationException(" illegal pending delete count: " + newDelCount);
            }
            else
            {
                // nothing is deleted we don't have a soft deletes field in this segment
                newDelCount = 0;
            }

            if (Asserts.Enabled && !(info.GetSoftDelCount() == newDelCount))
                throw new InvalidOperationException("softDeleteCount doesn't match " + info.GetSoftDelCount() + " != " + newDelCount);
            dvGeneration = info.GetDocValuesGen();
        }

        if (Asserts.Enabled && !(GetDelCount() <= info.info.MaxDoc()))
            throw new InvalidOperationException(GetDelCount() + " > " + info.info.MaxDoc());
    }

    internal override bool WriteLiveDocs(Lucene.Store.Directory dir)
    {
        // we need to set this here to make sure our stats in SCI are up-to-date otherwise we might hit
        // an assertion
        // when the hard deletes are set since we need to account for docs that used to be only
        // soft-delete but now hard-deleted
        this.info.SetSoftDelCount(this.info.GetSoftDelCount() + pendingDeleteCount);
        base.DropChanges();
        // delegate the write to the hard deletes - it will only write if somebody used it.
        if (hardDeletes.WriteLiveDocs(dir))
        {
            return true;
        }

        return false;
    }

    internal override void DropChanges()
    {
        // don't reset anything here - this is called after a merge (successful or not) to prevent
        // rewriting the deleted docs to disk. we only pass it on and reset the number of pending
        // deletes
        hardDeletes.DropChanges();
    }

    /// <summary>
    /// Clears all bits in the given bitset that are set and are also in the given DocIdSetIterator.
    /// </summary>
    /// <param name = "iterator">the doc ID set iterator for apply</param>
    /// <param name = "bits">the bit set to apply the deletes to</param>
    /// <returns>the number of bits changed by this function</returns>
    internal static int ApplySoftDeletes(DocIdSetIterator iterator, FixedBitSet bits)
    {
        if (Asserts.Enabled && !(iterator != null))
            throw new InvalidOperationException("iterator!=null");
        int newDeletes = 0;
        int docID;
        DocValuesFieldUpdates.Iterator hasValue = iterator is DocValuesFieldUpdates.Iterator ? (DocValuesFieldUpdates.Iterator)(iterator) : null;
        while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (hasValue == null || hasValue.HasValue())
            {
                if (bits.GetAndClear(docID))
                {
                    // doc is live - clear it
                    newDeletes++; // now that we know we deleted it and we fully control the hard deletes we can do correct
                // accounting
                // below.
                }
            }
            else
            {
                if (bits.GetAndSet(docID) == false)
                {
                    newDeletes--;
                }
            }
        }

        return newDeletes;
    }

    internal override void OnDocValuesUpdate(FieldInfo info, DocValuesFieldUpdates.Iterator iterator)
    {
        if (this.field.Equals(info.name))
        {
            pendingDeleteCount += ApplySoftDeletes(iterator, GetMutableBits());
            if (Asserts.Enabled && !(AssertPendingDeletes()))
                throw new InvalidOperationException("AssertPendingDeletes()");
            this.info.SetSoftDelCount(this.info.GetSoftDelCount() + pendingDeleteCount);
            base.DropChanges();
        }

        if (Asserts.Enabled && !(dvGeneration < info.GetDocValuesGen()))
            throw new InvalidOperationException("we have seen this generation update already: " + dvGeneration + " vs. " + info.GetDocValuesGen());
        if (Asserts.Enabled && !(dvGeneration != -2))
            throw new InvalidOperationException("docValues generation is still uninitialized");
        dvGeneration = info.GetDocValuesGen();
    }

    private bool AssertPendingDeletes()
    {
        if (Asserts.Enabled && !(pendingDeleteCount + info.GetSoftDelCount() >= 0))
            throw new InvalidOperationException("illegal pending delete count: " + (pendingDeleteCount + info.GetSoftDelCount()));
        if (Asserts.Enabled && !(info.info.MaxDoc() >= GetDelCount()))
            throw new InvalidOperationException("info.info.MaxDoc()>=GetDelCount()");
        return true;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("PendingSoftDeletes(seg=").Append(info);
        sb.Append(" numPendingDeletes=").Append(pendingDeleteCount);
        sb.Append(" field=").Append(field);
        sb.Append(" dvGeneration=").Append(dvGeneration);
        sb.Append(" hardDeletes=").Append(hardDeletes);
        return sb.ToString();
    }

    internal override int NumDeletesToMerge(MergePolicy policy, IOSupplier<CodecReader> readerIOSupplier)
    {
        // initialize to ensure we have accurate counts
        EnsureInitialized(readerIOSupplier);
        return base.NumDeletesToMerge(policy, readerIOSupplier);
    }

    private void EnsureInitialized(IOSupplier<CodecReader> readerIOSupplier)
    {
        if (dvGeneration == -2)
        {
            FieldInfos fieldInfos = ReadFieldInfos();
            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            // we try to only open a reader if it's really necessary i.e. indices that are mainly append
            // only might have
            // big segments that don't even have any docs in the soft deletes field. In such a case it's
            // simply
            // enough to look at the FieldInfo for the field and check if the field has DocValues
            if (fieldInfo != null && fieldInfo.GetDocValuesType() != DocValuesType.NONE)
            {
                // in order to get accurate numbers we need to have at least one reader see here.
                OnNewReader(readerIOSupplier(), info);
            }
            else
            {
                // we are safe here since we don't have any doc values for the soft-delete field on disk
                // no need to open a new reader
                dvGeneration = fieldInfo == null ? -1 : fieldInfo.GetDocValuesGen();
            }
        }
    }

    internal override bool IsFullyDeleted(IOSupplier<CodecReader> readerIOSupplier)
    {
        EnsureInitialized(readerIOSupplier); // initialize to ensure we have accurate counts - only needed in the
        // soft-delete case
        return base.IsFullyDeleted(readerIOSupplier);
    }

    private FieldInfos ReadFieldInfos()
    {
        Lucene.Index.SegmentInfo segInfo = info.info;
        Lucene.Store.Directory dir = segInfo.dir;
        if (info.HasFieldUpdates() == false)
        {
            // updates always outside of CFS
            IDisposable toClose;
            if (segInfo.GetUseCompoundFile())
            {
                toClose = dir = segInfo.GetCodec().CompoundFormat().GetCompoundReader(segInfo.dir, segInfo);
            }
            else
            {
                toClose = null;
                dir = segInfo.dir;
            }

            try
            {
                return segInfo.GetCodec().FieldInfosFormat().Read(dir, segInfo, "", IOContext.READONCE);
            }
            finally
            {
                IOUtils.Dispose(toClose);
            }
        }
        else
        {
            FieldInfosFormat fisFormat = segInfo.GetCodec().FieldInfosFormat();
            string segmentSuffix = LongUtils.ToString(info.GetFieldInfosGen(), Character.MaxRadix);
            return fisFormat.Read(dir, segInfo, segmentSuffix, IOContext.READONCE);
        }
    }

    internal override Bits GetHardLiveDocs()
    {
        return hardDeletes.GetLiveDocs();
    }

    internal override bool MustInitOnDelete()
    {
        return liveDocsInitialized == false;
    }

    internal static int CountSoftDeletes(DocIdSetIterator softDeletedDocs, Bits hardDeletes)
    {
        int count = 0;
        if (softDeletedDocs != null)
        {
            int doc;
            while ((doc = softDeletedDocs.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (hardDeletes == null || hardDeletes[doc])
                {
                    count++;
                }
            }
        }

        return count;
    }
}