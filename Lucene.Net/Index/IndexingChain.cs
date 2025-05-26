using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using static Org.Apache.Lucene.Util.BytesRefHash;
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
internal sealed class IndexingChain : Accountable
{
    internal readonly Counter bytesUsed = Counter.NewCounter();
    internal readonly FieldInfos.Builder fieldInfos;
    // Writes postings and term vectors:
    internal readonly TermsHash termsHash;
    // Shared pool for doc-value terms
    internal readonly ByteBlockPool docValuesBytePool;
    // Writes stored fields
    internal readonly StoredFieldsConsumer storedFieldsConsumer;
    internal readonly VectorValuesConsumer vectorValuesConsumer;
    internal readonly TermVectorsConsumer termVectorsWriter;
    // NOTE: I tried using Hash Map<String,PerField>
    // but it was ~2% slower on Wiki and Geonames with Java
    // 1.7.0_25:
    private PerField[] fieldHash = new PerField[2];
    private int hashMask = 1;
    private int totalFieldCount;
    private long nextFieldGen;
    // Holds fields seen in each document
    private PerField[] fields = new PerField[1];
    private PerField[] docFields = new PerField[2];
    private readonly InfoStream infoStream;
    private readonly ByteBlockPool.Allocator byteBlockAllocator;
    private readonly LiveIndexWriterConfig indexWriterConfig;
    private readonly int indexCreatedVersionMajor;
    private readonly Action<Exception> abortingExceptionConsumer;
    private bool hasHitAbortingException;
    internal IndexingChain(int indexCreatedVersionMajor, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, Org.Apache.Lucene.Store.Directory directory, FieldInfos.Builder fieldInfos, LiveIndexWriterConfig indexWriterConfig, Action<Exception> abortingExceptionConsumer)
    {
        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
        byteBlockAllocator = new ByteBlockPool.DirectTrackingAllocator(bytesUsed);
        IntBlockPool.Allocator intBlockAllocator = new IntBlockAllocator(bytesUsed);
        this.indexWriterConfig = indexWriterConfig;
        if (!(segmentInfo.GetIndexSort() == indexWriterConfig.GetIndexSort()))
            Debug.Fail("segmentInfo.GetIndexSort()==indexWriterConfig.GetIndexSort()");
        this.fieldInfos = fieldInfos;
        this.infoStream = indexWriterConfig.GetInfoStream();
        this.abortingExceptionConsumer = abortingExceptionConsumer;
        this.vectorValuesConsumer = new VectorValuesConsumer(indexWriterConfig.GetCodec(), directory, segmentInfo, infoStream);
        if (segmentInfo.GetIndexSort() == null)
        {
            storedFieldsConsumer = new StoredFieldsConsumer(indexWriterConfig.GetCodec(), directory, segmentInfo);
            termVectorsWriter = new TermVectorsConsumer(intBlockAllocator, byteBlockAllocator, directory, segmentInfo, indexWriterConfig.GetCodec());
        }
        else
        {
            storedFieldsConsumer = new SortingStoredFieldsConsumer(indexWriterConfig.GetCodec(), directory, segmentInfo);
            termVectorsWriter = new SortingTermVectorsConsumer(intBlockAllocator, byteBlockAllocator, directory, segmentInfo, indexWriterConfig.GetCodec());
        }

        termsHash = new FreqProxTermsWriter(intBlockAllocator, byteBlockAllocator, bytesUsed, termVectorsWriter);
        docValuesBytePool = new ByteBlockPool(byteBlockAllocator);
    }

    private void OnAbortingException(Exception th)
    {
        if (!(th != null))
            Debug.Fail("th!=null");
        this.hasHitAbortingException = true;
        abortingExceptionConsumer.Accept(th);
    }

    private LeafReader GetDocValuesLeafReader()
    {
        return new AnonymousDocValuesLeafReader(this);
    }

    private sealed class AnonymousDocValuesLeafReader : DocValuesLeafReader
    {
        public override NumericDocValues GetNumericDocValues(string field)
        {
            PerField pf = this.pclass.GetPerField(field);
            if (pf == null)
            {
                return null;
            }

            if (pf.fieldInfo.GetDocValuesType() == DocValuesType.NUMERIC)
            {
                return (NumericDocValues)(pf.docValuesWriter.GetDocValues());
            }

            return null;
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            PerField pf = this.pclass.GetPerField(field);
            if (pf == null)
            {
                return null;
            }

            if (pf.fieldInfo.GetDocValuesType() == DocValuesType.BINARY)
            {
                return (BinaryDocValues)(pf.docValuesWriter.GetDocValues());
            }

            return null;
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            PerField pf = this.pclass.GetPerField(field);
            if (pf == null)
            {
                return null;
            }

            if (pf.fieldInfo.GetDocValuesType() == DocValuesType.SORTED)
            {
                return (SortedDocValues)(pf.docValuesWriter.GetDocValues());
            }

            return null;
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            PerField pf = this.pclass.GetPerField(field);
            if (pf == null)
            {
                return null;
            }

            if (pf.fieldInfo.GetDocValuesType() == DocValuesType.SORTED_NUMERIC)
            {
                return (SortedNumericDocValues)(pf.docValuesWriter.GetDocValues());
            }

            return null;
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            PerField pf = this.pclass.GetPerField(field);
            if (pf == null)
            {
                return null;
            }

            if (pf.fieldInfo.GetDocValuesType() == DocValuesType.SORTED_SET)
            {
                return (SortedSetDocValues)(pf.docValuesWriter.GetDocValues());
            }

            return null;
        }

        public override FieldInfos GetFieldInfos()
        {
            return this.pclass.fieldInfos.Finish();
        }

        private readonly IndexingChain pclass;
        public AnonymousDocValuesLeafReader(IndexingChain pclass)
        {
            this.pclass = pclass;
        }
    }

    private Org.Apache.Lucene.Index.Sorter.DocMap MaybeSortSegment(SegmentWriteState state)
    {
        Sort indexSort = state.segmentInfo.GetIndexSort();
        if (indexSort == null)
        {
            return null;
        }

        LeafReader docValuesReader = GetDocValuesLeafReader();
        Func<IndexSorter.DocComparator, IndexSorter.DocComparator> comparatorWrapper = Function.Identity();
        if (state.segmentInfo.GetHasBlocks() && state.fieldInfos.GetParentField() != null)
        {
            DocIdSetIterator readerValues = docValuesReader.GetNumericDocValues(state.fieldInfos.GetParentField());
            if (readerValues == null)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("missing doc values for parent field \"" + state.fieldInfos.GetParentField() + "\"", "IndexingChain");
            }

            Org.Apache.Lucene.Util.BitSet parents = BitSet.Of(readerValues, state.segmentInfo.MaxDoc());
            comparatorWrapper = ((@in) => ((docID1, docID2) => @in.Compare(parents.NextSetBit(docID1), parents.NextSetBit(docID2))));
        }

