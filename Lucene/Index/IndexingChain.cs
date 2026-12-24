using System.Runtime.CompilerServices;
using J2N;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Document;
using Lucene.Document.Column;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Document.Column.LongColumn.NumericKindEnum;
using static Lucene.Index.DocValuesType;
using static Lucene.Util.BytesRefHash;

namespace Lucene.Index;

internal sealed class IndexingChain : Accountable
{
    internal readonly Counter bytesUsed = Counter.NewCounter();
    internal readonly FieldInfos.Builder fieldInfos;
    // Writes postings and term vectors:
    internal readonly TermsHash termsHash;
    // Shared pool for doc-value terms
    internal readonly ByteBlockPool docValuesBytePool;
    // Shared scratch buffers for dense points encoding
    internal readonly SharedIndexingScratch sharedIndexingScratch;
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
    private readonly PerField parentPf;
    private readonly NumericDocValuesField parentField;
    private bool hasHitAbortingException;
    internal IndexingChain(int indexCreatedVersionMajor, Lucene.Index.SegmentInfo segmentInfo, Lucene.Store.Directory directory, FieldInfos.Builder fieldInfos, LiveIndexWriterConfig indexWriterConfig, Action<Exception> abortingExceptionConsumer)
    {
        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
        byteBlockAllocator = new ByteBlockPool.DirectTrackingAllocator(bytesUsed);
        IntBlockPool.Allocator intBlockAllocator = new IntBlockAllocator(bytesUsed);
        this.indexWriterConfig = indexWriterConfig;
        if (Asserts.Enabled && !(segmentInfo.GetIndexSort() == indexWriterConfig.GetIndexSort()))
            throw new InvalidOperationException("segmentInfo.GetIndexSort()==indexWriterConfig.GetIndexSort()");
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
        sharedIndexingScratch = new SharedIndexingScratch(bytesUsed);
        if (indexWriterConfig.GetParentField() != null)
        {
            this.parentField = new NumericDocValuesField(indexWriterConfig.GetParentField(), -1);
            parentPf = GetOrAddPerField(this.parentField.Name());
            UpdateDocFieldSchema(this.parentField.Name(), parentPf.schema, this.parentField.FieldType());
        }
        else
        {
            this.parentField = null;
            this.parentPf = null;
        }
    }

    private void OnAbortingException(Exception th)
    {
        if (Asserts.Enabled && !(th != null))
            throw new InvalidOperationException("th!=null");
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
            if (pf == null || pf.fieldInfo == null)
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
            if (pf == null || pf.fieldInfo == null)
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
            if (pf == null || pf.fieldInfo == null)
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
            if (pf == null || pf.fieldInfo == null)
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
            if (pf == null || pf.fieldInfo == null)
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

    private Sorter.PackableDocMap MaybeSortSegment(SegmentWriteState state)
    {
        Sort indexSort = state.segmentInfo.GetIndexSort();
        if (indexSort == null)
        {
            return null;
        }

        LeafReader docValuesReader = GetDocValuesLeafReader();
        Func<IndexSorter.DocComparator, IndexSorter.DocComparator> comparatorWrapper = v => v;
        if (state.segmentInfo.GetHasBlocks() && state.fieldInfos.GetParentField() != null)
        {
            DocIdSetIterator readerValues = docValuesReader.GetNumericDocValues(state.fieldInfos.GetParentField());
            if (readerValues == null)
            {
                throw new Lucene.Index.CorruptIndexException("missing doc values for parent field \"" + state.fieldInfos.GetParentField() + "\"", "IndexingChain");
            }

            Lucene.Util.BitSet parents = Util.BitSet.Of(readerValues, state.segmentInfo.MaxDoc());
            comparatorWrapper = ((@in) => ((docID1, docID2) => @in(parents.NextSetBit(docID1), parents.NextSetBit(docID2))));
        }

        if (state.segmentInfo.GetHasBlocks() && state.fieldInfos.GetParentField() == null && indexCreatedVersionMajor >= Util.Version.LUCENE_10_0_0.major)
        {
            throw new Lucene.Index.CorruptIndexException("parent field is not set but the index has blocks and uses index sorting. indexCreatedVersionMajor: " + indexCreatedVersionMajor, "IndexingChain");
        }

        IList<IndexSorter.DocComparator> comparators = new List<IndexSorter.DocComparator>();
        for (int i = 0; i < indexSort.GetSort().Length; i++)
        {
            SortField sortField = indexSort.GetSort()[i];
            Lucene.Index.IndexSorter idxsorter = sortField.GetIndexSorter();
            if (idxsorter == null)
            {
                throw new NotSupportedException("Cannot sort index using sort field " + sortField);
            }

            IndexSorter.DocComparator docComparator = idxsorter.GetDocComparator(docValuesReader, state.segmentInfo.MaxDoc());
            comparators.Add(comparatorWrapper.Apply(docComparator));
        }

        Lucene.Index.Sorter sorter = new Lucene.Index.Sorter(indexSort);
        // returns null if the documents are already sorted
        return sorter.SortAndLeaveUnpacked(state.segmentInfo.MaxDoc(), comparators.ToArray());
    }

    internal Sorter.PackableDocMap Flush(SegmentWriteState state)
    {
        // NOTE: caller (DocumentsWriterPerThread) handles
        // aborting on any exception from this method
        Sorter.PackableDocMap sortMap = MaybeSortSegment(state);
        int maxDoc = state.segmentInfo.MaxDoc();
        long t0 = DummySystem.NanoTime();
        WriteNorms(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write norms");
        }

        SegmentReadState readState = new SegmentReadState(state.directory, state.segmentInfo, state.fieldInfos, IOContext.DEFAULT, state.segmentSuffix);
        t0 = DummySystem.NanoTime();
        WriteDocValues(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write docValues");
        }

        t0 = DummySystem.NanoTime();
        WritePoints(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write points");
        }

        t0 = DummySystem.NanoTime();
        vectorValuesConsumer.Flush(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write vectors");
        }

        // it's possible all docs hit non-aborting exceptions...
        t0 = DummySystem.NanoTime();
        storedFieldsConsumer.Finish(maxDoc);
        storedFieldsConsumer.Flush(state, sortMap);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to finish stored fields");
        }

        t0 = DummySystem.NanoTime();
        Dictionary<string, TermsHashPerField> fieldsToFlush = new Dictionary<string, TermsHashPerField>();
        foreach (PerField outerPerField in fieldHash)
        {
            PerField perField = outerPerField;
            while (perField != null)
            {
                if (perField.invertState != null)
                {
                    fieldsToFlush.Put(perField.fieldInfo.name, perField.termsHashPerField);
                }

                perField = perField.next;
            }
        }

        NormsProducer norms = readState.fieldInfos.HasNorms() ? state.segmentInfo.GetCodec().NormsFormat().NormsProducer(readState) : null;
        try
        {
            NormsProducer normsMergeInstance = null;
            if (norms != null)
            {
                // Use the merge instance in order to reuse the same IndexInput for all terms
                normsMergeInstance = norms.GetMergeInstance();
            }

            termsHash.Flush(fieldsToFlush, state, sortMap, normsMergeInstance);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, norms);
            throw;
        }

