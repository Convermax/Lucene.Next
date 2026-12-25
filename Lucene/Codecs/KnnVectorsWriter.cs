using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Writes vectors to an index.
/// </summary>
public abstract class KnnVectorsWriter : IAccountable, IDisposable
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnVectorsWriter()
    {
    }

    /// <summary>
    /// Add new field for indexing
    /// </summary>
    public abstract IKnnFieldVectorsWriter AddField(FieldInfo fieldInfo);
    /// <summary>
    /// Flush all buffered data on disk *
    /// </summary>
    public abstract void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap);
    /// <summary>
    /// Called once at the end before close
    /// </summary>
    public abstract void Finish();
    /// <summary>
    /// <para>
    /// Merges vectors for a single field, returning a runnable for any deferred work (e.g., HNSW graph
    /// construction). The default implementation merges naively the vectors and returns <c>null</c>
    /// (no deferred work).
    /// </para>
    /// <para>
    /// Subclasses should override this method may implement a two-phase merge strategy where flat
    /// vectors are written in the first phase and additional indexing structures (like HNSW graphs)
    /// are built in the second phase using the already-written flat vector data.
    /// </para>
    /// </summary>
    /// <param name="fieldInfo">the field to merge</param>
    /// <param name="mergeState">the merge state</param>
    /// <returns>a runnable to execute in phase 2, or <c>null</c> if there is no deferred work</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case VectorEncoding.BYTE:
                {
                    KnnFieldVectorsWriter<byte[]> byteWriter = (KnnFieldVectorsWriter<byte[]>)AddField(fieldInfo);
                    ByteVectorValues mergedBytes = MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                    KnnVectorValues.DocIndexIterator iter = mergedBytes.GetEnumerator();
                    for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
                    {
                        byteWriter.AddValue(doc, mergedBytes.VectorValue(iter.Index()));
                    }
                }
                break;

            case VectorEncoding.FLOAT32:
                {
                    KnnFieldVectorsWriter<float[]> floatWriter = (KnnFieldVectorsWriter<float[]>)AddField(fieldInfo);
                    FloatVectorValues mergedFloats = MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                    KnnVectorValues.DocIndexIterator iter = mergedFloats.GetEnumerator();
                    for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
                    {
                        floatWriter.AddValue(doc, mergedFloats.VectorValue(iter.Index()));
                    }
                }

                break;
            case VectorEncoding.FLOAT16:
                {
                    KnnFieldVectorsWriter<short[]> floatWriter = (KnnFieldVectorsWriter<short[]>)AddField(fieldInfo);
                    Float16VectorValues mergedValues = MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState);
                    KnnVectorValues.DocIndexIterator iter = mergedValues.GetEnumerator();
                    for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
                    {
                        floatWriter.AddValue(doc, mergedValues.VectorValue(iter.Index()));
                    }
                    break;
                }
        }

        return null;
    }

    /// <summary>
    /// Merges the segment vectors for all fields using a two-phase strategy:
    ///
    /// <list type="number">
    /// <item><description>Phase 1: Merge flat vectors for all fields by calling <see cref="MergeOneField(FieldInfo, MergeState)"/>, collecting deferred work (runnables) for each field.</description></item>
    /// <item><description>Phase 2: Execute the deferred runnables (e.g., HNSW graph construction) using the flat
    ///       vector data written in phase 1.</description></item>
    /// </list>
    /// </summary>
    public void Merge(MergeState mergeState)
    {
        for (int i = 0; i < mergeState.fieldInfos.Length; i++)
        {
            KnnVectorsReader reader = mergeState.knnVectorsReaders[i];
            if (Asserts.Enabled && !(reader != null || mergeState.fieldInfos[i].HasVectorValues() == false))
                throw new InvalidOperationException("reader!=null||mergeState.fieldInfos[i].HasVectorValues()==false");
            if (reader != null)
            {
                mergeState.CheckAborted();
                reader.CheckIntegrity(mergeState.oneMerge);
            }
        }

        // Phase 1: merge flat vectors for all fields, collecting deferred work
        IList<IORunnable> deferredWork = new List<IORunnable>();
        foreach (FieldInfo fieldInfo in mergeState.mergeFieldInfos)
        {
            if (fieldInfo.HasVectorValues())
            {
                if (mergeState.infoStream.IsEnabled("VV"))
                {
                    mergeState.infoStream.Message("VV", "merging " + mergeState.segmentInfo);
                }

                IORunnable deferred = MergeOneField(fieldInfo, mergeState);
                if (deferred != null)
                {
                    deferredWork.Add(deferred);
                }

                if (mergeState.infoStream.IsEnabled("VV"))
                {
                    mergeState.infoStream.Message("VV", "merge done " + mergeState.segmentInfo);
                }
            }
        }

        // Phase 2: execute deferred work (e.g., graph construction using the written flat vectors)
        foreach (IORunnable runnable in deferredWork)
        {
            if (mergeState.infoStream.IsEnabled("VV"))
            {
                mergeState.infoStream.Message("VV", "merging deferred work" + mergeState.segmentInfo);
            }

            runnable();
            if (mergeState.infoStream.IsEnabled("VV"))
            {
                mergeState.infoStream.Message("VV", "merge deferred work done " + mergeState.segmentInfo);
            }
        }

        Finish();
    }

    /// <summary>
    /// Tracks state of one sub-reader of float vectors that we are merging.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal class FloatVectorValuesSub : DocIDMerger<FloatVectorValuesSub>.Sub
    {
        internal readonly FloatVectorValues values;
        internal readonly KnnVectorValues.DocIndexIterator iterator;
        internal FloatVectorValuesSub(MergeState.DocMap docMap, FloatVectorValues values) : base(docMap)
        {
            this.values = values;
            this.iterator = values.GetEnumerator();
            if (Asserts.Enabled && !(iterator.DocID() == -1))
                throw new InvalidOperationException("iterator.DocID()==-1");
        }

        public override int NextDoc()
        {
            return iterator.NextDoc();
        }

        public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            iterator.IntoBitSet(upTo, bitSet, offset);
        }

        public virtual int Index()
        {
            return iterator.Index();
        }
    }

    /// <summary>
    /// Tracks state of one sub-reader of float16 vectors that we are merging.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal class Float16VectorValuesSub : DocIDMerger<Float16VectorValuesSub>.Sub
    {
        internal readonly Float16VectorValues values;
        internal readonly KnnVectorValues.DocIndexIterator iterator;

        internal Float16VectorValuesSub(MergeState.DocMap docMap, Float16VectorValues values) : base(docMap)
        {
            this.values = values;
            this.iterator = values.GetEnumerator();
            if (Asserts.Enabled && !(iterator.DocID() == -1))
                throw new InvalidOperationException("iterator.DocID()==-1");
        }

        public override int NextDoc()
        {
            return iterator.NextDoc();
        }

        public virtual int Index()
        {
            return iterator.Index();
        }
    }

    /// <summary>
    /// Tracks state of one sub-reader of byte vectors that we are merging.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal class ByteVectorValuesSub : DocIDMerger<ByteVectorValuesSub>.Sub
    {
        internal readonly ByteVectorValues values;
        internal readonly KnnVectorValues.DocIndexIterator iterator;
        internal ByteVectorValuesSub(MergeState.DocMap docMap, ByteVectorValues values) : base(docMap)
        {
            this.values = values;
            iterator = values.GetEnumerator();
            if (Asserts.Enabled && !(iterator.DocID() == -1))
                throw new InvalidOperationException("iterator.DocID()==-1");
        }

        public override int NextDoc()
        {
            return iterator.NextDoc();
        }

        public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            iterator.IntoBitSet(upTo, bitSet, offset);
        }

        internal virtual int Index()
        {
            return iterator.Index();
        }
    }

    /// <summary>
    /// Given old doc ids and an id mapping, maps old ordinal to new ordinal. Note: this method return
    /// nothing and output are written to parameters
    /// </summary>
    /// <param name = "oldDocIds">the old or current document ordinals. Must not be null.</param>
    /// <param name = "sortMap">the document sorting map for how to make the new ordinals. Must not be null.</param>
    /// <param name = "old2NewOrd">int[] maps from old ord to new ord</param>
    /// <param name = "new2OldOrd">int[] maps from new ord to old ord</param>
    /// <param name = "newDocsWithField">set of new doc ids which has the value</param>
    public static void MapOldOrdToNewOrd(DocsWithFieldSet oldDocIds, Lucene.Index.Sorter.DocMap sortMap, int[] old2NewOrd, int[] new2OldOrd, DocsWithFieldSet newDocsWithField)
    {
        // TODO: a similar function exists in IncrementalHnswGraphMerger#getNewOrdMapping
        //       maybe we can do a further refactoring
        Objects.RequireNonNull(oldDocIds);
        Objects.RequireNonNull(sortMap);
        if (Asserts.Enabled && !(old2NewOrd != null || new2OldOrd != null || newDocsWithField != null))
            throw new InvalidOperationException("(old2NewOrd!=null||new2OldOrd!=null||newDocsWithField!=null)");
        if (Asserts.Enabled && !(old2NewOrd == null || old2NewOrd.Length == oldDocIds.Cardinality()))
            throw new InvalidOperationException("(old2NewOrd==null||old2NewOrd.length==oldDocIds.Cardinality())");
        if (Asserts.Enabled && !(new2OldOrd == null || new2OldOrd.Length == oldDocIds.Cardinality()))
            throw new InvalidOperationException("(new2OldOrd==null||new2OldOrd.length==oldDocIds.Cardinality())");
        IntIntHashMap newIdToOldOrd = new IntIntHashMap();
        DocIdSetIterator iterator = oldDocIds.GetEnumerator();
        int[] newDocIds = new int[oldDocIds.Cardinality()];
        int oldOrd = 0;
        for (int oldDocId = iterator.NextDoc(); oldDocId != DocIdSetIterator.NO_MORE_DOCS; oldDocId = iterator.NextDoc())
        {
            int newId = sortMap.OldToNew(oldDocId);
            newIdToOldOrd.Put(newId, oldOrd);
            newDocIds[oldOrd] = newId;
            oldOrd++;
        }

        Arrays.Sort(newDocIds);
        int newOrd = 0;
        foreach (int newDocId in newDocIds)
        {
            int currOldOrd = newIdToOldOrd[newDocId];
            if (old2NewOrd != null)
            {
                old2NewOrd[currOldOrd] = newOrd;
            }

            if (new2OldOrd != null)
            {
                new2OldOrd[newOrd] = currOldOrd;
            }

            if (newDocsWithField != null)
            {
                newDocsWithField.Add(newDocId);
            }

            newOrd++;
        }
    }

    /// <summary>
    /// View over multiple vector values supporting iterator-style access via DocIdMerger.
    /// </summary>
    public sealed class MergedVectorValues
    {
        private MergedVectorValues()
        {
        }

        private static void ValidateFieldEncoding(FieldInfo fieldInfo, VectorEncoding expected)
        {
            if (Asserts.Enabled && !(fieldInfo != null && fieldInfo.HasVectorValues()))
                throw new InvalidOperationException("fieldInfo!=null&&fieldInfo.HasVectorValues()");
            VectorEncoding fieldEncoding = fieldInfo.GetVectorEncoding();
            if (fieldEncoding != expected)
            {
                throw new NotSupportedException("Cannot merge vectors encoded as [" + fieldEncoding + "] as " + expected);
            }
        }

        /// <summary>
        /// Returns true if the fieldInfos has vector values for the field.
        /// </summary>
        /// <param name = "fieldInfos">fieldInfos for the segment</param>
        /// <param name = "fieldName">field name</param>
        /// <returns>true if the fieldInfos has vector values for the field.</returns>
        public static bool HasVectorValues(FieldInfos fieldInfos, string fieldName)
        {
            if (fieldInfos.HasVectorValues() == false)
            {
                return false;
            }

            FieldInfo info = fieldInfos.FieldInfo(fieldName);
            return info != null && info.HasVectorValues();
        }

        private static IList<S> MergeVectorValues<V, S>(KnnVectorsReader[] knnVectorsReaders, MergeState.DocMap[] docMaps, FieldInfo mergingField, FieldInfos[] sourceFieldInfos, IOFunction<KnnVectorsReader, V> valuesSupplier, Func<MergeState.DocMap, V, S> newSub)
        {
            IList<S> subs = new List<S>();
            for (int i = 0; i < knnVectorsReaders.Length; i++)
            {
                FieldInfos sourceFieldInfo = sourceFieldInfos[i];
                if (HasVectorValues(sourceFieldInfo, mergingField.name) == false)
                {
                    continue;
                }

                KnnVectorsReader knnVectorsReader = knnVectorsReaders[i];
                if (knnVectorsReader != null)
                {
                    V values = valuesSupplier(knnVectorsReader);
                    if (values != null)
                    {
                        subs.Add(newSub.Apply(docMaps[i], values));
                    }
                }
            }

            return subs;
        }

        /// <summary>
        /// Returns a merged view over all the segment's <see cref="FloatVectorValues"/>.
        /// </summary>
        public static FloatVectorValues MergeFloatVectorValues(FieldInfo fieldInfo, MergeState mergeState)
        {
            ValidateFieldEncoding(fieldInfo, VectorEncoding.FLOAT32);
            return new MergedFloat32VectorValues(MergeVectorValues(mergeState.knnVectorsReaders, mergeState.docMaps, fieldInfo, mergeState.fieldInfos, (knnVectorsReader) => knnVectorsReader.GetFloatVectorValues(fieldInfo.name), (v, s) => new FloatVectorValuesSub(v, s)), mergeState);
        }

        /// <summary>
        /// Returns a merged view over all the segment's <see cref="Float16VectorValues"/>.
        /// </summary>
        public static Float16VectorValues MergeFloat16VectorValues(FieldInfo fieldInfo, MergeState mergeState)
        {
            ValidateFieldEncoding(fieldInfo, VectorEncoding.FLOAT16);
            return new MergedFloat16VectorValues(MergeVectorValues(mergeState.knnVectorsReaders, mergeState.docMaps, fieldInfo, mergeState.fieldInfos, (knnVectorsReader) => knnVectorsReader.GetFloat16VectorValues(fieldInfo.name), (v, s) => new Float16VectorValuesSub(v, s)), mergeState);
        }

        /// <summary>
        /// Returns a merged view over all the segment's <see cref="ByteVectorValues"/>.
        /// </summary>
        public static ByteVectorValues MergeByteVectorValues(FieldInfo fieldInfo, MergeState mergeState)
        {
            ValidateFieldEncoding(fieldInfo, VectorEncoding.BYTE);
            return new MergedByteVectorValues(MergeVectorValues(mergeState.knnVectorsReaders, mergeState.docMaps, fieldInfo, mergeState.fieldInfos, (knnVectorsReader) => knnVectorsReader.GetByteVectorValues(fieldInfo.name), (v, s) => new ByteVectorValuesSub(v, s)), mergeState);
        }

        /// <summary>
        /// Unified view over several segments containing float vector values.
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        internal class MergedFloat32VectorValues : FloatVectorValues
        {
            private readonly IList<FloatVectorValuesSub> subs;
            private readonly DocIDMerger<FloatVectorValuesSub> docIdMerger;
            private readonly int size;
            private int docId = -1;
            private int lastOrd = -1;
            internal FloatVectorValuesSub current;
            // package-private for testing
            internal MergedFloat32VectorValues(IList<FloatVectorValuesSub> subs, MergeState mergeState)
            {
                this.subs = subs;
                docIdMerger = DocIDMerger<FloatVectorValuesSub>.Of(subs, mergeState.needsIndexSort);
                int totalSize = 0;
                foreach (FloatVectorValuesSub sub in subs)
                {
                    totalSize += sub.values.Size();
                }

                size = totalSize;
            }

            public override DocIndexIterator GetEnumerator()
            {
                return new AnonymousDocIndexIterator(this);
            }

            private sealed class AnonymousDocIndexIterator : DocIndexIterator
            {
                private int index = -1;
                public override int DocID()
                {
                    return this.pclass.docId;
                }

                public override int Index()
                {
                    return index;
                }

                public override int NextDoc()
                {
                    this.pclass.current = this.pclass.docIdMerger.Next();
                    if (this.pclass.current == null)
                    {
                        this.pclass.docId = NO_MORE_DOCS;
                        index = NO_MORE_DOCS;
                    }
                    else
                    {
                        this.pclass.docId = this.pclass.current.mappedDocID;
                        ++this.pclass.lastOrd;
                        ++index;
                    }

                    return this.pclass.docId;
                }

                public override int Advance(int target)
                {
                    throw new NotSupportedException();
                }

                public override long Cost()
                {
                    return this.pclass.size;
                }

                private readonly MergedFloat32VectorValues pclass;
                public AnonymousDocIndexIterator(MergedFloat32VectorValues pclass)
                {
                    this.pclass = pclass;
                }
            }

            public override float[] VectorValue(int ord)
            {
                if (ord != lastOrd)
                {
                    throw new InvalidOperationException("only supports forward iteration with a single iterator: ord=" + ord + ", lastOrd=" + lastOrd);
                }

                return current.values.VectorValue(current.Index());
            }

            public override int Size()
            {
                return size;
            }

            public override int Dimension()
            {
                return subs[0].values.Dimension();
            }

            public override int OrdToDoc(int ord)
            {
                throw new NotSupportedException();
            }

            public override IVectorScorer Scorer(float[] target)
            {
                throw new NotSupportedException();
            }

            public override FloatVectorValues Copy()
            {
                throw new NotSupportedException();
            }
        }

        internal class MergedFloat16VectorValues : Float16VectorValues
        {
            private readonly IList<Float16VectorValuesSub> subs;
            private readonly DocIDMerger<Float16VectorValuesSub> docIdMerger;
            private readonly int size;
            private int docId = -1;
            private int lastOrd = -1;
            internal Float16VectorValuesSub current;

            internal MergedFloat16VectorValues(IList<Float16VectorValuesSub> subs, MergeState mergeState)
            {
                this.subs = subs;
                docIdMerger = DocIDMerger<Float16VectorValuesSub>.Of(subs, mergeState.needsIndexSort);
                int totalSize = 0;
                foreach (Float16VectorValuesSub sub in subs)
                {
                    totalSize += sub.values.Size();
                }

                size = totalSize;
            }

            public override DocIndexIterator GetEnumerator()
            {
                return new AnonymousDocIndexIterator1(this);
            }

            private sealed class AnonymousDocIndexIterator1(MergedFloat16VectorValues pclass) : DocIndexIterator
            {
                private int index = -1;

                public override int DocID()
                {
                    return pclass.docId;
                }

                public override int Index()
                {
                    return index;
                }

                public override int NextDoc()
                {
                    pclass.current = pclass.docIdMerger.Next();
                    if (pclass.current == null)
                    {
                        pclass.docId = NO_MORE_DOCS;
                        index = NO_MORE_DOCS;
                    }
                    else
                    {
                        pclass.docId = pclass.current.mappedDocID;
                        ++pclass.lastOrd;
                        ++index;
                    }

                    return pclass.docId;
                }

                public override int Advance(int target)
                {
                    throw new NotSupportedException();
                }

                public override long Cost()
                {
                    return pclass.size;
                }
            }

            public override short[] VectorValue(int ord)
            {
                if (ord != lastOrd)
                {
                    throw new InvalidOperationException("only supports forward iteration with a single iterator: ord=" + ord + ", lastOrd=" + lastOrd);
                }

                return current.values.VectorValue(current.Index());
            }

            public override int Size()
            {
                return size;
            }

            public override int Dimension()
            {
                return subs[0].values.Dimension();
            }

            public override int OrdToDoc(int ord)
            {
                throw new NotSupportedException();
            }

            public override IVectorScorer Scorer(short[] target)
            {
                throw new NotSupportedException();
            }

            public override Float16VectorValues Copy()
            {
                throw new NotSupportedException();
            }
        }

        /// <summary>
        /// Unified view over several segments containing byte vector values.
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        internal class MergedByteVectorValues : ByteVectorValues
        {
            private readonly IList<ByteVectorValuesSub> subs;
            private readonly DocIDMerger<ByteVectorValuesSub> docIdMerger;
            private readonly int size;
            private int lastOrd = -1;
            private int docId = -1;
            internal ByteVectorValuesSub current;
            // package-private for testing
            internal MergedByteVectorValues(IList<ByteVectorValuesSub> subs, MergeState mergeState)
            {
                this.subs = subs;
                docIdMerger = DocIDMerger<ByteVectorValuesSub>.Of(subs, mergeState.needsIndexSort);
                int totalSize = 0;
                foreach (ByteVectorValuesSub sub in subs)
                {
                    totalSize += sub.values.Size();
                }

                size = totalSize;
            }

            public override byte[] VectorValue(int ord)
            {
                if (ord != lastOrd)
                {
                    throw new InvalidOperationException("only supports forward iteration: ord=" + ord + ", lastOrd=" + lastOrd);
                }

                return current.values.VectorValue(current.Index());
            }

            public override DocIndexIterator GetEnumerator()
            {
                return new AnonymousDocIndexIterator2(this);
            }

            private sealed class AnonymousDocIndexIterator2 : DocIndexIterator
            {
                private int index = -1;
                public override int DocID()
                {
                    return this.pclass.docId;
                }

                public override int Index()
                {
                    return index;
                }

                public override int NextDoc()
                {
                    this.pclass.current = this.pclass.docIdMerger.Next();
                    if (this.pclass.current == null)
                    {
                        this.pclass.docId = NO_MORE_DOCS;
                        index = NO_MORE_DOCS;
                    }
                    else
                    {
                        this.pclass.docId = this.pclass.current.mappedDocID;
                        ++this.pclass.lastOrd;
                        ++index;
                    }

                    return this.pclass.docId;
                }

                public override int Advance(int target)
                {
                    throw new NotSupportedException();
                }

                public override long Cost()
                {
                    return this.pclass.size;
                }

                private readonly MergedByteVectorValues pclass;
                public AnonymousDocIndexIterator2(MergedByteVectorValues pclass)
                {
                    this.pclass = pclass;
                }
            }

            public override int Size()
            {
                return size;
            }

            public override int Dimension()
            {
                return subs[0].values.Dimension();
            }

            public override int OrdToDoc(int ord)
            {
                throw new NotSupportedException();
            }

            public override IVectorScorer Scorer(byte[] target)
            {
                throw new NotSupportedException();
            }

            public override ByteVectorValues Copy()
            {
                throw new NotSupportedException();
            }
        }
    }

    public abstract void Dispose();
    public abstract long RamBytesUsed();
}