        if (state.segmentInfo.GetHasBlocks() && state.fieldInfos.GetParentField() == null && indexCreatedVersionMajor >= Version.LUCENE_10_0_0.major)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("parent field is not set but the index has blocks and uses index sorting. indexCreatedVersionMajor: " + indexCreatedVersionMajor, "IndexingChain");
        }

        IList<IndexSorter.DocComparator> comparators = new List();
        for (int i = 0; i < indexSort.GetSort().Length; i++)
        {
            SortField sortField = indexSort.GetSort()[i];
            Org.Apache.Lucene.Index.IndexSorter sorter = sortField.GetIndexSorter();
            if (sorter == null)
            {
                throw new NotSupportedException("Cannot sort index using sort field " + sortField);
            }

            IndexSorter.DocComparator docComparator = sorter.GetDocComparator(docValuesReader, state.segmentInfo.MaxDoc());
            comparators.Add(comparatorWrapper.Apply(docComparator));
        }

        Org.Apache.Lucene.Index.Sorter sorter = new Org.Apache.Lucene.Index.Sorter(indexSort);
        // returns null if the documents are already sorted
        return sorter.Sort(state.segmentInfo.MaxDoc(), comparators.ToArray<IndexSorter.DocComparator[]>());
    }

    internal Org.Apache.Lucene.Index.Sorter.DocMap Flush(SegmentWriteState state)
    {
        // NOTE: caller (DocumentsWriterPerThread) handles
        // aborting on any exception from this method
        Org.Apache.Lucene.Index.Sorter.DocMap sortMap = MaybeSortSegment(state);
        int maxDoc = state.segmentInfo.MaxDoc();
        long t0 = System.NanoTime();
        WriteNorms(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write norms");
        }

        SegmentReadState readState = new SegmentReadState(state.directory, state.segmentInfo, state.fieldInfos, IOContext.DEFAULT, state.segmentSuffix);
        t0 = System.NanoTime();
        WriteDocValues(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write docValues");
        }

        t0 = System.NanoTime();
        WritePoints(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write points");
        }

        t0 = System.NanoTime();
        vectorValuesConsumer.Flush(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write vectors");
        }

        // it's possible all docs hit non-aborting exceptions...
        t0 = System.NanoTime();
        storedFieldsConsumer.Finish(maxDoc);
        storedFieldsConsumer.Flush(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to finish stored fields");
        }

        t0 = System.NanoTime();
        Dictionary<string, TermsHashPerField> fieldsToFlush = new Dictionary();
        for (int i = 0; i < fieldHash.Length; i++)
        {
            PerField perField = fieldHash[i];
            while (perField != null)
            {
                if (perField.invertState != null)
                {
                    fieldsToFlush.Put(perField.fieldInfo.name, perField.termsHashPerField);
                }

                perField = perField.next;
            }
        }

        using (NormsProducer norms = readState.fieldInfos.HasNorms() ? state.segmentInfo.GetCodec().NormsFormat().NormsProducer(readState) : null)
        {
            NormsProducer normsMergeInstance = null;
            if (norms != null)
            {
                // Use the merge instance in order to reuse the same IndexInput for all terms
                normsMergeInstance = norms.GetMergeInstance();
            }

            termsHash.Flush(fieldsToFlush, state, sortMap, normsMergeInstance);
        }

        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write postings and finish vectors");
        }

        // Important to save after asking consumer to flush so
        // consumer can alter the FieldInfo* if necessary.  EG,
        // FreqProxTermsWriter does this with
        // FieldInfo.storePayload.
        t0 = System.NanoTime();
        indexWriterConfig.GetCodec().FieldInfosFormat().Write(state.directory, state.segmentInfo, "", state.fieldInfos, IOContext.DEFAULT);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(System.NanoTime() - t0) + " ms to write fieldInfos");
        }

        return sortMap;
    }

    /// <summary>
    /// Writes all buffered points.
    /// </summary>
    private void WritePoints(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        PointsWriter pointsWriter = null;
        bool success = false;
        try
        {
            for (int i = 0; i < fieldHash.Length; i++)
            {
                PerField perField = fieldHash[i];
                while (perField != null)
                {
                    if (perField.pointValuesWriter != null)
                    {
                        // We could have initialized pointValuesWriter, but failed to write even a single doc
                        if (perField.fieldInfo.GetPointDimensionCount() > 0)
                        {
                            if (pointsWriter == null)
                            {
                                // lazy init
                                PointsFormat fmt = state.segmentInfo.GetCodec().PointsFormat();
                                if (fmt == null)
                                {
                                    throw new InvalidOperationException("field=\"" + perField.fieldInfo.name + "\" was indexed as points but codec does not support points");
                                }

                                pointsWriter = fmt.FieldsWriter(state);
                            }

                            perField.pointValuesWriter.Flush(state, sortMap, pointsWriter);
                        }

                        perField.pointValuesWriter = null;
                    }

                    perField = perField.next;
                }
            }

            if (pointsWriter != null)
            {
                pointsWriter.Finish();
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(pointsWriter);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(pointsWriter);
            }
        }
    }

    /// <summary>
    /// Writes all buffered doc values (called from {@link #flush}).
    /// </summary>
    private void WriteDocValues(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        DocValuesConsumer dvConsumer = null;
        bool success = false;
        try
        {
            for (int i = 0; i < fieldHash.Length; i++)
            {
                PerField perField = fieldHash[i];
                while (perField != null)
                {
                    if (perField.docValuesWriter != null)
                    {
                        if (perField.fieldInfo.GetDocValuesType() == DocValuesType.NONE)
                        {
                            // BUG
                            throw new InvalidOperationException("segment=" + state.segmentInfo + ": field=\"" + perField.fieldInfo.name + "\" has no docValues but wrote them");
                        }

                        if (dvConsumer == null)
                        {
                            // lazy init
                            DocValuesFormat fmt = state.segmentInfo.GetCodec().DocValuesFormat();
                            dvConsumer = fmt.FieldsConsumer(state);
                        }

                        perField.docValuesWriter.Flush(state, sortMap, dvConsumer);
                        perField.docValuesWriter = null;
                    }
                    else if (perField.fieldInfo != null && perField.fieldInfo.GetDocValuesType() != DocValuesType.NONE)
                    {
                        // BUG
                        throw new InvalidOperationException("segment=" + state.segmentInfo + ": field=\"" + perField.fieldInfo.name + "\" has docValues but did not write them");
                    }

                    perField = perField.next;
                }
            }

            // TODO: catch missing DV fields here?  else we have
            // null/"" depending on how docs landed in segments?
            // but we can't detect all cases, and we should leave
            // this behavior undefined. dv is not "schemaless": it's column-stride.
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(dvConsumer);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(dvConsumer);
            }
        }

        if (state.fieldInfos.HasDocValues() == false)
        {
            if (dvConsumer != null)
            {
                // BUG
                throw new InvalidOperationException("segment=" + state.segmentInfo + ": fieldInfos has no docValues but wrote them");
            }
        }
        else if (dvConsumer == null)
        {
            // BUG
            throw new InvalidOperationException("segment=" + state.segmentInfo + ": fieldInfos has docValues but did not wrote them");
        }
    }

    private void WriteNorms(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        bool success = false;
        NormsConsumer normsConsumer = null;
        try
        {
            if (state.fieldInfos.HasNorms())
            {
                NormsFormat normsFormat = state.segmentInfo.GetCodec().NormsFormat();
                if (!(normsFormat != null))
                    Debug.Fail("normsFormat!=null");
                normsConsumer = normsFormat.NormsConsumer(state);
                foreach (FieldInfo fi in state.fieldInfos)
                {
                    PerField perField = GetPerField(fi.name);
                    if (!(perField != null))
                        Debug.Fail("perField!=null");
                    // we must check the final value of omitNorms for the fieldinfo: it could have
                    // changed for this field since the first time we added it.
                    if (fi.OmitsNorms() == false && fi.GetIndexOptions() != IndexOptions.NONE)
                    {
                        if (!(perField.norms != null))
                            Debug.Fail("field=" + fi.name);
                        perField.norms.Finish(state.segmentInfo.MaxDoc());
                        perField.norms.Flush(state, sortMap, normsConsumer);
                    }
                }
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(normsConsumer);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(normsConsumer);
            }
        }
    }

    internal void Abort()
    {
        // finalizer will e.g. close any open files in the term vectors writer:
        try
        {
            using (IDisposable finalizer = termsHash.Abort())
            {
                storedFieldsConsumer.Abort();
                vectorValuesConsumer.Abort();
            }
        }
        finally
        {
            DummyArrays.Fill(fieldHash, null);
        }
    }

    private void Rehash()
    {
        int newHashSize = (fieldHash.Length * 2);
        if (!(newHashSize > fieldHash.Length))
            Debug.Fail("newHashSize>fieldHash.length");
        PerField[] newHashArray = new PerField[newHashSize];
        // Rehash
        int newHashMask = newHashSize - 1;
        for (int j = 0; j < fieldHash.Length; j++)
        {
            PerField fp0 = fieldHash[j];
            while (fp0 != null)
            {
                int hashPos2 = fp0.fieldName.GetHashCode() & newHashMask;
                PerField nextFP0 = fp0.next;
                fp0.next = newHashArray[hashPos2];
                newHashArray[hashPos2] = fp0;
                fp0 = nextFP0;
            }
        }

        fieldHash = newHashArray;
        hashMask = newHashMask;
    }

    /// <summary>
    /// Calls StoredFieldsWriter.startDocument, aborting the segment if it hits any exception.
    /// </summary>
    private void StartStoredFields(int docID)
    {
        try
        {
            storedFieldsConsumer.StartDocument(docID);
        }
        catch (Exception th)
        {
            OnAbortingException(th);
            throw th;
        }
    }

    /// <summary>
    /// Calls StoredFieldsWriter.finishDocument, aborting the segment if it hits any exception.
    /// </summary>
    private void FinishStoredFields()
    {
        try
        {
            storedFieldsConsumer.FinishDocument();
        }
        catch (Exception th)
        {
            OnAbortingException(th);
            throw th;
        }
    }

    internal void ProcessDocument(int docID, IEnumerable<IndexableField> document)
    {
        // number of unique fields by names (collapses multiple field instances by the same name)
        int fieldCount = 0;
        // number of unique fields indexed with postings
        int indexedFieldCount = 0;
        long fieldGen = nextFieldGen++;
        int docFieldIdx = 0;
        // NOTE: we need two passes here, in case there are
        // multi-valued fields, because we must process all
        // instances of a given field at once, since the
        // analyzer is free to reuse TokenStream across fields
        // (i.e., we cannot have more than one TokenStream
        // running "at once"):
        termsHash.StartDocument();
        StartStoredFields(docID);
        try
        {
            // 1st pass over doc fields – verify that doc schema matches the index schema
            // build schema for each unique doc field
            foreach (IndexableField field in document)
            {
                IndexableFieldType fieldType = field.FieldType();
                bool isReserved = field.GetType() == typeof(ReservedField);
                PerField pf = GetOrAddPerField(field.Name(), false);
                if (pf.reserved != isReserved)
                {
                    throw new ArgumentException("\"" + field.Name() + "\" is a reserved field and should not be added to any document");
                }

                if (pf.fieldGen != fieldGen)
                {
                    // first time we see this field in this document
                    fields[fieldCount++] = pf;
                    pf.fieldGen = fieldGen;
                    pf.Reset(docID);
                }

                if (docFieldIdx >= docFields.Length)
                    OversizeDocFields();
                docFields[docFieldIdx++] = pf;
                UpdateDocFieldSchema(field.Name(), pf.schema, fieldType);
            }

            // For each field, if it's the first time we see this field in this segment,
            // initialize its FieldInfo.
            // If we have already seen this field, verify that its schema
            // within the current doc matches its schema in the index.
            for (int i = 0; i < fieldCount; i++)
            {
                PerField pf = fields[i];
                if (pf.fieldInfo == null)
                {
                    InitializeFieldInfo(pf);
                }
                else
                {
                    pf.schema.AssertSameSchema(pf.fieldInfo);
                }
            }

            // 2nd pass over doc fields – index each field
            // also count the number of unique fields indexed with postings
            docFieldIdx = 0;
            foreach (IndexableField field in document)
            {
                if (ProcessField(docID, field, docFields[docFieldIdx]))
                {
                    fields[indexedFieldCount] = docFields[docFieldIdx];
                    indexedFieldCount++;
                }

                docFieldIdx++;
            }
        }
        finally
        {
            if (hasHitAbortingException == false)
            {
                // Finish each indexed field name seen in the document:
                for (int i = 0; i < indexedFieldCount; i++)
                {
                    fields[i].Finish(docID);
                }

                FinishStoredFields();
                // TODO: for broken docs, optimize termsHash.finishDocument
                try
                {
                    termsHash.FinishDocument(docID);
                }
                catch (Exception th)
                {
                    // Must abort, on the possibility that on-disk term
                    // vectors are now corrupt:
                    abortingExceptionConsumer.Accept(th);
                    throw th;
                }
            }
        }
    }

    private void OversizeDocFields()
    {
        PerField[] newDocFields = new PerField[ArrayUtil.Oversize(docFields.Length + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
        Array.Copy(docFields, 0, newDocFields, 0, docFields.Length);
        docFields = newDocFields;
    }

    private void InitializeFieldInfo(PerField pf)
    {
        // Create and add a new fieldInfo to fieldInfos for this segment.
        // During the creation of FieldInfo there is also verification of the correctness of all its
        // parameters.
        // If the fieldInfo doesn't exist in globalFieldNumbers for the whole index,
        // it will be added there.
        // If the field already exists in globalFieldNumbers (i.e. field present in other segments),
        // we check consistency of its schema with schema for the whole index.
        FieldSchema s = pf.schema;
        if (indexWriterConfig.GetIndexSort() != null && s.docValuesType != DocValuesType.NONE)
        {
            Sort indexSort = indexWriterConfig.GetIndexSort();
            ValidateIndexSortDVType(indexSort, pf.fieldName, s.docValuesType);
        }

        if (s.vectorDimension != 0)
        {
            ValidateMaxVectorDimension(pf.fieldName, s.vectorDimension, indexWriterConfig.GetCodec().KnnVectorsFormat().GetMaxDimensions(pf.fieldName));
        }

        FieldInfo fi = fieldInfos.Add(new FieldInfo(pf.fieldName, -1, s.storeTermVector, s.omitNorms, false, s.indexOptions, s.docValuesType, s.docValuesSkipIndex, -1, s.attributes, s.pointDimensionCount, s.pointIndexDimensionCount, s.pointNumBytes, s.vectorDimension, s.vectorEncoding, s.vectorSimilarityFunction, pf.fieldName.Equals(fieldInfos.GetSoftDeletesFieldName()), pf.fieldName.Equals(fieldInfos.GetParentFieldName())));
        pf.SetFieldInfo(fi);
        if (fi.GetIndexOptions() != IndexOptions.NONE)
        {
            pf.SetInvertState();
        }

        DocValuesType dvType = fi.GetDocValuesType();
        switch (dvType)
        {
            case NONE:
                break;
            case NUMERIC:
                pf.docValuesWriter = new NumericDocValuesWriter(fi, bytesUsed);
                break;
            case BINARY:
                pf.docValuesWriter = new BinaryDocValuesWriter(fi, bytesUsed);
                break;
            case SORTED:
                pf.docValuesWriter = new SortedDocValuesWriter(fi, bytesUsed, docValuesBytePool);
                break;
            case SORTED_NUMERIC:
                pf.docValuesWriter = new SortedNumericDocValuesWriter(fi, bytesUsed);
                break;
            case SORTED_SET:
                pf.docValuesWriter = new SortedSetDocValuesWriter(fi, bytesUsed, docValuesBytePool);
                break;
            default:
                throw new InvalidOperationException("unrecognized DocValues.Type: " + dvType);
                break;
        }

        if (fi.GetPointDimensionCount() != 0)
        {
            pf.pointValuesWriter = new PointValuesWriter(bytesUsed, fi);
        }

        if (fi.GetVectorDimension() != 0)
        {
            try
            {
                pf.knnFieldVectorsWriter = vectorValuesConsumer.AddField(fi);
            }
            catch (Exception th)
            {
                OnAbortingException(th);
                throw th;
            }
        }
    }

    /// <summary>
    /// Index each field Returns {@code true}, if we are indexing a unique field with postings
    /// </summary>
    private bool ProcessField(int docID, IndexableField field, PerField pf)
    {
        IndexableFieldType fieldType = field.FieldType();
        bool indexedField = false;
        // Invert indexed fields
        if (fieldType.IndexOptions() != IndexOptions.NONE)
        {
            if (pf.first)
            {
                // first time we see this field in this doc
                pf.Invert(docID, field, true);
                pf.first = false;
                indexedField = true;
            }
            else
            {
                pf.Invert(docID, field, false);
            }
        }

        // Add stored fields
        if (fieldType.Stored())
        {
            StoredValue storedValue = field.StoredValue();
            if (storedValue == null)
            {
                throw new ArgumentException("Cannot store a null value");
            }
            else if (storedValue.GetType() == StoredValue.Type.STRING && storedValue.GetStringValue().Length() > IndexWriter.MAX_STORED_STRING_LENGTH)
            {
                throw new ArgumentException("stored field \"" + field.Name() + "\" is too large (" + storedValue.GetStringValue().Length() + " characters) to store");
            }

            try
            {
                storedFieldsConsumer.WriteField(pf.fieldInfo, storedValue);
            }
            catch (Exception th)
            {
                OnAbortingException(th);
                throw th;
            }
        }

        DocValuesType dvType = fieldType.DocValuesType();
        if (dvType != DocValuesType.NONE)
        {
            IndexDocValue(docID, pf, dvType, field);
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            pf.pointValuesWriter.AddPackedValue(docID, field.BinaryValue());
        }

        if (fieldType.VectorDimension() != 0)
        {
            IndexVectorValue(docID, pf, fieldType.VectorEncoding(), field);
        }

        return indexedField;
    }

    /// <summary>
    /// Returns a previously created {@link PerField}, absorbing the type information from {@link
    /// FieldType}, and creates a new {@link PerField} if this field name wasn't seen yet.
    /// </summary>
    private PerField GetOrAddPerField(string fieldName, bool reserved)
    {
        int hashPos = fieldName.GetHashCode() & hashMask;
        PerField pf = fieldHash[hashPos];
        while (pf != null && pf.fieldName.Equals(fieldName) == false)
        {
            pf = pf.next;
        }

        if (pf == null)
        {
            // first time we encounter field with this name in this segment
            FieldSchema schema = new FieldSchema(fieldName);
            pf = new PerField(fieldName, indexCreatedVersionMajor, schema, indexWriterConfig.GetSimilarity(), indexWriterConfig.GetInfoStream(), indexWriterConfig.GetAnalyzer(), reserved);
            pf.next = fieldHash[hashPos];
            fieldHash[hashPos] = pf;
            totalFieldCount++;
            // At most 50% load factor:
            if (totalFieldCount >= fieldHash.Length / 2)
            {
                Rehash();
            }

            if (totalFieldCount > fields.Length)
            {
                PerField[] newFields = new PerField[ArrayUtil.Oversize(totalFieldCount, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
                Array.Copy(fields, 0, newFields, 0, fields.Length);
                fields = newFields;
            }
        }

        return pf;
    }

    // update schema for field as seen in a particular document
    private static void UpdateDocFieldSchema(string fieldName, FieldSchema schema, IndexableFieldType fieldType)
    {
        if (fieldType.IndexOptions() != IndexOptions.NONE)
        {
            schema.SetIndexOptions(fieldType.IndexOptions(), fieldType.OmitNorms(), fieldType.StoreTermVectors());
        }
        else
        {
            // TODO: should this be checked when a fieldType is created?
            VerifyUnIndexedFieldType(fieldName, fieldType);
        }

        if (fieldType.DocValuesType() != DocValuesType.NONE)
        {
            schema.SetDocValues(fieldType.DocValuesType(), fieldType.DocValuesSkipIndexType());
        }
        else if (fieldType.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE)
        {
            throw new ArgumentException("field '" + schema.name + "' cannot have docValuesSkipIndexType=" + fieldType.DocValuesSkipIndexType() + " without doc values");
        }

        if (fieldType.PointDimensionCount() != 0)
        {
            schema.SetPoints(fieldType.PointDimensionCount(), fieldType.PointIndexDimensionCount(), fieldType.PointNumBytes());
        }

        if (fieldType.VectorDimension() != 0)
        {
            schema.SetVectors(fieldType.VectorEncoding(), fieldType.VectorSimilarityFunction(), fieldType.VectorDimension());
        }

        if (fieldType.GetAttributes() != null && fieldType.GetAttributes().IsEmpty() == false)
        {
            schema.UpdateAttributes(fieldType.GetAttributes());
        }
    }

    private static void VerifyUnIndexedFieldType(string name, IndexableFieldType ft)
    {
        if (ft.StoreTermVectors())
        {
            throw new ArgumentException("cannot store term vectors " + "for a field that is not indexed (field=\"" + name + "\")");
        }

        if (ft.StoreTermVectorPositions())
        {
            throw new ArgumentException("cannot store term vector positions " + "for a field that is not indexed (field=\"" + name + "\")");
        }

        if (ft.StoreTermVectorOffsets())
        {
            throw new ArgumentException("cannot store term vector offsets " + "for a field that is not indexed (field=\"" + name + "\")");
        }

        if (ft.StoreTermVectorPayloads())
        {
            throw new ArgumentException("cannot store term vector payloads " + "for a field that is not indexed (field=\"" + name + "\")");
        }
    }

    private static void ValidateMaxVectorDimension(string fieldName, int vectorDim, int maxVectorDim)
    {
        if (vectorDim > maxVectorDim)
        {
            throw new ArgumentException("Field [" + fieldName + "] vector's dimensions must be <= [" + maxVectorDim + "]; got " + vectorDim);
        }
    }

    private void ValidateIndexSortDVType(Sort indexSort, string fieldToValidate, DocValuesType dvType)
    {
        foreach (SortField sortField in indexSort.GetSort())
        {
            Org.Apache.Lucene.Index.IndexSorter sorter = sortField.GetIndexSorter();
            if (sorter == null)
            {
                throw new InvalidOperationException("Cannot sort index with sort order " + sortField);
            }

            sorter.GetDocComparator(new AnonymousDocValuesLeafReader1(), 0);
        }
    }

    private sealed class AnonymousDocValuesLeafReader1 : DocValuesLeafReader
    {
        public override NumericDocValues GetNumericDocValues(string field)
        {
            if (Objects.Equals(field, fieldToValidate) && dvType != DocValuesType.NUMERIC)
            {
                throw new ArgumentException("SortField " + sortField + " expected field [" + field + "] to be NUMERIC but it is [" + dvType + "]");
            }

            return DocValues.EmptyNumeric();
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            if (Objects.Equals(field, fieldToValidate) && dvType != DocValuesType.BINARY)
            {
                throw new ArgumentException("SortField " + sortField + " expected field [" + field + "] to be BINARY but it is [" + dvType + "]");
            }

            return DocValues.EmptyBinary();
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            if (Objects.Equals(field, fieldToValidate) && dvType != DocValuesType.SORTED)
            {
                throw new ArgumentException("SortField " + sortField + " expected field [" + field + "] to be SORTED but it is [" + dvType + "]");
            }

            return DocValues.EmptySorted();
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            if (Objects.Equals(field, fieldToValidate) && dvType != DocValuesType.SORTED_NUMERIC)
            {
                throw new ArgumentException("SortField " + sortField + " expected field [" + field + "] to be SORTED_NUMERIC but it is [" + dvType + "]");
            }

            return DocValues.EmptySortedNumeric();
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            if (Objects.Equals(field, fieldToValidate) && dvType != DocValuesType.SORTED_SET)
            {
                throw new ArgumentException("SortField " + sortField + " expected field [" + field + "] to be SORTED_SET but it is [" + dvType + "]");
            }

            return DocValues.EmptySortedSet();
        }

        public override FieldInfos GetFieldInfos()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Called from processDocument to index one field's doc value
    /// </summary>
    private void IndexDocValue(int docID, PerField fp, DocValuesType dvType, IndexableField field)
    {
        switch (dvType)
        {
            case NUMERIC:
                if (field.NumericValue() == null)
                {
                    throw new ArgumentException("field=\"" + fp.fieldInfo.name + "\": null value not allowed");
                }

                ((NumericDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.NumericValue().LongValue());
                break;
            case BINARY:
                ((BinaryDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case SORTED:
                ((SortedDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case SORTED_NUMERIC:
                ((SortedNumericDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.NumericValue().LongValue());
                break;
            case SORTED_SET:
                ((SortedSetDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case NONE:
            default:
                throw new InvalidOperationException("unrecognized DocValues.Type: " + dvType);
                break;
        }
    }

    private void IndexVectorValue(int docID, PerField pf, VectorEncoding vectorEncoding, IndexableField field)
    {
        switch (vectorEncoding)
        {
            case BYTE:
                ((KnnFieldVectorsWriter<byte[]>)(pf.knnFieldVectorsWriter)).AddValue(docID, ((KnnByteVectorField)(field)).VectorValue());
            case FLOAT32:
                ((KnnFieldVectorsWriter<float[]>)(pf.knnFieldVectorsWriter)).AddValue(docID, ((KnnFloatVectorField)(field)).VectorValue());
        }
    }

    /// <summary>
    /// Returns a previously created {@link PerField}, or null if this field name wasn't seen yet.
    /// </summary>
    private PerField GetPerField(string name)
    {
        int hashPos = name.GetHashCode() & hashMask;
        PerField fp = fieldHash[hashPos];
        while (fp != null && !fp.fieldName.Equals(name))
        {
            fp = fp.next;
        }

        return fp;
    }

    public long RamBytesUsed()
    {
        return bytesUsed.Get() + storedFieldsConsumer.accountable.RamBytesUsed() + termVectorsWriter.accountable.RamBytesUsed() + vectorValuesConsumer.GetAccountable().RamBytesUsed();
    }

    public Collection<Accountable> GetChildResources()
    {
        return List.Of(storedFieldsConsumer.accountable, termVectorsWriter.accountable, vectorValuesConsumer.GetAccountable());
    }

    /// <summary>
    /// NOTE: not static: accesses at least docState, termsHash.
    /// </summary>
    private sealed class PerField : IComparable<PerField>
    {
        internal readonly string fieldName;
        internal readonly int indexCreatedVersionMajor;
        internal readonly FieldSchema schema;
        internal readonly bool reserved;
        internal FieldInfo fieldInfo;
        internal readonly Similarity similarity;
        internal FieldInvertState invertState;
        internal TermsHashPerField termsHashPerField;
        // Non-null if this field ever had doc values in this
        // segment:
        internal DocValuesWriter<object> docValuesWriter;
        // Non-null if this field ever had points in this segment:
        internal PointValuesWriter pointValuesWriter;
        // Non-null if this field had vectors in this segment
        internal KnnFieldVectorsWriter<object> knnFieldVectorsWriter;
        /// <summary>
        /// We use this to know when a PerField is seen for the first time in the current document.
        /// </summary>
        internal long fieldGen = -1;
        // Used by the hash table
        internal PerField next;
        // Lazy init'd:
        internal NormValuesWriter norms;
        // reused
        internal TokenStream tokenStream;
        private readonly InfoStream infoStream;
        private readonly Analyzer analyzer;
        // first in a document
        private bool first;
        internal PerField(string fieldName, int indexCreatedVersionMajor, FieldSchema schema, Similarity similarity, InfoStream infoStream, Analyzer analyzer, bool reserved)
        {
            this.fieldName = fieldName;
            this.indexCreatedVersionMajor = indexCreatedVersionMajor;
            this.schema = schema;
            this.similarity = similarity;
            this.infoStream = infoStream;
            this.analyzer = analyzer;
            this.reserved = reserved;
        }

        internal void Reset(int docId)
        {
            first = true;
            schema.Reset(docId);
        }

        internal void SetFieldInfo(FieldInfo fieldInfo)
        {
            if (!(this.fieldInfo == null))
                Debug.Fail("this.fieldInfo==null");
            this.fieldInfo = fieldInfo;
        }

        internal void SetInvertState()
        {
            invertState = new FieldInvertState(indexCreatedVersionMajor, fieldInfo.name, fieldInfo.GetIndexOptions());
            termsHashPerField = this.pclass.termsHash.AddField(invertState, fieldInfo);
            if (fieldInfo.OmitsNorms() == false)
            {
                if (!(norms == null))
                    Debug.Fail("norms==null");
                // Even if no documents actually succeed in setting a norm, we still write norms for this
                // segment
                norms = new NormValuesWriter(fieldInfo, this.pclass.bytesUsed);
            }

            if (fieldInfo.HasTermVectors())
            {
                this.pclass.termVectorsWriter.SetHasVectors();
            }
        }

        public int CompareTo(PerField other)
        {
            return this.fieldName.CompareTo(other.fieldName);
        }

        public void Finish(int docID)
        {
            if (fieldInfo.OmitsNorms() == false)
            {
                long normValue;
                if (invertState.length == 0)
                {
                    // the field exists in this document, but it did not have
                    // any indexed tokens, so we assign a default value of zero
                    // to the norm
                    normValue = 0;
                }
                else
                {
                    normValue = similarity.ComputeNorm(invertState);
                    if (normValue == 0)
                    {
                        throw new InvalidOperationException("Similarity " + similarity + " return 0 for non-empty field");
                    }
                }

                norms.AddValue(docID, normValue);
            }

            termsHashPerField.Finish();
        }

        /// <summary>
        /// Inverts one field for one document; first is true if this is the first time we are seeing
        /// this field name in this document.
        /// </summary>
        public void Invert(int docID, IndexableField field, bool first)
        {
            if (!(field.FieldType().IndexOptions().CompareTo(IndexOptions.DOCS) >= 0))
                Debug.Fail("field.FieldType().IndexOptions().CompareTo(IndexOptions.DOCS)>=0");
            if (first)
            {
                // First time we're seeing this field (indexed) in this document
                invertState.Reset();
            }

            switch (field.InvertableType())
            {
                case BINARY:
                    InvertTerm(docID, field, first);
                    break;
                case TOKEN_STREAM:
                    InvertTokenStream(docID, field, first);
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        private void InvertTokenStream(int docID, IndexableField field, bool first)
        {
            bool analyzed = field.FieldType().Tokenized() && analyzer != null;
            /*
             * To assist people in tracking down problems in analysis components, we wish to write the field name to the infostream
             * when we fail. We expect some caller to eventually deal with the real exception, so we don't want any 'catch' clauses,
             * but rather a finally that takes note of the problem.
             */
            bool succeededInProcessingField = false;
            try
            {
                using (TokenStream stream = tokenStream = field.TokenStream(analyzer, tokenStream))
                {
                    // reset the TokenStream to the first token
                    stream.Reset();
                    invertState.SetAttributeSource(stream);
                    termsHashPerField.Start(field, first);
                    while (stream.IncrementToken())
                    {
                        int posIncr = invertState.posIncrAttribute.GetPositionIncrement();
                        invertState.position += posIncr;
                        if (invertState.position < invertState.lastPosition)
                        {
                            if (posIncr == 0)
                            {
                                throw new ArgumentException("first position increment must be > 0 (got 0) for field '" + field.Name() + "'");
                            }
                            else if (posIncr < 0)
                            {
                                throw new ArgumentException("position increment must be >= 0 (got " + posIncr + ") for field '" + field.Name() + "'");
                            }
                            else
                            {
                                throw new ArgumentException("position overflowed int.MaxValue (got posIncr=" + posIncr + " lastPosition=" + invertState.lastPosition + " position=" + invertState.position + ") for field '" + field.Name() + "'");
                            }
                        }
                        else if (invertState.position > IndexWriter.MAX_POSITION)
                        {
                            throw new ArgumentException("position " + invertState.position + " is too large for field '" + field.Name() + "': max allowed position is " + IndexWriter.MAX_POSITION);
                        }

                        invertState.lastPosition = invertState.position;
                        if (posIncr == 0)
                        {
                            invertState.numOverlap++;
                        }

                        int startOffset = invertState.offset + invertState.offsetAttribute.StartOffset();
                        int endOffset = invertState.offset + invertState.offsetAttribute.EndOffset();
                        if (startOffset < invertState.lastStartOffset || endOffset < startOffset)
                        {
                            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset, and offsets must not go backwards " + "startOffset=" + startOffset + ",endOffset=" + endOffset + ",lastStartOffset=" + invertState.lastStartOffset + " for field '" + field.Name() + "'");
                        }

                        invertState.lastStartOffset = startOffset;
                        try
                        {
                            invertState.length = Math.AddExact(invertState.length, invertState.termFreqAttribute.GetTermFrequency());
                        }
                        catch (ArithmeticException ae)
                        {
                            throw new ArgumentException("too many tokens for field \"" + field.Name() + "\"", ae);
                        }

                        // System.out.println("  term=" + invertState.termAttribute);
                        // If we hit an exception in here, we abort
                        // all buffered documents since the last
                        // flush, on the likelihood that the
                        // internal state of the terms hash is now
                        // corrupt and should not be flushed to a
                        // new segment:
                        try
                        {
                            termsHashPerField.Add(invertState.termAttribute.GetBytesRef(), docID);
                        }
                        catch (MaxBytesLengthExceededException e)
                        {
                            byte[] prefix = new byte[30];
                            BytesRef bigTerm = invertState.termAttribute.GetBytesRef();
                            Array.Copy(bigTerm.bytes, bigTerm.offset, prefix, 0, 30);
                            string msg = "Document contains at least one immense term in field=\"" + fieldInfo.name + "\" (whose UTF8 encoding is longer than the max length " + IndexWriter.MAX_TERM_LENGTH + "), all of which were skipped.  Please correct the analyzer to not produce such terms.  The prefix of the first immense term is: '" + DummyArrays.ToString(prefix) + "...', original message: " + e.GetMessage();
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "ERROR: " + msg);
                            }

                            // Document will be deleted above:
                            throw new ArgumentException(msg, e);
                        }
                        catch (Exception th)
                        {
                            this.pclass.OnAbortingException(th);
                            throw th;
                        }
                    }

                    // trigger streams to perform end-of-stream operations
                    stream.End();
                    // TODO: maybe add some safety? then again, it's already checked
                    // when we come back around to the field...
                    invertState.position += invertState.posIncrAttribute.GetPositionIncrement();
                    invertState.offset += invertState.offsetAttribute.EndOffset();
                    /* if there is an exception coming through, we won't set this to true here:*/
                    succeededInProcessingField = true;
                }
            }
            finally
            {
                if (!succeededInProcessingField && infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "An exception was thrown while processing field " + fieldInfo.name);
                }
            }

            if (analyzed)
            {
                invertState.position += analyzer.GetPositionIncrementGap(fieldInfo.name);
                invertState.offset += analyzer.GetOffsetGap(fieldInfo.name);
            }
        }

        private void InvertTerm(int docID, IndexableField field, bool first)
        {
            BytesRef binaryValue = field.BinaryValue();
            if (binaryValue == null)
            {
                throw new ArgumentException("Field " + field.Name() + " returns TERM for invertableType() and null for binaryValue(), which is illegal");
            }

            IndexableFieldType fieldType = field.FieldType();
            if (fieldType.Tokenized() || fieldType.IndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) > 0 || fieldType.StoreTermVectorPositions() || fieldType.StoreTermVectorOffsets() || fieldType.StoreTermVectorPayloads())
            {
                throw new ArgumentException("Fields that are tokenized or index proximity data must produce a non-null TokenStream, but " + field.Name() + " did not");
            }

            invertState.SetAttributeSource(null);
            invertState.position++;
            invertState.length++;
            termsHashPerField.Start(field, first);
            invertState.length = Math.AddExact(invertState.length, 1);
            try
            {
                termsHashPerField.Add(binaryValue, docID);
            }
            catch (MaxBytesLengthExceededException e)
            {
                byte[] prefix = new byte[30];
                Array.Copy(binaryValue.bytes, binaryValue.offset, prefix, 0, 30);
                string msg = "Document contains at least one immense term in field=\"" + fieldInfo.name + "\" (whose length is longer than the max length " + IndexWriter.MAX_TERM_LENGTH + "), all of which were skipped. The prefix of the first immense term is: '" + DummyArrays.ToString(prefix) + "...'";
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "ERROR: " + msg);
                }

                throw new ArgumentException(msg, e);
            }
        }

        private readonly IndexingChain pclass;
    }

    internal DocIdSetIterator GetHasDocValues(string field)
    {
        PerField perField = GetPerField(field);
        if (perField != null)
        {
            if (perField.docValuesWriter != null)
            {
                if (perField.fieldInfo.GetDocValuesType() == DocValuesType.NONE)
                {
                    return null;
                }

                return perField.docValuesWriter.GetDocValues();
            }
        }

        return null;
    }

    private class IntBlockAllocator : IntBlockPool.Allocator
    {
        private readonly Counter bytesUsed;
        internal IntBlockAllocator(Counter bytesUsed) : base(IntBlockPool.INT_BLOCK_SIZE)
        {
            this.bytesUsed = bytesUsed;
        }

        /* Allocate another int[] from the shared pool */
        public override int[] GetIntBlock()
        {
            int[] b = new int[IntBlockPool.INT_BLOCK_SIZE];
            bytesUsed.AddAndGet(IntBlockPool.INT_BLOCK_SIZE * sizeof(int));
            return b;
        }

        public override void RecycleIntBlocks(int[][] blocks, int offset, int length)
        {
            bytesUsed.AddAndGet(-(length * (IntBlockPool.INT_BLOCK_SIZE * sizeof(int))));
        }
    }

    /// <summary>
    /// A schema of the field in the current document. With every new document this schema is reset. As
    /// the document fields are processed, we update the schema with options encountered in this
    /// document. Once the processing for the document is done, we compare the built schema of the
    /// current document with the corresponding FieldInfo (FieldInfo is built on a first document in
    /// the segment where we encounter this field). If there is inconsistency, we raise an error. This
    /// ensures that a field has the same data structures across all documents.
    /// </summary>
    private sealed class FieldSchema
    {
        private readonly string name;
        private int docID = 0;
        private readonly Dictionary<string, string> attributes = new Dictionary();
        private bool omitNorms = false;
        private bool storeTermVector = false;
        private IndexOptions indexOptions = IndexOptions.NONE;
        private DocValuesType docValuesType = DocValuesType.NONE;
        private DocValuesSkipIndexType docValuesSkipIndex = DocValuesSkipIndexType.NONE;
        private int pointDimensionCount = 0;
        private int pointIndexDimensionCount = 0;
        private int pointNumBytes = 0;
        private int vectorDimension = 0;
        private VectorEncoding vectorEncoding = VectorEncoding.FLOAT32;
        private VectorSimilarityFunction vectorSimilarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        private static string errMsg = "Inconsistency of field data structures across documents for field ";
        internal FieldSchema(string name)
        {
            this.name = name;
        }

        private void AssertSame(string label, bool expected, bool given)
        {
            if (expected != given)
            {
                RaiseNotSame(label, expected, given);
            }
        }

        private void AssertSame(string label, int expected, int given)
        {
            if (expected != given)
            {
                RaiseNotSame(label, expected, given);
            }
        }

        private void AssertSame<T>(string label, T expected, T given)
            where T : Enum<object>
        {
            if (expected != given)
            {
                RaiseNotSame(label, expected, given);
            }
        }

        private void RaiseNotSame(string label, object expected, object given)
        {
            throw new ArgumentException(errMsg + "[" + name + "] of doc [" + docID + "]. " + label + ": expected '" + expected + "', but it has '" + given + "'.");
        }

        internal void UpdateAttributes(Dictionary<string, string> attrs)
        {
            attrs.ForEach(((k, v) => this.attributes.Put(k, v)));
        }

        internal void SetIndexOptions(IndexOptions newIndexOptions, bool newOmitNorms, bool newStoreTermVector)
        {
            if (indexOptions == IndexOptions.NONE)
            {
                indexOptions = newIndexOptions;
                omitNorms = newOmitNorms;
                storeTermVector = newStoreTermVector;
            }
            else
            {
                AssertSame("index options", indexOptions, newIndexOptions);
                AssertSame("omit norms", omitNorms, newOmitNorms);
                AssertSame("store term vector", storeTermVector, newStoreTermVector);
            }
        }

        internal void SetDocValues(DocValuesType newDocValuesType, DocValuesSkipIndexType newDocValuesSkipIndex)
        {
            if (docValuesType == DocValuesType.NONE)
            {
                this.docValuesType = newDocValuesType;
                this.docValuesSkipIndex = newDocValuesSkipIndex;
            }
            else
            {
                AssertSame("doc values type", docValuesType, newDocValuesType);
                AssertSame("doc values skip index type", docValuesSkipIndex, newDocValuesSkipIndex);
            }
        }

        internal void SetPoints(int dimensionCount, int indexDimensionCount, int numBytes)
        {
            if (pointIndexDimensionCount == 0)
            {
                pointDimensionCount = dimensionCount;
                pointIndexDimensionCount = indexDimensionCount;
                pointNumBytes = numBytes;
            }
            else
            {
                AssertSame("point dimension", pointDimensionCount, dimensionCount);
                AssertSame("point index dimension", pointIndexDimensionCount, indexDimensionCount);
                AssertSame("point num bytes", pointNumBytes, numBytes);
            }
        }

        internal void SetVectors(VectorEncoding encoding, VectorSimilarityFunction similarityFunction, int dimension)
        {
            if (vectorDimension == 0)
            {
                this.vectorEncoding = encoding;
                this.vectorSimilarityFunction = similarityFunction;
                this.vectorDimension = dimension;
            }
            else
            {
                AssertSame("vector encoding", vectorEncoding, encoding);
                AssertSame("vector similarity function", vectorSimilarityFunction, similarityFunction);
                AssertSame("vector dimension", vectorDimension, dimension);
            }
        }

        internal void Reset(int doc)
        {
            docID = doc;
            omitNorms = false;
            storeTermVector = false;
            indexOptions = IndexOptions.NONE;
            docValuesType = DocValuesType.NONE;
            pointDimensionCount = 0;
            pointIndexDimensionCount = 0;
            pointNumBytes = 0;
            vectorDimension = 0;
            vectorEncoding = VectorEncoding.FLOAT32;
            vectorSimilarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        }

        internal void AssertSameSchema(FieldInfo fi)
        {
            AssertSame("index options", fi.GetIndexOptions(), indexOptions);
            AssertSame("omit norms", fi.OmitsNorms(), omitNorms);
            AssertSame("store term vector", fi.HasTermVectors(), storeTermVector);
            AssertSame("doc values type", fi.GetDocValuesType(), docValuesType);
            AssertSame("doc values skip index type", fi.DocValuesSkipIndexType(), docValuesSkipIndex);
            AssertSame("vector similarity function", fi.GetVectorSimilarityFunction(), vectorSimilarityFunction);
            AssertSame("vector encoding", fi.GetVectorEncoding(), vectorEncoding);
            AssertSame("vector dimension", fi.GetVectorDimension(), vectorDimension);
            AssertSame("point dimension", fi.GetPointDimensionCount(), pointDimensionCount);
            AssertSame("point index dimension", fi.GetPointIndexDimensionCount(), pointIndexDimensionCount);
            AssertSame("point num bytes", fi.GetPointNumBytes(), pointNumBytes);
        }
    }

    /// <summary>
    /// Wraps the given field in a reserved field and registers it as reserved. Only DWPT should do
    /// this to mark fields as private / reserved to prevent this fieldname to be used from the outside
    /// of the IW / DWPT eco-system
    /// </summary>
    internal ReservedField<T> MarkAsReserved<T>(T field)
        where T : IndexableField
    {
        GetOrAddPerField(field.Name(), true);
        return new ReservedField<T>(field);
    }

    internal sealed class ReservedField<T> : IndexableField
    {
        private readonly T @delegate;
        private ReservedField(T @delegate)
        {
            this.@delegate = @delegate;
        }

        internal T GetDelegate()
        {
            return @delegate;
        }

        public string Name()
        {
            return @delegate.Name();
        }

        public IndexableFieldType FieldType()
        {
            return @delegate.FieldType();
        }

        public TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return @delegate.TokenStream(analyzer, reuse);
        }

        public BytesRef BinaryValue()
        {
            return @delegate.BinaryValue();
        }

        public string StringValue()
        {
            return @delegate.StringValue();
        }

        public CharSequence GetCharSequenceValue()
        {
            return @delegate.GetCharSequenceValue();
        }

        public System.IO.TextReader ReaderValue()
        {
            return @delegate.ReaderValue();
        }

        public Number NumericValue()
        {
            return @delegate.NumericValue();
        }

        public StoredValue StoredValue()
        {
            return @delegate.StoredValue();
        }

        public InvertableType InvertableType()
        {
            return @delegate.InvertableType();
        }
    }
}