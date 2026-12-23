using Lucene.Codecs;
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
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Index.ReadersAndUpdates;
using Lucene.Document;

namespace Lucene.Index;
internal sealed class ReadersAndUpdates
{
    // Not final because we replace (clone) when we need to
    // change it and it's been shared:
    internal readonly SegmentCommitInfo info;
    // Tracks how many consumers are using this instance:
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    // Set once (null, and then maybe set, and never set again):
    private SegmentReader reader;
    // How many further deletions we've done against
    // liveDocs vs when we loaded it or last wrote it:
    private readonly PendingDeletes pendingDeletes;
    // the major version this index was created with
    private readonly int indexCreatedVersionMajor;
    // Indicates whether this segment is currently being merged. While a segment
    // is merging, all field updates are also registered in the
    // mergingDVUpdates map. Also, calls to writeFieldUpdates merge the
    // updates with mergingDVUpdates.
    // That way, when the segment is done merging, IndexWriter can apply the
    // updates on the merged segment too.
    private bool isMerging = false;
    // Holds resolved (to docIDs) doc values updates that have not yet been
    // written to the index
    private readonly Dictionary<string, IList<DocValuesFieldUpdates>> pendingDVUpdates = new Dictionary<string, IList<DocValuesFieldUpdates>>();
    // Holds resolved (to docIDs) doc values updates that were resolved while
    // this segment was being merged; at the end of the merge we carry over
    // these updates (remapping their docIDs) to the newly merged segment
    private readonly Dictionary<string, IList<DocValuesFieldUpdates>> mergingDVUpdates = new Dictionary<string, IList<DocValuesFieldUpdates>>();
    // Only set if there are doc values updates against this segment, and the index is sorted:
    internal Lucene.Index.Sorter.DocMap sortMap;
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
            throw new InvalidOperationException("rc>=0");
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

