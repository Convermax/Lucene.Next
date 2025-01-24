using Org.Apache.Lucene.Codecs;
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
internal sealed class ReadersAndUpdates
{
    // change it and it's been shared:
    internal readonly SegmentCommitInfo info;
    // Tracks how many consumers are using this instance:
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    // Set once (null, and then maybe set, and never set again):
    private SegmentReader reader;
    // liveDocs vs when we loaded it or last wrote it:
    private readonly PendingDeletes pendingDeletes;
    // the major version this index was created with
    private readonly int indexCreatedVersionMajor;
    // updates on the merged segment too.
    private bool isMerging = false;
    // written to the index
    private readonly Dictionary<string, IList<DocValuesFieldUpdates>> pendingDVUpdates = new Dictionary();
    // these updates (remapping their docIDs) to the newly merged segment
    private readonly Dictionary<string, IList<DocValuesFieldUpdates>> mergingDVUpdates = new Dictionary();
    // Only set if there are doc values updates against this segment, and the index is sorted:
    internal Org.Apache.Lucene.Index.Sorter.DocMap sortMap;
    internal readonly AtomicInt64 ramBytesUsed = new AtomicInt64();
    internal ReadersAndUpdates(int indexCreatedVersionMajor, SegmentCommitInfo info, PendingDeletes pendingDeletes)
    {
        this.info = info;
        this.pendingDeletes = pendingDeletes;
        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
    }

    /// <summary>
    /// Init from a previously opened SegmentReader.
    /// 
    /// <p>NOTE: steals incoming ref from reader.
    /// </summary>
    internal ReadersAndUpdates(int indexCreatedVersionMajor, SegmentReader reader, PendingDeletes pendingDeletes) : this(indexCreatedVersionMajor, reader.GetOriginalSegmentInfo(), pendingDeletes)
    {
        this.reader = reader;
        pendingDeletes.OnNewReader(reader, info);
    }

    public void IncRef()
    {
        int rc = refCount.IncrementAndGet();
        if (!(rc > 1))
            throw new InvalidOperationException("seg=" + info);
    }

    public void DecRef()
    {
        int rc = refCount.DecrementAndGet();
        if (!(rc >= 0))
            throw new InvalidOperationException("seg=" + info);
    }

    public int RefCount()
    {
        int rc = refCount.Get();
        if (!(rc >= 0))
            throw new InvalidOperationException();
        return rc;
    }

    public int GetDelCount()
    {
        lock (this)
        {
            return pendingDeletes.GetDelCount();
        }
    }