        norms?.Dispose();

        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write postings and finish vectors");
        }

        // Important to save after asking consumer to flush so
        // consumer can alter the FieldInfo* if necessary.  EG,
        // FreqProxTermsWriter does this with
        // FieldInfo.storePayload.
        t0 = DummySystem.NanoTime();
        indexWriterConfig.GetCodec().FieldInfosFormat().Write(state.directory, state.segmentInfo, "", state.fieldInfos, IOContext.DEFAULT);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to write fieldInfos");
        }

        return sortMap;
    }

    /// <summary>
    /// Writes all buffered points.
    /// </summary>
    private void WritePoints(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap)
    {
        PointsWriter pointsWriter = null;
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
                pointsWriter.Dispose();
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, pointsWriter);
            throw;
        }
    }

    /// <summary>
    /// Writes all buffered doc values (called from {@link #flush}).
    /// </summary>
    private void WriteDocValues(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap)
    {
        DocValuesConsumer dvConsumer = null;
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
            if (dvConsumer != null)
            {
                dvConsumer.Dispose();
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, dvConsumer);
            throw;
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

    private void WriteNorms(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap)
    {
        NormsConsumer normsConsumer = null;
        try
        {
            if (state.fieldInfos.HasNorms())
            {
                NormsFormat normsFormat = state.segmentInfo.GetCodec().NormsFormat();
                if (Asserts.Enabled && !(normsFormat != null))
                    throw new InvalidOperationException("normsFormat!=null");
                normsConsumer = normsFormat.NormsConsumer(state);
                foreach (FieldInfo fi in state.fieldInfos)
                {
                    PerField perField = GetPerField(fi.name);
                    if (Asserts.Enabled && !(perField != null))
                        throw new InvalidOperationException("perField!=null");
                    // we must check the final value of omitNorms for the fieldinfo: it could have
                    // changed for this field since the first time we added it.
                    if (fi.OmitsNorms() == false && fi.GetIndexOptions() != IndexOptions.NONE)
                    {
                        if (Asserts.Enabled && !(perField.norms != null))
                            throw new InvalidOperationException("field=" + fi.name);
                        perField.norms.Finish(state.segmentInfo.MaxDoc());
                        perField.norms.Flush(state, sortMap, normsConsumer);
                    }
                }
            }

            if (normsConsumer != null)
            {
                normsConsumer.Dispose();
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, normsConsumer);
            throw;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal void Abort()
    {
        // finalizer will e.g. close any open files in the term vectors writer:
        try
        {
            IDisposable finalizer = WrapperUtils.Create(termsHash.Abort);
            try
            {
                storedFieldsConsumer.Abort();
                vectorValuesConsumer.Abort();
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, finalizer);
                throw;
            }

            finalizer.Dispose();
        }
        finally
        {
            DummyArrays.Fill(fieldHash, null);
        }
    }

    private void Rehash()
    {
        int newHashSize = (fieldHash.Length * 2);
        if (Asserts.Enabled && !(newHashSize > fieldHash.Length))
            throw new InvalidOperationException("newHashSize>fieldHash.length");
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
            throw;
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
            throw;
        }
    }

    internal void ProcessDocument(int docID, IEnumerable<IndexableField> document, bool lastDocInBlock)
    {
        // number of unique fields by name which need to be init in segment or full validation
        int fieldsNeedInitOrValidate = 0;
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
            // Handle the parent field first (before document fields). Its schema was already
            // set up in the constructor, so we only need to set the docID and trigger
            // initializeFieldInfo on the first encounter in this segment.
            if (parentPf != null && lastDocInBlock)
            {
                parentPf.schema.ResetJustDocId(docID);
                if (parentPf.fieldInfo == null)
                {
                    fields[fieldsNeedInitOrValidate++] = parentPf;
                }
            }

            // 1st pass over doc fields – verify that doc schema matches the index schema
            // build schema for each unique doc field
            foreach (IndexableField field in document)
            {
                string fieldName = field.Name();
                IndexableFieldType fieldType = field.FieldType();
                PerField pf = GetOrAddPerField(fieldName);
                if (pf == parentPf)
                {
                    throw new ArgumentException("\"" + fieldName + "\" is a reserved field and should not be added to any document");
                }

                if (pf.fieldGen != fieldGen)
                {
                    // first time we see this field in this document
                    pf.fieldGen = fieldGen;
                    pf.Reset(docID, fieldType);
                    if (pf.validatedFrozenFieldType == null)
                    {
                        fields[fieldsNeedInitOrValidate++] = pf;
                    }
                }
                else if (pf.MultiValueForcesDeoptimize(fieldType))
                {
                    // Multi-valued field with a different field type than the cached frozen type.
                    // Drop the validated frozen field type to force the validation path.
                    pf.validatedFrozenFieldType = null;
                    fields[fieldsNeedInitOrValidate++] = pf;
                }

                if (docFieldIdx >= docFields.Length)
                    OversizeDocFields();
                docFields[docFieldIdx++] = pf;
                if (pf.validatedFrozenFieldType == null)
                {
                    UpdateDocFieldSchema(fieldName, pf.schema, fieldType);
                }
            }

            if (fieldsNeedInitOrValidate > 0)
            {
                InitAndValidateFields(fieldsNeedInitOrValidate);
            }

            // 2nd pass – index parent field first, then document fields
            if (parentPf != null && lastDocInBlock)
            {
                // parentField is currently a NumericDocValuesField so processField always returns false
                // here, but we check defensively in case the parent field representation changes.
                if (ProcessField(docID, parentField, parentPf))
                {
                    fields[indexedFieldCount] = parentPf;
                    indexedFieldCount++;
                }
            }

            // 2nd pass – document fields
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
                try
                {
                    // Finish each indexed field name seen in the document:
                    for (int i = 0; i < indexedFieldCount; i++)
                    {
                        fields[i].Finish(docID);
                    }
                }
                finally
                {
                    FinishStoredFields();
                }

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
                    throw;
                }
            }
        }
    }

    private void InitAndValidateFields(int fieldCount)
    {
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

            pf.TrySetValidatedFrozenFieldType();
        }
    }

    private void OversizeDocFields()
    {
        PerField[] newDocFields = new PerField[ArrayUtil.Oversize(docFields.Length + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
        Array.Copy(docFields, 0, newDocFields, 0, docFields.Length);
        docFields = newDocFields;
    }

    /// <summary>
    /// Process a column-oriented batch of documents. Iterates the batch's columns, validates each
    /// column's field type, and feeds values to the appropriate DocValuesWriter.
    /// </summary>
    /// <param name = "baseDocID">the segment-level doc ID for the first document in the batch (batch-local doc
    ///     0 maps to this value)</param>
    /// <param name = "columnBatch">the column-oriented batch</param>
    internal void ProcessBatch(int baseDocID, ColumnBatch columnBatch)
    {
        int numDocs = columnBatch.NumDocs();
        bool hasRowColumns = false;
        long batchGen = nextFieldGen++;
        // First pass: validate all columns and accumulate each field's schema. A batch may carry more
        // than one column for a field name to combine distinct features (see featureMask).
        int columnIdx = 0;
        int uniqueFieldCount = 0;
        foreach (Column column in columnBatch.Columns())
        {
            string fieldName = column.Name();
            IndexableFieldType fieldType = column.FieldType();
            ColumnValidation.ValidateColumnHasIndexingFeature(fieldName, fieldType);
            switch (column)
            {
                case BinaryColumn bc:
                    ColumnValidation.ValidateBinaryColumn(bc, fieldType);
                    break;
                case LongColumn lc:
                    ColumnValidation.ValidateLongColumn(lc, fieldType);
                    break;
                case DictionaryColumn dc:
                    ColumnValidation.ValidateDictionaryColumn(dc, fieldType);
                    break;
                case VectorColumn vc:
                    ColumnValidation.ValidateVectorColumn(vc, fieldType);
                    break;
                case TokenStreamColumn tsc:
                    ColumnValidation.ValidateTokenStreamColumn(tsc, fieldType);
                    break;
                default:
                    throw new ArgumentException("Unknown column type: " + column.GetType().GetName());
                    break;
            }

            if (fieldType.IsStored || fieldType.IndexOptions != IndexOptions.NONE)
            {
                hasRowColumns = true;
            }

            PerField pf = GetOrAddPerField(fieldName);
            if (pf == parentPf)
            {
                throw new ArgumentException("\"" + fieldName + "\" is a reserved field and should not be added to any document");
            }

            if (columnIdx >= docFields.Length)
            {
                OversizeDocFields();
            }

            docFields[columnIdx++] = pf;
            int columnFeatures = ColumnValidation.FeatureMask(fieldType);
            if (pf.fieldGen != batchGen)
            {
                // First column for this field name in this batch: start a fresh schema and feature set, and
                // collect the field once so its FieldInfo is initialized/validated after the loop.
                pf.fieldGen = batchGen;
                pf.columnFeatures = (byte)(columnFeatures);
                pf.schema.Reset(baseDocID);
                fields[uniqueFieldCount++] = pf;
            }
            else
            {
                // Each indexing feature must come from a single column for a given field name.
                int overlap = pf.columnFeatures & columnFeatures;
                if (overlap != 0)
                {
                    throw new ArgumentException("ColumnBatch has multiple columns for field \"" + fieldName + "\" claiming the same indexing feature " + ColumnValidation.FeatureNames(overlap) + "; each feature may appear in at most one column.");
                }

                pf.columnFeatures |= (byte)(columnFeatures);
            }

            UpdateDocFieldSchema(fieldName, pf.schema, fieldType);
        }

        // Initialize field infos / validate schemas once per unique field name in the batch.
        if (uniqueFieldCount > 0)
        {
            InitAndValidateFields(uniqueFieldCount);
        }

        if (parentPf != null)
        {
            ProcessParentFieldForColumnBatch(baseDocID, numDocs);
        }

        // Row-oriented pass: stored fields and term inversion only. Uses fresh tuple cursors.
        if (hasRowColumns)
        {
            ProcessRowColumns(baseDocID, numDocs, columnBatch.Columns());
        }

        // Column-oriented pass: doc values, points, and vectors. Each column is asked for a fresh
        // cursor.
        int colOrientedIdx = 0;
        foreach (Column column in columnBatch.Columns())
        {
            IndexableFieldType fieldType = column.FieldType();
            if (fieldType.DocValuesType() == DocValuesType.NONE && fieldType.PointDimensionCount() == 0 && fieldType.VectorDimension() == 0)
            {
                colOrientedIdx++;
                // no column-oriented features
                continue;
            }

            PerField pf = docFields[colOrientedIdx++];
            switch (column)
            {
                case LongColumn longCol:
                    ProcessLongColumn(baseDocID, numDocs, longCol, pf, fieldType);
                    break;
                case BinaryColumn binaryCol:
                    ProcessBinaryColumn(baseDocID, numDocs, binaryCol, pf, fieldType);
                    break;
                case DictionaryColumn dictCol:
                    ProcessDictionaryColumn(baseDocID, numDocs, dictCol, pf, fieldType);
                    break;
                case VectorColumn vectorCol:
                    ProcessVectorColumn(baseDocID, numDocs, vectorCol, pf, fieldType);
                    break;
                default:
                    throw new ArgumentException("Unknown column type: " + column.GetType().GetName());
                    break;
            }
        }
    }

    private void ProcessParentFieldForColumnBatch(int baseDocID, int numDocs)
    {
        if (parentPf.fieldInfo == null)
        {
            InitializeFieldInfo(parentPf);
            parentPf.TrySetValidatedFrozenFieldType();
        }

        // Index the parent field for every document (each batch doc is an individual document,
        // not part of a block, so every doc is its own parent).
        NumericDocValuesWriter parentWriter = (NumericDocValuesWriter)(parentPf.docValuesWriter);
        parentWriter.AddRepeatValues(baseDocID, parentField.NumericValue().LongValue(), numDocs);
    }

    /// <summary>
    /// Processes row-oriented features (stored fields and term inversion) for columns that have stored
    /// or indexed fields. The outer loop iterates every batch-local doc-id in {@code [0, numDocs)} for
    /// row-eligible columns. Per-doc framing for stored fields and term inversion is gated on whether
    /// the batch actually has any stored / indexed columns: {@code hasStored} gates {@code
    /// startStoredFields}/{@code finishStoredFields} (parallel to {@code hasInverted} gating {@code
    /// termsHash}), so an indexed-only batch never forces the segment's {@code StoredFieldsWriter}
    /// into existence. {@link StoredFieldsConsumer#startDocument(int)} retroactively fills empty
    /// frames for skipped doc-ids when a later doc actually writes a stored field, preserving doc
    /// alignment across the {@code addDocument}/{@code addBatch} boundary. Doc values and points are
    /// handled separately in the column-oriented pass.
    /// </summary>
    private void ProcessRowColumns(int baseDocID, int numDocs, IEnumerable<Column> columns)
    {
        // Collect row-oriented columns. PerFields are sourced from processBatch's validation-pass
        // cache in docFields[] (indexed by original column position); rowPfIndices[] stores the
        // original index for each row-mode column so the inner loop can look up via
        // docFields[rowPfIndices[i]].
        int numRowCols = 0;
        ColumnFieldAdapter[] adapters = new ColumnFieldAdapter[4];
        int[] heads = new int[4];
        int[] rowPfIndices = new int[4];
        bool hasInverted = false;
        bool hasStored = false;
        int originalIdx = 0;
        foreach (Column column in columns)
        {
            IndexableFieldType fieldType = column.FieldType();
            if (fieldType.IsStored == false && fieldType.IndexOptions == IndexOptions.NONE)
            {
                originalIdx++;
                continue;
            }

            if (numRowCols >= adapters.Length)
            {
                adapters = ArrayUtil.Grow(adapters, numRowCols + 1);
                heads = ArrayUtil.Grow(heads, numRowCols + 1);
                rowPfIndices = ArrayUtil.Grow(rowPfIndices, numRowCols + 1);
            }

            ColumnFieldAdapter adapter = ColumnFieldAdapter.Create(column);
            adapters[numRowCols] = adapter;
            rowPfIndices[numRowCols] = originalIdx;
            heads[numRowCols] = adapter.NextDoc();
            if (fieldType.IndexOptions != IndexOptions.NONE)
            {
                hasInverted = true;
            }

            if (fieldType.IsStored)
            {
                hasStored = true;
            }

            numRowCols++;
            originalIdx++;
        }

        // Row-dense outer loop: frame every doc in [0, numDocs). Column cursors stay sparse, but the
        // per-doc framing is fixed so stored fields and termsHash stay aligned with the reserved doc
        // ids even for docs that have no row-oriented values.
        for (int batchDocID = 0; batchDocID < numDocs; batchDocID++)
        {
            int segDocID = baseDocID + batchDocID;
            long fieldGen = nextFieldGen++;
            int indexedFieldCount = 0;
            if (hasInverted)
            {
                termsHash.StartDocument();
            }

            if (hasStored)
            {
                StartStoredFields(segDocID);
            }

            try
            {
                for (int i = 0; i < numRowCols; i++)
                {
                    int head = heads[i];
                    if (head < batchDocID)
                    {
                        throw new ArgumentException("Row column \"" + adapters[i].Name() + "\" returned out-of-order batch doc-id " + head);
                    }

                    while (head == batchDocID)
                    {
                        PerField pf = docFields[rowPfIndices[i]];
                        if (pf.fieldGen != fieldGen)
                        {
                            pf.fieldGen = fieldGen;
                            pf.Reset(segDocID, adapters[i].FieldType());
                        }

                        if (InvertAndStore(segDocID, adapters[i], pf))
                        {
                            fields[indexedFieldCount] = pf;
                            indexedFieldCount++;
                        }

                        head = adapters[i].NextDoc();
                    }

                    heads[i] = head;
                }
            }
            finally
            {
                if (hasHitAbortingException == false)
                {
                    try
                    {
                        for (int i = 0; i < indexedFieldCount; i++)
                        {
                            fields[i].Finish(segDocID);
                        }
                    }
                    finally
                    {
                        if (hasStored)
                        {
                            FinishStoredFields();
                        }
                    }

                    if (hasInverted)
                    {
                        try
                        {
                            termsHash.FinishDocument(segDocID);
                        }
                        catch (Exception th)
                        {
                            abortingExceptionConsumer.Accept(th);
                            throw;
                        }
                    }
                }
            }
        }

        // Any remaining cursor head after the outer loop is a doc-id >= numDocs.
        for (int i = 0; i < numRowCols; i++)
        {
            if (heads[i] != DocIdSetIterator.NO_MORE_DOCS)
            {
                throw new ArgumentException("Row column \"" + adapters[i].Name() + "\" returned batch doc-id " + heads[i] + " which is out of range [0, " + numDocs + ")");
            }
        }
    }

    private static void ProcessLongColumn(int baseDocID, int numDocs, LongColumn column, PerField pf, IndexableFieldType fieldType)
    {
        DocValuesType dvType = fieldType.DocValuesType();
        bool hasPoints = fieldType.PointDimensionCount() != 0;
        // Dense fast path: bulk-feed DV and/or points from a values cursor.
        if (column.Density() == Column.DensityEnum.DENSE)
        {
            ProcessDenseLongColumn(baseDocID, numDocs, column, pf, dvType, hasPoints);
            return;
        }

        // Sparse, DV-only: per-doc tuple-cursor path.
        if (hasPoints == false)
        {
            LongTupleCursor tulecursor = column.Tuples();
            switch (dvType)
            {
                case NUMERIC:
                    {
                        NumericDocValuesWriter writer = (NumericDocValuesWriter)(pf.docValuesWriter);
                        int batchDocID;
                        while ((batchDocID = tulecursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                        {
                            ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                            writer.AddValue(baseDocID + batchDocID, tulecursor.LongValue());
                        }
                    }
                    break;

                case SORTED_NUMERIC:
                    {
                        SortedNumericDocValuesWriter writer = (SortedNumericDocValuesWriter)(pf.docValuesWriter);
                        int batchDocID;
                        while ((batchDocID = tulecursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                        {
                            ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                            writer.AddValue(baseDocID + batchDocID, tulecursor.LongValue());
                        }
                    }

                    break;
                default:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                    break;
            }

            return;
        }

        // Sparse, with points (+ optional numeric DV). Per-doc tuple cursor.
        LongColumn.NumericKindEnum kind = column.NumericKind();
        int byteWidth = (kind == LongColumn.NumericKindEnum.INT || kind == LongColumn.NumericKindEnum.FLOAT) ? sizeof(int) : sizeof(long);
        byte[] pointScratch = new byte[byteWidth];
        BytesRef pointBytesRef = new BytesRef(pointScratch);
        PointValuesWriter pointWriter = pf.pointValuesWriter;
        LongTupleCursor cursor = column.Tuples();
        switch (dvType)
        {
            case NONE:
                {
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        EncodeSortablePointBytes(cursor.LongValue(), kind, pointScratch);
                        pointWriter.AddPackedValue(baseDocID + batchDocID, pointBytesRef);
                    }
                }

                break;
            case NUMERIC:
                {
                    NumericDocValuesWriter dvWriter = (NumericDocValuesWriter)(pf.docValuesWriter);
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        int segDocID = baseDocID + batchDocID;
                        long raw = cursor.LongValue();
                        dvWriter.AddValue(segDocID, raw);
                        EncodeSortablePointBytes(raw, kind, pointScratch);
                        pointWriter.AddPackedValue(segDocID, pointBytesRef);
                    }
                }

                break;
            case SORTED_NUMERIC:
                {
                    SortedNumericDocValuesWriter dvWriter = (SortedNumericDocValuesWriter)(pf.docValuesWriter);
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        int segDocID = baseDocID + batchDocID;
                        long raw = cursor.LongValue();
                        dvWriter.AddValue(segDocID, raw);
                        EncodeSortablePointBytes(raw, kind, pointScratch);
                        pointWriter.AddPackedValue(segDocID, pointBytesRef);
                    }
                }

                break;
            default:
                throw new ArgumentException("LongColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                break;
        }
    }

    private static void EncodeSortablePointBytes(long raw, LongColumn.NumericKindEnum kind, byte[] scratch)
    {
        switch (kind)
        {
            case INT:
            case FLOAT:
                NumericUtils.IntToSortableBytes((int)(raw), scratch, 0);
                break;
            case LONG:
            case DOUBLE:
                NumericUtils.LongToSortableBytes(raw, scratch, 0);
                break;
        }
    }

    /// <summary>
    /// Bulk-feeds DV and/or points from a {@link LongValuesCursor} for a DENSE {@link LongColumn}.
    /// Handles every {DV, points} combination; each consumer takes its own fresh cursor.
    ///
    /// <p>Process the DV pass first: it does minimal transformation on the backing values, so the
    /// cursor's source array stays warm in cache for the heavier points pass that follows.
    /// </summary>
    private static void ProcessDenseLongColumn(int baseDocID, int numDocs, LongColumn column, PerField pf, DocValuesType dvType, bool hasPoints)
    {
        if (dvType != DocValuesType.NONE)
        {
            LongValuesCursor dvCursor = column.Values();
            ColumnValidation.CheckDenseCount(column, dvCursor.Size(), numDocs);
            switch (dvType)
            {
                case NUMERIC:
                    {
                        NumericDocValuesWriter writer = (NumericDocValuesWriter)(pf.docValuesWriter);
                        writer.AddDenseValues(baseDocID, dvCursor);
                    }

                    break;
                case SORTED_NUMERIC:
                    {
                        SortedNumericDocValuesWriter writer = (SortedNumericDocValuesWriter)(pf.docValuesWriter);
                        writer.AddDenseValues(baseDocID, dvCursor);
                    }

                    break;
                default:
                    throw new ArgumentException("LongColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                    break;
            }
        }

        if (hasPoints)
        {
            LongValuesCursor pointsCursor = column.Values();
            ColumnValidation.CheckDenseCount(column, pointsCursor.Size(), numDocs);
            LongColumn.NumericKindEnum kind = column.NumericKind();
            if (kind == LongColumn.NumericKindEnum.INT || kind == LongColumn.NumericKindEnum.FLOAT)
            {
                pf.pointValuesWriter.AddDense1DIntValues(baseDocID, pointsCursor);
            }
            else
            {
                pf.pointValuesWriter.AddDense1DLongValues(baseDocID, pointsCursor);
            }
        }
    }

    private static void ProcessBinaryColumn(int baseDocID, int numDocs, BinaryColumn column, PerField pf, IndexableFieldType fieldType)
    {
        DocValuesType dvType = fieldType.DocValuesType();
        bool hasPoints = fieldType.PointDimensionCount() != 0;
        if (column.Density() == Column.DensityEnum.DENSE)
        {
            ProcessDenseBinaryColumn(baseDocID, numDocs, column, pf, dvType, hasPoints);
            return;
        }

        PointValuesWriter pointWriter = hasPoints ? pf.pointValuesWriter : null;
        ObjectTupleCursor<BytesRef> cursor = column.Tuples();
        if (dvType == DocValuesType.NONE)
        {
            // Points only: bytes are passed through unchanged (caller is responsible for producing
            // sort-encoded bytes of the correct total length).
            int batchDocID;
            while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                pointWriter.AddPackedValue(baseDocID + batchDocID, cursor.Value());
            }

            return;
        }

        switch (dvType)
        {
            case BINARY:
                {
                    BinaryDocValuesWriter writer = (BinaryDocValuesWriter)(pf.docValuesWriter);
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        int segDocID = baseDocID + batchDocID;
                        BytesRef value = cursor.Value();
                        writer.AddValue(segDocID, value);
                        if (hasPoints)
                        {
                            pointWriter.AddPackedValue(segDocID, value);
                        }
                    }
                }

                break;
            case SORTED:
                {
                    SortedDocValuesWriter writer = (SortedDocValuesWriter)(pf.docValuesWriter);
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        int segDocID = baseDocID + batchDocID;
                        BytesRef value = cursor.Value();
                        writer.AddValue(segDocID, value);
                        if (hasPoints)
                        {
                            pointWriter.AddPackedValue(segDocID, value);
                        }
                    }
                }

                break;
            case SORTED_SET:
                {
                    SortedSetDocValuesWriter writer = (SortedSetDocValuesWriter)(pf.docValuesWriter);
                    int batchDocID;
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        int segDocID = baseDocID + batchDocID;
                        BytesRef value = cursor.Value();
                        writer.AddValue(segDocID, value);
                        if (hasPoints)
                        {
                            pointWriter.AddPackedValue(segDocID, value);
                        }
                    }
                }

                break;
            default:
                throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                break;
        }
    }

    private static void ProcessDenseBinaryColumn(int baseDocID, int numDocs, BinaryColumn column, PerField pf, DocValuesType dvType, bool hasPoints)
    {
        // DV pass first: dense values cursor
        if (dvType != DocValuesType.NONE)
        {
            BytesRefValuesCursor dvCursor = column.Values();
            ColumnValidation.CheckDenseCount(column, dvCursor.Size(), numDocs);
            switch (dvType)
            {
                case BINARY:
                    {
                        BinaryDocValuesWriter writer = (BinaryDocValuesWriter)(pf.docValuesWriter);
                        for (int i = 0; i < dvCursor.Size(); i++)
                        {
                            writer.AddValue(baseDocID + i, dvCursor.NextValue());
                        }
                    }

                    break;
                case SORTED:
                    {
                        SortedDocValuesWriter writer = (SortedDocValuesWriter)(pf.docValuesWriter);
                        for (int i = 0; i < dvCursor.Size(); i++)
                        {
                            writer.AddValue(baseDocID + i, dvCursor.NextValue());
                        }
                    }

                    break;
                case SORTED_SET:
                    {
                        SortedSetDocValuesWriter writer = (SortedSetDocValuesWriter)(pf.docValuesWriter);
                        for (int i = 0; i < dvCursor.Size(); i++)
                        {
                            writer.AddValue(baseDocID + i, dvCursor.NextValue());
                        }
                    }

                    break;
                default:
                    throw new ArgumentException("BinaryColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                    break;
            }
        }

        if (hasPoints)
        {
            // Points pass: fresh dense values cursor → bulk ND points add.
            BytesRefValuesCursor pc = column.Values();
            ColumnValidation.CheckDenseCount(column, pc.Size(), numDocs);
            pf.pointValuesWriter.AddDenseNDValues(baseDocID, pc);
        }
    }

    private static void ProcessDictionaryColumn(int baseDocID, int numDocs, DictionaryColumn column, PerField pf, IndexableFieldType fieldType)
    {
        DocValuesType dvType = fieldType.DocValuesType();
        IList<BytesRef> dict = column.Dictionary();
        switch (dvType)
        {
            case SORTED:
                {
                    SortedDocValuesWriter writer = (SortedDocValuesWriter)(pf.docValuesWriter);
                    if (column.Density() == Column.DensityEnum.DENSE)
                    {
                        OrdinalsCursor cursor = column.Values();
                        ColumnValidation.CheckDenseCount(column, cursor.Size(), numDocs);
                        writer.AddDenseOrdinalValues(baseDocID, dict, cursor);
                    }
                    else
                    {
                        writer.AddOrdinalTuples(baseDocID, dict, column.Tuples());
                    }
                }

                break;
            case SORTED_SET:
                {
                    SortedSetDocValuesWriter writer = (SortedSetDocValuesWriter)(pf.docValuesWriter);
                    OrdinalsTupleCursor cursor = column.Tuples();
                    writer.AddOrdinalTuples(baseDocID, dict, cursor);
                }

                break;
            default:
                throw new ArgumentException("DictionaryColumn \"" + column.Name() + "\" has incompatible docValuesType: " + dvType);
                break;
        }
    }

    private static void ProcessVectorColumn(int baseDocID, int numDocs, VectorColumn column, PerField pf, IndexableFieldType fieldType)
    {
        // Dense fast path: hand the writer a values cursor for the whole batch.
        if (column.Density() == Column.DensityEnum.DENSE)
        {
            ProcessDenseVectorColumn(baseDocID, numDocs, column, pf, fieldType);
            return;
        }

        VectorEncoding encoding = fieldType.VectorEncoding();
        int dimension = fieldType.VectorDimension();
        VectorSimilarityFunction similarityFunction = fieldType.VectorSimilarityFunction();
        int prevBatchDocID = -1;
        int batchDocID;
        switch (encoding)
        {
            case VectorEncoding.BYTE:
                {
                    ObjectTupleCursor<byte[]> cursor = ((VectorColumn<byte[]>)column).Tuples();
                    KnnFieldVectorsWriter<byte[]> writer = (KnnFieldVectorsWriter<byte[]>)(pf.knnFieldVectorsWriter);
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        ColumnValidation.CheckVectorDocIDStrictlyIncreasing(column, batchDocID, prevBatchDocID);
                        byte[] vec = cursor.Value();
                        ColumnValidation.CheckVectorDimension(column, vec.Length, dimension, batchDocID);
                        ColumnValidation.CheckByteVectorValue(column, vec, similarityFunction, batchDocID);
                        writer.AddValue(baseDocID + batchDocID, vec);
                        prevBatchDocID = batchDocID;
                    }
                    break;
                }

            case VectorEncoding.FLOAT16:
                {
                    ObjectTupleCursor<short[]> cursor = ((VectorColumn<short[]>)column).Tuples();
                    KnnFieldVectorsWriter<short[]> writer = (KnnFieldVectorsWriter<short[]>)(pf.knnFieldVectorsWriter);
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        ColumnValidation.CheckVectorDocIDStrictlyIncreasing(column, batchDocID, prevBatchDocID);
                        short[] vec = cursor.Value();
                        ColumnValidation.CheckVectorDimension(column, vec.Length, dimension, batchDocID);
                        ColumnValidation.CheckFloat16VectorValue(column, vec, similarityFunction, batchDocID);
                        writer.AddValue(baseDocID + batchDocID, vec);
                        prevBatchDocID = batchDocID;
                    }
                    break;
                }

            case VectorEncoding.FLOAT32:
                {
                    ObjectTupleCursor<float[]> cursor = ((VectorColumn<float[]>)column).Tuples();
                    KnnFieldVectorsWriter<float[]> writer = (KnnFieldVectorsWriter<float[]>)(pf.knnFieldVectorsWriter);
                    while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        ColumnValidation.CheckDocID(column, batchDocID, numDocs);
                        ColumnValidation.CheckVectorDocIDStrictlyIncreasing(column, batchDocID, prevBatchDocID);
                        float[] vec = cursor.Value();
                        ColumnValidation.CheckVectorDimension(column, vec.Length, dimension, batchDocID);
                        ColumnValidation.CheckFloatVectorValue(column, vec, similarityFunction, batchDocID);
                        writer.AddValue(baseDocID + batchDocID, vec);
                        prevBatchDocID = batchDocID;
                    }
                    break;
                }
        }
    }

    /// <summary>
    /// Feeds a DENSE {@link VectorColumn} to the field's vectors writer through a single {@link
    /// KnnFieldVectorsWriter#addDenseValues} call. The count and dimension are checked once per batch;
    /// the per-value checks run as the writer consumes vectors from the cursor, through {@link
    /// ValidatingVectorValuesCursor}.
    /// </summary>
    private static void ProcessDenseVectorColumn(int baseDocID, int numDocs, VectorColumn column, PerField pf, IndexableFieldType fieldType)
    {
        int consumed = fieldType.VectorEncoding() switch
        {
            VectorEncoding.BYTE => AddDenseVectors(baseDocID, numDocs, (VectorColumn<byte[]>)column, pf, fieldType, ValidatingVectorValuesCursor<byte[]>.OfBytes),
            VectorEncoding.FLOAT16 => AddDenseVectors(baseDocID, numDocs, (VectorColumn<short[]>)column, pf, fieldType, ValidatingVectorValuesCursor<short[]>.OfFloat16s),
            VectorEncoding.FLOAT32 => AddDenseVectors(baseDocID, numDocs, (VectorColumn<float[]>)column, pf, fieldType, ValidatingVectorValuesCursor<float[]>.OfFloats)
        };
        if (consumed != numDocs)
        {
            throw new InvalidOperationException("vectors writer for field \"" + column.Name() + "\" consumed " + consumed + " of " + numDocs + " dense vectors");
        }
    }

    // the body of the switch above, which Java writes out for each type
    private static int AddDenseVectors<T>(int baseDocID, int numDocs, VectorColumn<T> column, PerField pf, IndexableFieldType fieldType, Func<VectorColumn, VectorValuesCursor<T>, VectorSimilarityFunction, ValidatingVectorValuesCursor<T>> validate)
    {
        VectorValuesCursor<T> cursor = column.Values();
        ColumnValidation.CheckDenseCount(column, cursor.Size(), numDocs);
        ColumnValidation.CheckVectorCursorDimension(column, cursor.Dimension(), fieldType.VectorDimension());
        ValidatingVectorValuesCursor<T> values = validate(column, cursor, fieldType.VectorSimilarityFunction());
        ((KnnFieldVectorsWriter<T>)pf.knnFieldVectorsWriter).AddDenseValues(baseDocID, values);
        return values.Consumed();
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
            case DocValuesType.NONE:
                break;
            case DocValuesType.NUMERIC:
                pf.docValuesWriter = new NumericDocValuesWriter(fi, bytesUsed);
                break;
            case DocValuesType.BINARY:
                pf.docValuesWriter = new BinaryDocValuesWriter(fi, bytesUsed);
                break;
            case SORTED:
                pf.docValuesWriter = new SortedDocValuesWriter(fi, bytesUsed, docValuesBytePool, sharedIndexingScratch);
                break;
            case DocValuesType.SORTED_NUMERIC:
                pf.docValuesWriter = new SortedNumericDocValuesWriter(fi, bytesUsed);
                break;
            case SORTED_SET:
                pf.docValuesWriter = new SortedSetDocValuesWriter(fi, bytesUsed, docValuesBytePool, sharedIndexingScratch);
                break;
            default:
                throw new InvalidOperationException("unrecognized DocValues.Type: " + dvType);
                break;
        }

        if (fi.GetPointDimensionCount() != 0)
        {
            pf.pointValuesWriter = new PointValuesWriter(bytesUsed, fi, sharedIndexingScratch);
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
                throw;
            }
        }
    }

    /// <summary>
    /// Index each field Returns {@code true}, if we are indexing a unique field with postings
    /// </summary>
    private bool ProcessField(int docID, IndexableField field, PerField pf)
    {
        bool indexedField = InvertAndStore(docID, field, pf);
        IndexableFieldType fieldType = field.FieldType();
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
    /// Inverts indexed fields and writes stored fields. Shared by the single-doc row path ({@link
    /// #processField}) and the column-batch row pass ({@link #processRowColumns}). Returns {@code
    /// true} if this is a unique indexed field with postings.
    /// </summary>
    private bool InvertAndStore(int docID, IndexableField field, PerField pf)
    {
        IndexableFieldType fieldType = field.FieldType();
        bool indexedField = false;
        if (fieldType.IndexOptions != IndexOptions.NONE)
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

        if (fieldType.IsStored)
        {
            StoredValue storedValue = field.StoredValue();
            if (storedValue == null)
            {
                throw new ArgumentException("Cannot store a null value");
            }
            else if (storedValue.GetType() == StoredValue.Type.STRING && storedValue.GetStringValue().Length > IndexWriter.MAX_STORED_STRING_LENGTH)
            {
                throw new ArgumentException("stored field \"" + field.Name() + "\" is too large (" + storedValue.GetStringValue().Length + " characters) to store");
            }

            try
            {
                storedFieldsConsumer.WriteField(pf.fieldInfo, storedValue);
            }
            catch (Exception th)
            {
                OnAbortingException(th);
                throw;
            }
        }

        return indexedField;
    }

    /// <summary>
    /// Returns a previously created {@link PerField}, absorbing the type information from {@link
    /// FieldType}, and creates a new {@link PerField} if this field name wasn't seen yet.
    /// </summary>
    private PerField GetOrAddPerField(string fieldName)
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
            pf = new PerField(fieldName, indexCreatedVersionMajor, schema, indexWriterConfig.GetSimilarity(), indexWriterConfig.GetInfoStream(), indexWriterConfig.GetAnalyzer(), this);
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
        if (fieldType.IndexOptions != IndexOptions.NONE)
        {
            schema.SetIndexOptions(fieldType.IndexOptions, fieldType.OmitNorms, fieldType.StoreTermVectors);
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
        if (ft.StoreTermVectors)
        {
            throw new ArgumentException("cannot store term vectors " + "for a field that is not indexed (field=\"" + name + "\")");
        }

        if (ft.StoreTermVectorPositions)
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
            Lucene.Index.IndexSorter sorter = sortField.GetIndexSorter();
            if (sorter == null)
            {
                throw new InvalidOperationException("Cannot sort index with sort order " + sortField);
            }

            sorter.GetDocComparator(new AnonymousDocValuesLeafReader1(fieldToValidate, dvType, sortField), 0);
        }
    }

    private sealed class AnonymousDocValuesLeafReader1 : DocValuesLeafReader
    {
        private string fieldToValidate;
        private DocValuesType dvType;
        private SortField sortField;

        public AnonymousDocValuesLeafReader1(string fieldToValidate, DocValuesType dvType, SortField sortField)
        {
            this.fieldToValidate = fieldToValidate;
            this.dvType = dvType;
            this.sortField = sortField;
        }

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
            case DocValuesType.NUMERIC:
                if (field.NumericValue() == null)
                {
                    throw new ArgumentException("field=\"" + fp.fieldInfo.name + "\": null value not allowed");
                }

                ((NumericDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.NumericValue().LongValue());
                break;
            case DocValuesType.BINARY:
                ((BinaryDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case DocValuesType.SORTED:
                ((SortedDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case DocValuesType.SORTED_NUMERIC:
                ((SortedNumericDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.NumericValue().LongValue());
                break;
            case DocValuesType.SORTED_SET:
                ((SortedSetDocValuesWriter)(fp.docValuesWriter)).AddValue(docID, field.BinaryValue());
                break;
            case DocValuesType.NONE:
            default:
                throw new InvalidOperationException("unrecognized DocValues.Type: " + dvType);
                break;
        }
    }

    private void IndexVectorValue(int docID, PerField pf, VectorEncoding vectorEncoding, IndexableField field)
    {
        switch (vectorEncoding)
        {
            case VectorEncoding.BYTE:
                ((KnnFieldVectorsWriter<byte[]>)(pf.knnFieldVectorsWriter)).AddValue(docID, ((KnnByteVectorField)(field)).VectorValue());
                break;
            case VectorEncoding.FLOAT16:
                ((KnnFieldVectorsWriter<short[]>)pf.knnFieldVectorsWriter).AddValue(docID, ((KnnFloat16VectorField)field).VectorValue());
                break;
            case VectorEncoding.FLOAT32:
                ((KnnFieldVectorsWriter<float[]>)(pf.knnFieldVectorsWriter)).AddValue(docID, ((KnnFloatVectorField)(field)).VectorValue());
                break;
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

    public ICollection<Accountable> GetChildResources()
    {
        return ListUtils.Of(storedFieldsConsumer.accountable, termVectorsWriter.accountable, vectorValuesConsumer.GetAccountable());
    }

    /// <summary>
    /// NOTE: not static: accesses at least docState, termsHash.
    /// </summary>
    private sealed class PerField : IComparable<PerField>
    {
        internal readonly string fieldName;
        internal readonly int indexCreatedVersionMajor;
        internal readonly FieldSchema schema;
        internal FieldInfo fieldInfo;
        internal readonly Similarity similarity;
        internal FieldInvertState invertState;
        internal TermsHashPerField termsHashPerField;
        // Non-null if this field ever had doc values in this
        // segment:
        internal DocValuesWriter<DocIdSetIterator> docValuesWriter;
        // Non-null if this field ever had points in this segment:
        internal PointValuesWriter pointValuesWriter;
        // Non-null if this field had vectors in this segment
        internal KnnFieldVectorsWriter knnFieldVectorsWriter;
        /// <summary>
        /// We use this to know when a PerField is seen for the first time in the current document.
        /// </summary>
        internal long fieldGen = -1;
        /// <summary>
        /// Bit set of indexing features (as returned by {@link ColumnValidation#featureMask}) already
        /// claimed for this field name within the current {@code addBatch} call. A column batch may
        /// carry several columns for one field name to combine distinct features (e.g. a stored column
        /// plus an inverted column), but each feature — inversion, stored, doc values, points, vectors —
        /// must come from a single column. Reset to 0 on the first sighting of the name in a batch
        /// (keyed off {@code fieldGen}).
        /// </summary>
        internal byte columnFeatures;
        // Used by the hash table
        internal PerField next;
        // Lazy init'd:
        internal NormValuesWriter norms;
        // reused
        internal TokenStream tokenStream;
        private readonly InfoStream infoStream;
        private readonly Analyzer analyzer;
        // first in a document
        internal bool first;
        /// <summary>
        /// Allows IndexingChain to skip schema validation if fields keep using the same frozen field
        /// type
        /// </summary>
        internal FieldType validatedFrozenFieldType;
        private IndexableFieldType candidateFieldType;
        internal PerField(string fieldName, int indexCreatedVersionMajor, FieldSchema schema, Similarity similarity, InfoStream infoStream, Analyzer analyzer, IndexingChain pclass)
        {
            this.pclass = pclass;
            this.fieldName = fieldName;
            this.indexCreatedVersionMajor = indexCreatedVersionMajor;
            this.schema = schema;
            this.similarity = similarity;
            this.infoStream = infoStream;
            this.analyzer = analyzer;
        }

        internal void Reset(int docId, IndexableFieldType fieldType)
        {
            first = true;
            candidateFieldType = fieldType;
            if (fieldType == validatedFrozenFieldType)
            {
                schema.ResetJustDocId(docId);
            }
            else
            {
                // Encountered new FieldType. Deoptimize the schema validation skip.
                validatedFrozenFieldType = null;
                schema.Reset(docId);
            }
        }

        internal bool MultiValueForcesDeoptimize(IndexableFieldType fieldType)
        {
            return validatedFrozenFieldType != null && fieldType != validatedFrozenFieldType;
        }

        internal void TrySetValidatedFrozenFieldType()
        {
            if (Asserts.Enabled && !(fieldInfo != null))
                throw new InvalidOperationException("fieldInfo!=null");
            if (candidateFieldType is FieldType ft && ft.IsFrozen())
            {
                validatedFrozenFieldType = ft;
            }

            candidateFieldType = null;
        }

        internal void SetFieldInfo(FieldInfo fieldInfo)
        {
            if (Asserts.Enabled && !(this.fieldInfo == null))
                throw new InvalidOperationException("this.fieldInfo==null");
            this.fieldInfo = fieldInfo;
        }

        internal void SetInvertState()
        {
            invertState = new FieldInvertState(indexCreatedVersionMajor, fieldInfo.name, fieldInfo.GetIndexOptions());
            termsHashPerField = this.pclass.termsHash.AddField(invertState, fieldInfo);
            if (fieldInfo.OmitsNorms() == false)
            {
                if (Asserts.Enabled && !(norms == null))
                    throw new InvalidOperationException("norms==null");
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
            return string.CompareOrdinal(this.fieldName, other.fieldName);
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
            if (Asserts.Enabled && !(field.FieldType().IndexOptions.Subsumes(IndexOptions.DOCS)))
                throw new InvalidOperationException("field.FieldType().IndexOptions.Subsumes(IndexOptions.DOCS)");
            if (first)
            {
                // First time we're seeing this field (indexed) in this document
                invertState.Reset();
            }

            switch (field.InvertableType())
            {
                case InvertableType.BINARY:
                    InvertTerm(docID, field, first);
                    break;
                case InvertableType.TOKEN_STREAM:
                    InvertTokenStream(docID, field, first);
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        private void InvertTokenStream(int docID, IndexableField field, bool first)
        {
            bool analyzed = field.FieldType().IsTokenized && analyzer != null;
            /*
             * To assist people in tracking down problems in analysis components, we wish to write the field name to the
             * infostream
             * when we fail. We expect some caller to eventually deal with the real exception, so we don't want any 'catch'
             *  clauses,
             * but rather a finally that takes note of the problem.
             */
            bool succeededInProcessingField = false;
            try
            {
                TokenStream stream = tokenStream = field.TokenStream(analyzer, tokenStream);
                try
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
                            throw new ArgumentException("startOffset must be non-negative, and endOffset must be >= startOffset, and offsets must not go " + "backwards " + "startOffset=" + startOffset + ",endOffset=" + endOffset + ",lastStartOffset=" + invertState.lastStartOffset + " for field '" + field.Name() + "'");
                        }

                        invertState.lastStartOffset = startOffset;
                        try
                        {
                            if (fieldInfo.IsTermDocField())
                            {
                                invertState.length = checked(invertState.length + 1);
                            }
                            else
                            {
                                invertState.length = checked(invertState.length + invertState.termFreqAttribute.GetTermFrequency());
                            }
                        }
                        catch (OverflowException ae)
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
                            BytesRef bigTerm = invertState.termAttribute.GetBytesRef();
                            byte[] prefix = ArrayUtil.CopyOfSubArray(bigTerm.bytes, bigTerm.offset, bigTerm.offset + 30);
                            string msg = "Document contains at least one immense term in field=\"" + fieldInfo.name + "\" (whose UTF8 encoding is longer than the max length " + IndexWriter.MAX_TERM_LENGTH + "), all of which were skipped.  Please correct the analyzer to not produce such terms.  The " + "prefix of the first immense term is: '" + DummyArrays.ToString(prefix) + "...', original message: " + e.GetMessage();
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "ERROR: " + msg);
                            }

                            // Document will be deleted above:
                            throw new ArgumentException(msg, e);
                        }
                        catch (TermsHashPerField.DuplicateTermException e)
                        {
                            throw new ArgumentException("Document update skipped due to duplicate termdoc term", e);
                        }
                        catch (Exception th)
                        {
                            this.pclass.OnAbortingException(th);
                            throw;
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
                catch (Exception t)
                {
                    IOUtils.CloseWhileSuppressingExceptions(t, stream);
                    throw;
                }

                stream?.Dispose();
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
            if (fieldType.IsTokenized || fieldType.IndexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) || fieldType.StoreTermVectorPositions || fieldType.StoreTermVectorOffsets() || fieldType.StoreTermVectorPayloads())
            {
                throw new ArgumentException("Fields that are tokenized or index proximity data must produce a non-null TokenStream, but " + field.Name() + " did not");
            }

            invertState.SetAttributeSource(null);
            invertState.position++;
            invertState.length++;
            termsHashPerField.Start(field, first);
            invertState.length = checked(invertState.length + 1);
            try
            {
                termsHashPerField.Add(binaryValue, docID);
            }
            catch (MaxBytesLengthExceededException e)
            {
                byte[] prefix = ArrayUtil.CopyOfSubArray(binaryValue.bytes, binaryValue.offset, binaryValue.offset + 30);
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
        internal readonly string name;
        private int docID = 0;
        internal readonly Dictionary<string, string> attributes = new Dictionary<string, string>();
        internal bool omitNorms = false;
        internal bool storeTermVector = false;
        internal IndexOptions indexOptions = IndexOptions.NONE;
        internal DocValuesType docValuesType = DocValuesType.NONE;
        internal DocValuesSkipIndexType docValuesSkipIndex = DocValuesSkipIndexType.NONE;
        internal int pointDimensionCount = 0;
        internal int pointIndexDimensionCount = 0;
        internal int pointNumBytes = 0;
        internal int vectorDimension = 0;
        internal VectorEncoding vectorEncoding = VectorEncoding.FLOAT32;
        internal VectorSimilarityFunction vectorSimilarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        private static readonly string errMsg = "Inconsistency of field data structures across documents for field ";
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
            where T : Enum
        {
            if (!Enum.Equals(expected, given))
            {
                RaiseNotSame(label, expected, given);
            }
        }

        private void RaiseNotSame(string label, object expected, object given)
        {
            throw new ArgumentException(errMsg + "[" + name + "] of doc [" + docID + "]. " + label + ": expected '" + JavaText.Format(expected) + "', but it has '" + JavaText.Format(given) + "'.");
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

        internal void ResetJustDocId(int doc)
        {
            docID = doc;
        }

        internal void Reset(int doc)
        {
            ResetJustDocId(doc);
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
}