            IList<DocValuesFieldUpdates> fieldUpdates = pendingDVUpdates.ComputeIfAbsent(update.field, ((_) => new List<DocValuesFieldUpdates>()));
            if (!(AssertNoDupGen(fieldUpdates, update)))
                throw new InvalidOperationException("AssertNoDupGen(fieldUpdates,update)");
            ramBytesUsed.AddAndGet(update.RamBytesUsed());
            fieldUpdates.Add(update);
            if (isMerging)
            {
                fieldUpdates = mergingDVUpdates.GetValueOrDefault(update.field);
                if (fieldUpdates == null)
                {
                    fieldUpdates = new List<DocValuesFieldUpdates>();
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
    public SegmentReader GetReader(Lucene.Store.IOContext context)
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
                throw new InvalidOperationException("info==sr.GetOriginalSegmentInfo()");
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
            // TODO: can we somehow use IOUtils here...?  problem is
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
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public SegmentReader GetReadOnlyClone(Lucene.Store.IOContext context)
    {
        lock (this)
        {
            if (reader == null)
            {
                GetReader(context).DecRef();
                if (!(reader != null))
                    throw new InvalidOperationException("reader!=null");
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
                    throw new InvalidOperationException("reader.GetLiveDocs()==null");
                reader.IncRef();
                return reader;
            }
        }
    }

    internal int NumDeletesToMerge(MergePolicy policy)
    {
        lock (this)
        {
            return pendingDeletes.NumDeletesToMerge(policy, this.GetLatestReader);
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
                // we have a reader but its live-docs are out of sync. let's create a temporary one that we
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
            // Discard (don't save) changes when we are dropping
            // the reader; this is used only on the sub-readers
            // after a successful merge.  If deletes had
            // accumulated on those sub-readers while the merge
            // is running, by now we have carried forward those
            // deletes onto the newly merged segment, so we can
            // discard them on the sub-readers:
            pendingDeletes.DropChanges();
            DropMergingUpdates();
        }
    }

    // Commit live docs (writes new _X_N.del files) and field updates (writes new
    // _X_N updates files) to the directory; returns true if it wrote any file
    // and false if there were no new deletes or updates to write:
    public bool WriteLiveDocs(Lucene.Store.Directory dir)
    {
        lock (this)
        {
            return pendingDeletes.WriteLiveDocs(dir);
        }
    }

    private void HandleDVUpdates(FieldInfos infos, Lucene.Store.Directory dir, DocValuesFormat dvFormat, SegmentReader reader, Dictionary<int, ISet<string>> fieldFiles, long maxDelGen, InfoStream infoStream)
    {
        lock (this)
        {
            foreach (var ent in pendingDVUpdates.EntrySet())
            {
                string field = ent.GetKey();
                IList<DocValuesFieldUpdates> updates = ent.GetValue();
                DocValuesType type = updates[0].type;
                if (!(type == DocValuesType.NUMERIC || type == DocValuesType.BINARY))
                    throw new InvalidOperationException("unsupported type: " + type);
                IList<DocValuesFieldUpdates> updatesToApply = new List<DocValuesFieldUpdates>();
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
                    infoStream.Message("BD", String.Format(Locale.ROOT, "now write {0} pending numeric DV updates for field={1}, seg={2}, bytes={3:F3} MB", updatesToApply.Count, field, info, bytes / 1024.0 / 1024.0));
                }

                long nextDocValuesGen = info.GetNextDocValuesGen();
                string segmentSuffix = LongUtils.ToString(nextDocValuesGen, Character.MaxRadix);
                Lucene.Store.IOContext updatesContext = IOContext.Flush(new FlushInfo(info.info.MaxDoc(), bytes));
                FieldInfo fieldInfo = infos.FieldInfo(field);
                if (!(fieldInfo != null))
                    throw new InvalidOperationException("fieldInfo!=null");
                fieldInfo.SetDocValuesGen(nextDocValuesGen);
                FieldInfos fieldInfos = new FieldInfos(new FieldInfo[] { fieldInfo });
                // separately also track which files were created for this gen
                TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
                SegmentWriteState state = new SegmentWriteState(null, trackingDir, info.info, fieldInfos, null, updatesContext, segmentSuffix);
                DocValuesConsumer fieldsConsumer = dvFormat.FieldsConsumer(state);
                try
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
                        fieldsConsumer.AddBinaryField(fieldInfo, new AnonymousEmptyDocValuesProducer(fieldInfo, field, updateSupplier, reader));
                    }
                    else
                    {
                        // write the numeric updates to a new gen'd docvalues file
                        fieldsConsumer.AddNumericField(fieldInfo, new AnonymousEmptyDocValuesProducer1(fieldInfo, updateSupplier, reader, field));
                    }
                }
                catch (Exception t)
                {
                    IOUtils.CloseWhileSuppressingExceptions(t, fieldsConsumer);
                    throw;
                }

                fieldsConsumer.Dispose();

                info.AdvanceDocValuesGen();
                if (!(!fieldFiles.ContainsKey(fieldInfo.number)))
                    throw new InvalidOperationException("!fieldFiles.ContainsKey(fieldInfo.number)");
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

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            mergedDocValues.IntoBitSet(upTo, bitSet, offset);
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
        private FieldInfo fieldInfo;
        private string field;
        private Func<FieldInfo, DocValuesFieldUpdates.Iterator> updateSupplier;
        private SegmentReader reader;

        public AnonymousEmptyDocValuesProducer(FieldInfo fieldInfo, string field, Func<FieldInfo, DocValuesFieldUpdates.Iterator> updateSupplier, SegmentReader reader)
        {
            this.fieldInfo = fieldInfo;
            this.field = field;
            this.updateSupplier = updateSupplier;
            this.reader = reader;
        }

        public override BinaryDocValues GetBinary(FieldInfo fieldInfoIn)
        {
            DocValuesFieldUpdates.Iterator iterator = updateSupplier.Apply(fieldInfo);
            MergedDocValues<BinaryDocValues> mergedDocValues = new MergedDocValues<BinaryDocValues>(reader.GetBinaryDocValues(field), DocValuesFieldUpdates.Iterator.AsBinaryDocValues(iterator), iterator);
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

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            mergedDocValues.IntoBitSet(upTo, bitSet, offset);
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
        private FieldInfo fieldInfo;
        private Func<FieldInfo, DocValuesFieldUpdates.Iterator> updateSupplier;
        private readonly SegmentReader reader;
        private readonly string field;

        public AnonymousEmptyDocValuesProducer1(FieldInfo fieldInfo, Func<FieldInfo, DocValuesFieldUpdates.Iterator> updateSupplier, SegmentReader reader, string field)
        {
            this.fieldInfo = fieldInfo;
            this.updateSupplier = updateSupplier;
            this.reader = reader;
            this.field = field;
        }

        public override NumericDocValues GetNumeric(FieldInfo fieldInfoIn)
        {
            DocValuesFieldUpdates.Iterator iterator = updateSupplier.Apply(fieldInfo);
            MergedDocValues<NumericDocValues> mergedDocValues = new MergedDocValues<NumericDocValues>(reader.GetNumericDocValues(field), DocValuesFieldUpdates.Iterator.AsNumericDocValues(iterator), iterator);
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
        where DocValuesInstance : DocValuesIterator
    {
        private readonly DocValuesFieldUpdates.Iterator updateIterator;
        // merged docID
        private int docIDOut = -1;
        // docID from our original doc values
        private int docIDOnDisk = -1;
        // docID from our updates
        private int updateDocID = -1;
        private FixedBitSet scratch;
        private readonly DocValuesInstance onDiskDocValues;
        private readonly DocValuesInstance updateDocValues;
        internal DocValuesInstance currentValuesSupplier;
        internal MergedDocValues(DocValuesInstance onDiskDocValues, DocValuesInstance updateDocValues, DocValuesFieldUpdates.Iterator updateIterator)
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

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (onDiskDocValues == null)
            {
                base.IntoBitSet(upTo, bitSet, offset);
                return;
            }

            // we need a scratch bitset because the param bitset doesn't allow bits to be cleared.
            if (scratch == null)
            {
                scratch = new FixedBitSet(bitSet.Length());
            }
            else
            {
                // It's OK even if bitset.length() == 0 according the contract.
                scratch = FixedBitSet.EnsureCapacityAndClear(scratch, bitSet.Length() - 1);
            }

            onDiskDocValues.IntoBitSet(upTo, scratch, offset);
            docIDOnDisk = onDiskDocValues.DocID();
            for (int doc = updateDocValues.DocID(); doc < upTo; doc = updateDocValues.NextDoc())
            {
                if (updateIterator.HasValue())
                {
                    scratch.Set(doc - offset);
                }
                else
                {
                    scratch.Clear(doc - offset);
                }
            }

            FixedBitSet.OrRange(scratch, 0, bitSet, 0, bitSet.Length());
            // Iterate to find out current doc.
            while (true)
            {
                while (updateDocValues.DocID() < docIDOnDisk && updateIterator.HasValue() == false)
                {
                    updateDocValues.NextDoc();
                }

                if (docIDOnDisk != NO_MORE_DOCS && updateDocValues.DocID() == docIDOnDisk && updateIterator.HasValue() == false)
                {
                    // value of docIDOnDisk removed
                    docIDOnDisk = onDiskDocValues.NextDoc();
                }
                else
                {
                    break;
                }
            }

            // update docIDOut and currentValuesSupplier
            updateDocID = updateDocValues.DocID();
            if (docIDOnDisk < updateDocID)
            {
                docIDOut = docIDOnDisk;
                currentValuesSupplier = onDiskDocValues;
            }
            else
            {
                docIDOut = updateDocID;
                currentValuesSupplier = updateDocValues;
            }
        }
    }

    private HashSet<string> WriteFieldInfosGen(FieldInfos fieldInfos, Lucene.Store.Directory dir, FieldInfosFormat infosFormat)
    {
        lock (this)
        {
            long nextFieldInfosGen = info.GetNextFieldInfosGen();
            string segmentSuffix = LongUtils.ToString(nextFieldInfosGen, Character.MaxRadix);
            // we write approximately that many bytes (based on Lucene46DVF):
            // HEADER + FOOTER: 40
            // 90 bytes per-field (over estimating long name and attributes map)
            long estInfosSize = 40 + 90L * fieldInfos.Count();
            Lucene.Store.IOContext infosContext = IOContext.Flush(new FlushInfo(info.info.MaxDoc(), estInfosSize));
            // separately also track which files were created for this gen
            TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
            infosFormat.Write(trackingDir, info.info, segmentSuffix, fieldInfos, infosContext);
            info.AdvanceFieldInfosGen();
            return trackingDir.GetCreatedFiles();
        }
    }

    public bool WriteFieldUpdates(Lucene.Store.Directory dir, FieldInfos.FieldNumbers fieldNumbers, long maxDelGen, InfoStream infoStream)
    {
        lock (this)
        {
            long startTimeNS = DummySystem.NanoTime();
            Dictionary<int, ISet<string>> newDVFiles = new Dictionary<int, ISet<string>>();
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

            // Do this so we can delete any created files on
            // exception; this saves all codecs from having to do it:
            TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
            try
            {
                Codec codec = info.info.GetCodec();
                // reader could be null e.g. for a just merged segment (from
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
                    // clone FieldInfos so that we can update their dvGen separately from
                    // the reader's infos and write them to a new fieldInfos_gen file.
                    int maxFieldNumber = -1;
                    Dictionary<string, FieldInfo> byName = new Dictionary<string, FieldInfo>();
                    foreach (FieldInfo fi in reader.GetFieldInfos())
                    {
                        // cannot use builder.add(fi) because it does not preserve
                        // the local field number. Field numbers can be different from
                        // the global ones if the segment was created externally (and added to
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
                                throw new InvalidOperationException("fi.GetDocValuesType()==update.type");
                        }
                        else
                        {
                            // the field is not present in this segment so we clone the global field
                            // (which is guaranteed to exist) and remaps its field number locally.
                            FieldInfo fi = fieldNumbers.ConstructFieldInfo(update.field, update.type, maxFieldNumber + 1);
                            if (!(fi != null))
                                throw new InvalidOperationException("fi!=null");
                            maxFieldNumber++;
                            byName.Put(fi.name, fi);
                        }
                    }

                    fieldInfos = new FieldInfos(byName.Values().ToArray());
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
            }
            catch (Exception t)
            {
                // Advance only the nextWriteFieldInfosGen and nextWriteDocValuesGen, so
                // that a 2nd attempt to write will write to a new file
                info.AdvanceNextWriteFieldInfosGen();
                info.AdvanceNextWriteDocValuesGen();
                // Delete any partially created file(s):
                foreach (string fileName in trackingDir.GetCreatedFiles())
                {
                    IOUtils.DeleteFilesSuppressingExceptions(t, dir, fileName);
                }

                throw;
            }

            // Prune the now-written DV updates:
            long bytesFreed = 0;
            List<string> toRemove = new List<string>();
            IEnumerator<KeyValuePair<string, IList<DocValuesFieldUpdates>>> it = pendingDVUpdates.EntrySet().GetEnumerator();
            while (it.MoveNext())
            {
                KeyValuePair<string, IList<DocValuesFieldUpdates>> ent = it.Current;
                int upto = 0;
                IList<DocValuesFieldUpdates> newUpdates = new List<DocValuesFieldUpdates>();
                IList<DocValuesFieldUpdates> updates = ent.GetValue();

                foreach (DocValuesFieldUpdates update in updates)
                {
                    if (update.delGen > maxDelGen)
                    {
                        // not yet applied
                        newUpdates.Add(update);
                        //updates[upto] = update;
                        upto++;
                    }
                    else
                    {
                        bytesFreed += update.RamBytesUsed();
                    }
                }

                if (upto == 0)
                {
                    toRemove.Add(ent.Key);
                    //it.Remove();
                }
                else
                {
                    for (int i = 0; i < newUpdates.Count; i++)
                    {
                        updates[i] = newUpdates[i];
                    }
                    updates.SubList(upto, updates.Count).Clear();
                }
            }

            foreach(var item in toRemove)
            {
                pendingDVUpdates.Remove(item);
            }
            long bytes = ramBytesUsed.AddAndGet(-bytesFreed);
            if (!(bytes >= 0))
                throw new InvalidOperationException("bytes>=0");
            // writing field updates succeeded
            if (!(fieldInfosFiles != null))
                throw new InvalidOperationException("fieldInfosFiles!=null");
            info.SetFieldInfosFiles(fieldInfosFiles);
            // update the doc-values updates files. the files map each field to its set
            // of files, hence we copy from the existing map all fields w/ updates that
            // were not updated in this session, and add new mappings for fields that
            // were updated now.
            if (!(newDVFiles.IsEmpty() == false))
                throw new InvalidOperationException("newDVFiles.IsEmpty()==false");
            foreach (var e in info.GetDocValuesUpdatesFiles().EntrySet())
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
                infoStream.Message("BD", String.Format(Locale.ROOT, "done write field updates for seg={0}; took {1:F3}s; new files: {2}", info, (DummySystem.NanoTime() - startTimeNS) / (double)(TimeUnit.SECONDS.ToNanos(1)), newDVFiles));
            }

            return true;
        }
    }

    private FieldInfo CloneFieldInfo(FieldInfo fi, int fieldNumber)
    {
        return new FieldInfo(fi.name, fieldNumber, fi.HasTermVectors(), fi.OmitsNorms(), fi.HasPayloads(), fi.GetIndexOptions(), fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), fi.GetDocValuesGen(), new Dictionary<string, string>(fi.Attributes()), fi.GetPointDimensionCount(), fi.GetPointIndexDimensionCount(), fi.GetPointNumBytes(), fi.GetVectorDimension(), fi.GetVectorEncoding(), fi.GetVectorSimilarityFunction(), fi.IsSoftDeletesField(), fi.IsParentField());
    }