    private bool AssertNoDupGen(IList<DocValuesFieldUpdates> fieldUpdates, DocValuesFieldUpdates update)
    {
        lock (this)
        {
            for (int i = 0; i < fieldUpdates.Count; i++)
            {
                DocValuesFieldUpdates oldUpdate = fieldUpdates[i];
                if (oldUpdate.delGen == update.delGen)
                {
                    throw new InvalidOperationException("duplicate delGen=" + update.delGen + " for seg=" + info);
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Adds a new resolved (meaning it maps docIDs to new values) doc values packet. We buffer these
    /// in RAM and write to disk when too much RAM is used or when a merge needs to kick off, or a
    /// commit/refresh.
    /// </summary>
    public void AddDVUpdate(DocValuesFieldUpdates update)
    {
        lock (this)
        {
            if (update.GetFinished() == false)
            {
                throw new ArgumentException("call finish first");
            }

            IList<DocValuesFieldUpdates> fieldUpdates = pendingDVUpdates.ComputeIfAbsent(update.field, ((key) => new List()));
            if (!(AssertNoDupGen(fieldUpdates, update)))
                throw new InvalidOperationException();
            ramBytesUsed.AddAndGet(update.RamBytesUsed());
            fieldUpdates.Add(update);
            if (isMerging)
            {
                fieldUpdates = mergingDVUpdates[update.field];
                if (fieldUpdates == null)
                {
                    fieldUpdates = new List();
                    mergingDVUpdates.Put(update.field, fieldUpdates);
                }

                fieldUpdates.Add(update);
            }
        }
    }

    public long GetNumDVUpdates()
    {
        lock (this)
        {
            long count = 0;
            foreach (IList<DocValuesFieldUpdates> updates in pendingDVUpdates.Values())
            {
                count += updates.Count;
            }

            return count;
        }
    }

    /// <summary>
    /// Returns a {@link SegmentReader}.
    /// </summary>
    public SegmentReader GetReader(Org.Apache.Lucene.Store.IOContext context)
    {
        lock (this)
        {
            if (reader == null)
            {
                // We steal returned ref:
                reader = new SegmentReader(info, indexCreatedVersionMajor, context);
                pendingDeletes.OnNewReader(reader, info);
            }

            // Ref for caller
            reader.IncRef();
            return reader;
        }
    }

    public void Release(SegmentReader sr)
    {
        lock (this)
        {
            if (!(info == sr.GetOriginalSegmentInfo()))
                throw new InvalidOperationException();
            sr.DecRef();
        }
    }

    public bool Delete(int docID)
    {
        lock (this)
        {
            if (reader == null && pendingDeletes.MustInitOnDelete())
            {
                // pass a reader to initialize the pending deletes
                GetReader(IOContext.DEFAULT).DecRef();
            }

            return pendingDeletes.Delete(docID);
        }
    }

    // NOTE: removes callers ref
    public void DropReaders()
    {
        lock (this)
        {
            // we are calling .decRef not .close)...
            if (reader != null)
            {
                try
                {
                    reader.DecRef();
                }
                finally
                {
                    reader = null;
                }
            }

            DecRef();
        }
    }

    /// <summary>
    /// Returns a ref to a clone. NOTE: you should decRef() the reader when you're done (ie do not call
    /// close()).
    /// </summary>
    public SegmentReader GetReadOnlyClone(Org.Apache.Lucene.Store.IOContext context)
    {
        lock (this)
        {
            if (reader == null)
            {
                GetReader(context).DecRef();
                if (!(reader != null))
                    throw new InvalidOperationException();
            }

            // force new liveDocs
            Bits liveDocs = pendingDeletes.GetLiveDocs();
            if (liveDocs != null)
            {
                return new SegmentReader(info, reader, liveDocs, pendingDeletes.GetHardLiveDocs(), pendingDeletes.NumDocs(), true);
            }
            else
            {
                // liveDocs == null and reader != null. That can only be if there are no deletes
                if (!(reader.GetLiveDocs() == null))
                    throw new InvalidOperationException();
                reader.IncRef();
                return reader;
            }
        }
    }

    internal int NumDeletesToMerge(MergePolicy policy)
    {
        lock (this)
        {
            return pendingDeletes.NumDeletesToMerge(policy, this.GetLatestReader());
        }
    }

    private CodecReader GetLatestReader()
    {
        lock (this)
        {
            if (this.reader == null)
            {
                // get a reader and dec the ref right away we just make sure we have a reader
                GetReader(IOContext.DEFAULT).DecRef();
            }

            if (pendingDeletes.NeedsRefresh(reader))
            {
                // never share
                SwapNewReaderWithLatestLiveDocs();
            }

            return reader;
        }
    }

    /// <summary>
    /// Returns a snapshot of the live docs.
    /// </summary>
    public Bits GetLiveDocs()
    {
        lock (this)
        {
            return pendingDeletes.GetLiveDocs();
        }
    }

    /// <summary>
    /// Returns the live-docs bits excluding documents that are not live due to soft-deletes
    /// </summary>
    public Bits GetHardLiveDocs()
    {
        lock (this)
        {
            return pendingDeletes.GetHardLiveDocs();
        }
    }

    public void DropChanges()
    {
        lock (this)
        {
            // discard them on the sub-readers:
            pendingDeletes.DropChanges();
            DropMergingUpdates();
        }
    }

    // and false if there were no new deletes or updates to write:
    public bool WriteLiveDocs(Org.Apache.Lucene.Store.Directory dir)
    {
        lock (this)
        {
            return pendingDeletes.WriteLiveDocs(dir);
        }
    }

    private void HandleDVUpdates(FieldInfos infos, Org.Apache.Lucene.Store.Directory dir, DocValuesFormat dvFormat, SegmentReader reader, Dictionary<int, HashSet<string>> fieldFiles, long maxDelGen, InfoStream infoStream)
    {
        lock (this)
        {
            foreach (Entry<string, IList<DocValuesFieldUpdates>> ent in pendingDVUpdates.EntrySet())
            {
                string field = ent.GetKey();
                IList<DocValuesFieldUpdates> updates = ent.GetValue();
                DocValuesType type = updates[0].type;
                if (!(type == DocValuesType.NUMERIC || type == DocValuesType.BINARY))
                    throw new InvalidOperationException("unsupported type: " + type);
                IList<DocValuesFieldUpdates> updatesToApply = new List();
                long bytes = 0;
                foreach (DocValuesFieldUpdates update in updates)
                {
                    if (update.delGen <= maxDelGen)
                    {
                        // safe to apply this one
                        bytes += update.RamBytesUsed();
                        updatesToApply.Add(update);
                    }
                }

                if (updatesToApply.IsEmpty())
                {
                    // nothing to apply yet
                    continue;
                }

                if (infoStream.IsEnabled("BD"))
                {
                    infoStream.Message("BD", String.Format(Locale.ROOT, "now write %d pending numeric DV updates for field=%s, seg=%s, bytes=%.3f MB", updatesToApply.Count, field, info, bytes / 1024 / 1024));
                }

                long nextDocValuesGen = info.GetNextDocValuesGen();
                string segmentSuffix = Convert.ToString(nextDocValuesGen, Character.MAX_RADIX);
                Org.Apache.Lucene.Store.IOContext updatesContext = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(info.info.MaxDoc(), bytes));
                FieldInfo fieldInfo = infos.FieldInfo(field);
                if (!(fieldInfo != null))
                    throw new InvalidOperationException();
                fieldInfo.SetDocValuesGen(nextDocValuesGen);
                FieldInfos fieldInfos = new FieldInfos(new FieldInfo[] { fieldInfo });
                // separately also track which files were created for this gen
                TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
                SegmentWriteState state = new SegmentWriteState(null, trackingDir, info.info, fieldInfos, null, updatesContext, segmentSuffix);
                using (DocValuesConsumer fieldsConsumer = dvFormat.FieldsConsumer(state))
                {
                    Func<FieldInfo, DocValuesFieldUpdates.Iterator> updateSupplier = ((info) =>
                    {
                        if (info != fieldInfo)
                        {
                            throw new ArgumentException("expected field info for field: " + fieldInfo.name + " but got: " + info.name);
                        }

                        DocValuesFieldUpdates.Iterator[] subs = new DocValuesFieldUpdates.Iterator[updatesToApply.Count];
                        for (int i = 0; i < subs.Length; i++)
                        {
                            subs[i] = updatesToApply[i].GetEnumerator();
                        }

                        return DocValuesFieldUpdates.MergedIterator(subs);
                    });
                    pendingDeletes.OnDocValuesUpdate(fieldInfo, updateSupplier.Apply(fieldInfo));
                    if (type == DocValuesType.BINARY)
                    {
                        fieldsConsumer.AddBinaryField(fieldInfo, new AnonymousEmptyDocValuesProducer());
                    }
                    else
                    {
                        // write the numeric updates to a new gen'd docvalues file
                        fieldsConsumer.AddNumericField(fieldInfo, new AnonymousEmptyDocValuesProducer1());
                    }
                }

                info.AdvanceDocValuesGen();
                if (!(!fieldFiles.ContainsKey(fieldInfo.number)))
                    throw new InvalidOperationException();
                fieldFiles.Put(fieldInfo.number, trackingDir.GetCreatedFiles());
            }
        }
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        public override BytesRef BinaryValue()
        {
            return mergedDocValues.currentValuesSupplier.BinaryValue();
        }

        public override bool AdvanceExact(int target)
        {
            return mergedDocValues.AdvanceExact(target);
        }

        public override int DocID()
        {
            return mergedDocValues.DocID();
        }

        public override int NextDoc()
        {
            return mergedDocValues.NextDoc();
        }

        public override int Advance(int target)
        {
            return mergedDocValues.Advance(target);
        }

        public override long Cost()
        {
            return mergedDocValues.Cost();
        }

        private readonly MergedDocValues<BinaryDocValues> mergedDocValues;
        public AnonymousBinaryDocValues(MergedDocValues<BinaryDocValues> mergedDocValues)
        {
            this.mergedDocValues = mergedDocValues;
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override BinaryDocValues GetBinary(FieldInfo fieldInfoIn)
        {
            DocValuesFieldUpdates.Iterator iterator = updateSupplier.Apply(fieldInfo);
            MergedDocValues<BinaryDocValues> mergedDocValues = new MergedDocValues(this.pclass.reader.GetBinaryDocValues(field), DocValuesFieldUpdates.Iterator.AsBinaryDocValues(iterator), iterator);
            // Merge sort of the original doc values with updated doc values:
            return new AnonymousBinaryDocValues(mergedDocValues);
        }
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        public override long LongValue()
        {
            return mergedDocValues.currentValuesSupplier.LongValue();
        }

        public override bool AdvanceExact(int target)
        {
            return mergedDocValues.AdvanceExact(target);
        }

        public override int DocID()
        {
            return mergedDocValues.DocID();
        }

        public override int NextDoc()
        {
            return mergedDocValues.NextDoc();
        }

        public override int Advance(int target)
        {
            return mergedDocValues.Advance(target);
        }

        public override long Cost()
        {
            return mergedDocValues.Cost();
        }

        private readonly MergedDocValues<NumericDocValues> mergedDocValues;
        public AnonymousNumericDocValues(MergedDocValues<NumericDocValues> mergedDocValues)
        {
            this.mergedDocValues = mergedDocValues;
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer1 : EmptyDocValuesProducer
    {
        public override NumericDocValues GetNumeric(FieldInfo fieldInfoIn)
        {
            DocValuesFieldUpdates.Iterator iterator = updateSupplier.Apply(fieldInfo);
            MergedDocValues<NumericDocValues> mergedDocValues = new MergedDocValues(this.pclass.reader.GetNumericDocValues(field), DocValuesFieldUpdates.Iterator.AsNumericDocValues(iterator), iterator);
            // Merge sort of the original doc values with updated doc values:
            return new AnonymousNumericDocValues(mergedDocValues);
        }
    }

    /// <summary>
    /// This class merges the current on-disk DV with an incoming update DV instance and merges the two
    /// instances giving the incoming update precedence in terms of values, in other words the values
    /// of the update always wins over the on-disk version.
    /// </summary>
    internal sealed class MergedDocValues<DocValuesInstance> : DocValuesIterator
    {
        private readonly DocValuesFieldUpdates.Iterator updateIterator;
        // merged docID
        private int docIDOut = -1;
        // docID from our original doc values
        private int docIDOnDisk = -1;
        // docID from our updates
        private int updateDocID = -1;
        private readonly DocValuesInstance onDiskDocValues;
        private readonly DocValuesInstance updateDocValues;
        internal DocValuesInstance currentValuesSupplier;
        protected MergedDocValues(DocValuesInstance onDiskDocValues, DocValuesInstance updateDocValues, DocValuesFieldUpdates.Iterator updateIterator)
        {
            this.onDiskDocValues = onDiskDocValues;
            this.updateDocValues = updateDocValues;
            this.updateIterator = updateIterator;
        }

        public override int DocID()
        {
            return docIDOut;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return onDiskDocValues.Cost();
        }

        public override int NextDoc()
        {
            bool hasValue = false;
            do
            {
                if (docIDOnDisk == docIDOut)
                {
                    if (onDiskDocValues == null)
                    {
                        docIDOnDisk = NO_MORE_DOCS;
                    }
                    else
                    {
                        docIDOnDisk = onDiskDocValues.NextDoc();
                    }
                }

                if (updateDocID == docIDOut)
                {
                    updateDocID = updateDocValues.NextDoc();
                }

                if (docIDOnDisk < updateDocID)
                {
                    // no update to this doc - we use the on-disk values
                    docIDOut = docIDOnDisk;
                    currentValuesSupplier = onDiskDocValues;
                    hasValue = true;
                }
                else
                {
                    docIDOut = updateDocID;
                    if (docIDOut != NO_MORE_DOCS)
                    {
                        currentValuesSupplier = updateDocValues;
                        hasValue = updateIterator.HasValue();
                    }
                    else
                    {
                        hasValue = true;
                    }
                }
            }
            while (hasValue == false);
            return docIDOut;
        }
    }

    private HashSet<string> WriteFieldInfosGen(FieldInfos fieldInfos, Org.Apache.Lucene.Store.Directory dir, FieldInfosFormat infosFormat)
    {
        lock (this)
        {
            long nextFieldInfosGen = info.GetNextFieldInfosGen();
            string segmentSuffix = Convert.ToString(nextFieldInfosGen, Character.MAX_RADIX);
            // 90 bytes per-field (over estimating long name and attributes map)
            long estInfosSize = 40 + 90 * fieldInfos.Count();
            Org.Apache.Lucene.Store.IOContext infosContext = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(info.info.MaxDoc(), estInfosSize));
            // separately also track which files were created for this gen
            TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
            infosFormat.Write(trackingDir, info.info, segmentSuffix, fieldInfos, infosContext);
            info.AdvanceFieldInfosGen();
            return trackingDir.GetCreatedFiles();
        }
    }

    public bool WriteFieldUpdates(Org.Apache.Lucene.Store.Directory dir, FieldInfos.FieldNumbers fieldNumbers, long maxDelGen, InfoStream infoStream)
    {
        lock (this)
        {
            long startTimeNS = System.NanoTime();
            Dictionary<int, HashSet<string>> newDVFiles = new Dictionary();
            HashSet<string> fieldInfosFiles = null;
            FieldInfos fieldInfos = null;
            bool any = false;
            foreach (IList<DocValuesFieldUpdates> updates in pendingDVUpdates.Values())
            {
                foreach (DocValuesFieldUpdates update in updates)
                {
                    if (update.delGen <= maxDelGen && update.Any())
                    {
                        any = true;
                        break;
                    }
                }
            }

            if (any == false)
            {
                // no updates
                return false;
            }

            // exception; this saves all codecs from having to do it:
            TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
            bool success = false;
            try
            {
                Codec codec = info.info.GetCodec();
                // IndexWriter.commitMergedDeletes).
                SegmentReader reader;
                if (this.reader == null)
                {
                    reader = new SegmentReader(info, indexCreatedVersionMajor, IOContext.READONCE);
                    pendingDeletes.OnNewReader(reader, info);
                }
                else
                {
                    reader = this.reader;
                }

                try
                {
                    // the reader's infos and write them to a new fieldInfos_gen file.
                    int maxFieldNumber = -1;
                    Dictionary<string, FieldInfo> byName = new Dictionary();
                    foreach (FieldInfo fi in reader.GetFieldInfos())
                    {
                        // this index with IndexWriter#addIndexes(Directory)).
                        byName.Put(fi.name, CloneFieldInfo(fi, fi.number));
                        maxFieldNumber = Math.Max(fi.number, maxFieldNumber);
                    }

                    // create new fields with the right DV type
                    foreach (IList<DocValuesFieldUpdates> updates in pendingDVUpdates.Values())
                    {
                        DocValuesFieldUpdates update = updates[0];
                        if (byName.ContainsKey(update.field))
                        {
                            // the field already exists in this segment
                            FieldInfo fi = byName[update.field];
                            if (!(fi.GetDocValuesType() == update.type))
                                throw new InvalidOperationException();
                        }
                        else
                        {
                            // (which is guaranteed to exist) and remaps its field number locally.
                            FieldInfo fi = fieldNumbers.ConstructFieldInfo(update.field, update.type, maxFieldNumber + 1);
                            if (!(fi != null))
                                throw new InvalidOperationException();
                            maxFieldNumber++;
                            byName.Put(fi.name, fi);
                        }
                    }

                    fieldInfos = new FieldInfos(byName.Values().ToArray(new FieldInfo[0]));
                    DocValuesFormat docValuesFormat = codec.DocValuesFormat();
                    HandleDVUpdates(fieldInfos, trackingDir, docValuesFormat, reader, newDVFiles, maxDelGen, infoStream);
                    fieldInfosFiles = WriteFieldInfosGen(fieldInfos, trackingDir, codec.FieldInfosFormat());
                }
                finally
                {
                    if (reader != this.reader)
                    {
                        reader.Dispose();
                    }
                }

                success = true;
            }
            finally
            {
                if (success == false)
                {
                    // that a 2nd attempt to write will write to a new file
                    info.AdvanceNextWriteFieldInfosGen();
                    info.AdvanceNextWriteDocValuesGen();
                    // Delete any partially created file(s):
                    foreach (string fileName in trackingDir.GetCreatedFiles())
                    {
                        IOUtils.DeleteFilesIgnoringExceptions(dir, fileName);
                    }
                }
            }

            // Prune the now-written DV updates:
            long bytesFreed = 0;
            IEnumerator<KeyValuePair<string, IList<DocValuesFieldUpdates>>> it = pendingDVUpdates.EntrySet().GetEnumerator();
            while (it.HasNext())
            {
                KeyValuePair<string, IList<DocValuesFieldUpdates>> ent = it.Next();
                int upto = 0;
                IList<DocValuesFieldUpdates> updates = ent.GetValue();
                foreach (DocValuesFieldUpdates update in updates)
                {
                    if (update.delGen > maxDelGen)
                    {
                        // not yet applied
                        updates[upto] = update;
                        upto++;
                    }
                    else
                    {
                        bytesFreed += update.RamBytesUsed();
                    }
                }

                if (upto == 0)
                {
                    it.Remove();
                }
                else
                {
                    updates.SubList(upto, updates.Count).Clear();
                }
            }

            long bytes = ramBytesUsed.AddAndGet(-bytesFreed);
            if (!(bytes >= 0))
                throw new InvalidOperationException();
            // writing field updates succeeded
            if (!(fieldInfosFiles != null))
                throw new InvalidOperationException();
            info.SetFieldInfosFiles(fieldInfosFiles);
            // were updated now.
            if (!(newDVFiles.IsEmpty() == false))
                throw new InvalidOperationException();
            foreach (Entry<int, HashSet<string>> e in info.GetDocValuesUpdatesFiles().EntrySet())
            {
                if (newDVFiles.ContainsKey(e.GetKey()) == false)
                {
                    newDVFiles.Put(e.GetKey(), e.GetValue());
                }
            }

            info.SetDocValuesUpdatesFiles(newDVFiles);
            // if there is a reader open, reopen it to reflect the updates
            if (reader != null)
            {
                SwapNewReaderWithLatestLiveDocs();
            }

            if (infoStream.IsEnabled("BD"))
            {
                infoStream.Message("BD", String.Format(Locale.ROOT, "done write field updates for seg=%s; took %.3fs; new files: %s", info, (System.NanoTime() - startTimeNS) / (double)(TimeUnit.SECONDS.ToNanos(1)), newDVFiles));
            }

            return true;
        }
    }

    private FieldInfo CloneFieldInfo(FieldInfo fi, int fieldNumber)
    {
        return new FieldInfo(fi.name, fieldNumber, fi.HasTermVectors(), fi.OmitsNorms(), fi.HasPayloads(), fi.GetIndexOptions(), fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), fi.GetDocValuesGen(), new Dictionary(fi.Attributes()), fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes(), fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction(), fi.IsSoftDeletesField(), fi.IsParentField());
    }

    private SegmentReader CreateNewReaderWithLatestLiveDocs(SegmentReader reader)
    {
        if (!(reader != null))
            throw new InvalidOperationException();
        if (!(Thread.HoldsLock(this)))
            throw new InvalidOperationException(Thread.CurrentThread().GetName());
        SegmentReader newReader = new SegmentReader(info, reader, pendingDeletes.GetLiveDocs(), pendingDeletes.GetHardLiveDocs(), pendingDeletes.NumDocs(), true);
        bool success2 = false;
        try
        {
            pendingDeletes.OnNewReader(newReader, info);
            reader.DecRef();
            success2 = true;
        }
        finally
        {
            if (success2 == false)
            {
                newReader.DecRef();
            }
        }

        return newReader;
    }

    private void SwapNewReaderWithLatestLiveDocs()
    {
        reader = CreateNewReaderWithLatestLiveDocs(reader);
    }

    internal void SetIsMerging()
    {
        lock (this)
        {
            // saved for re-applying after this segment is done merging:
            if (isMerging == false)
            {
                isMerging = true;
                if (!(mergingDVUpdates.IsEmpty()))
                    throw new InvalidOperationException();
            }
        }
    }

    internal bool IsMerging()
    {
        lock (this)
        {
            return isMerging;
        }
    }

    /// <summary>
    /// Returns a reader for merge, with the latest doc values updates and deletions.
    /// </summary>
    internal MergePolicy.MergeReader GetReaderForMerge(Org.Apache.Lucene.Store.IOContext context, IOConsumer<MergePolicy.MergeReader> readerConsumer)
    {
        lock (this)
        {
            // isMerging here:
            foreach (KeyValuePair<string, IList<DocValuesFieldUpdates>> ent in pendingDVUpdates.EntrySet())
            {
                IList<DocValuesFieldUpdates> mergingUpdates = mergingDVUpdates[ent.GetKey()];
                if (mergingUpdates == null)
                {
                    mergingUpdates = new List();
                    mergingDVUpdates.Put(ent.GetKey(), mergingUpdates);
                }

                mergingUpdates.AddAll(ent.GetValue());
            }

            SegmentReader reader = GetReader(context);
            if (pendingDeletes.NeedsRefresh(reader) || reader.GetSegmentInfo().GetDelGen() != pendingDeletes.info.GetDelGen())
            {
                // beware of zombies:
                if (!(pendingDeletes.GetLiveDocs() != null))
                    throw new InvalidOperationException();
                reader = CreateNewReaderWithLatestLiveDocs(reader);
            }

            if (!(pendingDeletes.VerifyDocCounts(reader)))
                throw new InvalidOperationException();
            MergePolicy.MergeReader mergeReader = new MergePolicy.MergeReader(reader, pendingDeletes.GetHardLiveDocs());
            readerConsumer.Accept(mergeReader);
            return mergeReader;
        }
    }

    /// <summary>
    /// Drops all merging updates. Called from IndexWriter after this segment finished merging (whether
    /// successfully or not).
    /// </summary>
    public void DropMergingUpdates()
    {
        lock (this)
        {
            mergingDVUpdates.Clear();
            isMerging = false;
        }
    }

    public Dictionary<string, IList<DocValuesFieldUpdates>> GetMergingDVUpdates()
    {
        lock (this)
        {
            // otherwise we can lose updates:
            isMerging = false;
            return mergingDVUpdates;
        }
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("ReadersAndLiveDocs(seg=").Append(info);
        sb.Append(" pendingDeletes=").Append(pendingDeletes);
        return sb.ToString();
    }

    public bool IsFullyDeleted()
    {
        lock (this)
        {
            return pendingDeletes.IsFullyDeleted(this.GetLatestReader());
        }
    }

    internal bool KeepFullyDeletedSegment(MergePolicy mergePolicy)
    {
        return mergePolicy.KeepFullyDeletedSegment(this.GetLatestReader());
    }
}