    private SegmentReader CreateNewReaderWithLatestLiveDocs(SegmentReader reader)
    {
        if (!(reader != null))
            throw new InvalidOperationException("reader!=null");
        if (!(ThreadingUtils.HoldsLock(this)))
            throw new InvalidOperationException(Thread.CurrentThread.GetName());
        SegmentReader newReader = new SegmentReader(info, reader, pendingDeletes.GetLiveDocs(), pendingDeletes.GetHardLiveDocs(), pendingDeletes.NumDocs(), true);
        try
        {
            pendingDeletes.OnNewReader(newReader, info);
            reader.DecRef();
        }
        catch (Exception t)
        {
            newReader.DecRef();
            throw;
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
            // This ensures any newly resolved doc value updates while we are merging are
            // saved for re-applying after this segment is done merging:
            if (isMerging == false)
            {
                isMerging = true;
                if (!(mergingDVUpdates.IsEmpty()))
                    throw new InvalidOperationException("mergingDVUpdates.IsEmpty()");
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
    internal MergePolicy.MergeReader GetReaderForMerge(Lucene.Store.IOContext context, IOConsumer<MergePolicy.MergeReader> readerConsumer)
    {
        lock (this)
        {
            // We must carry over any still-pending DV updates because they were not
            // successfully written, e.g. because there was a hole in the delGens,
            // or they arrived after we wrote all DVs for merge but before we set
            // isMerging here:
            foreach (KeyValuePair<string, IList<DocValuesFieldUpdates>> ent in pendingDVUpdates.EntrySet())
            {
                IList<DocValuesFieldUpdates> mergingUpdates = mergingDVUpdates.GetValueOrDefault(ent.GetKey());
                if (mergingUpdates == null)
                {
                    mergingUpdates = new List<DocValuesFieldUpdates>();
                    mergingDVUpdates.Put(ent.GetKey(), mergingUpdates);
                }

                mergingUpdates.AddAll(ent.GetValue());
            }

            SegmentReader reader = GetReader(context);
            if (pendingDeletes.NeedsRefresh(reader) || reader.GetSegmentInfo().GetDelGen() != pendingDeletes.info.GetDelGen())
            {
                // beware of zombies:
                if (!(pendingDeletes.GetLiveDocs() != null))
                    throw new InvalidOperationException("pendingDeletes.GetLiveDocs()!=null");
                reader = CreateNewReaderWithLatestLiveDocs(reader);
            }

            if (!(pendingDeletes.VerifyDocCounts(reader)))
                throw new InvalidOperationException("pendingDeletes.VerifyDocCounts(reader)");
            MergePolicy.MergeReader mergeReader = new MergePolicy.MergeReader(reader, pendingDeletes.GetHardLiveDocs());
            readerConsumer(mergeReader);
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
            // We must atomically (in single sync'd block) clear isMerging when we return the DV updates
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
            return pendingDeletes.IsFullyDeleted(this.GetLatestReader);
        }
    }

    internal bool KeepFullyDeletedSegment(MergePolicy mergePolicy)
    {
        return mergePolicy.KeepFullyDeletedSegment(this.GetLatestReader);
    }
}
