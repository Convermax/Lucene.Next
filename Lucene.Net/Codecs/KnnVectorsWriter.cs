using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class KnnVectorsWriter : Accountable, IDisposable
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
    public abstract KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo);
    /// <summary>
    /// Flush all buffered data on disk *
    /// </summary>
    public abstract void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap);
    /// <summary>
    /// Write field for merging
    /// </summary>
    public virtual void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case BYTE:
                KnnFieldVectorsWriter<byte[]> byteWriter = (KnnFieldVectorsWriter<byte[]>)(AddField(fieldInfo));
                ByteVectorValues mergedBytes = MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                for (int doc = mergedBytes.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = mergedBytes.NextDoc())
                {
                    byteWriter.AddValue(doc, mergedBytes.VectorValue());
                }

                break;
            case FLOAT32:
                KnnFieldVectorsWriter<float[]> floatWriter = (KnnFieldVectorsWriter<float[]>)(AddField(fieldInfo));
                FloatVectorValues mergedFloats = MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                for (int doc = mergedFloats.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = mergedFloats.NextDoc())
                {
                    floatWriter.AddValue(doc, mergedFloats.VectorValue());
                }

                break;
        }
    }

    /// <summary>
    /// Called once at the end before close
    /// </summary>
    public abstract void Finish();
    /// <summary>
    /// Merges the segment vectors for all fields. This default implementation delegates to {@link
    /// #mergeOneField}, passing a {@link KnnVectorsReader} that combines the vector values and ignores
    /// deleted documents.
    /// </summary>
    public void Merge(MergeState mergeState)
    {
        for (int i = 0; i < mergeState.fieldInfos.Length; i++)
        {
            KnnVectorsReader reader = mergeState.knnVectorsReaders[i];
            if (reader != null)
            {
                reader.CheckIntegrity();
            }
        }

        foreach (FieldInfo fieldInfo in mergeState.mergeFieldInfos)
        {
            if (fieldInfo.HasVectorValues())
            {
                if (mergeState.infoStream.IsEnabled("VV"))
                {
                    mergeState.infoStream.Message("VV", "merging " + mergeState.segmentInfo);
                }

                MergeOneField(fieldInfo, mergeState);
                if (mergeState.infoStream.IsEnabled("VV"))
                {
                    mergeState.infoStream.Message("VV", "merge done " + mergeState.segmentInfo);
                }
            }
        }

        Finish();
    }

    /// <summary>
    /// Tracks state of one sub-reader that we are merging
    /// </summary>
    private class FloatVectorValuesSub : DocIDMerger.Sub
    {
        internal readonly FloatVectorValues values;
        internal FloatVectorValuesSub(MergeState.DocMap docMap, FloatVectorValues values) : base(docMap)
        {
            this.values = values;
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    private class ByteVectorValuesSub : DocIDMerger.Sub
    {
        internal readonly ByteVectorValues values;
        internal ByteVectorValuesSub(MergeState.DocMap docMap, ByteVectorValues values) : base(docMap)
        {
            this.values = values;
        }

        public override int NextDoc()
        {
            return values.NextDoc();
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
    public static void MapOldOrdToNewOrd(DocsWithFieldSet oldDocIds, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, int[] old2NewOrd, int[] new2OldOrd, DocsWithFieldSet newDocsWithField)
    {
        //       maybe we can do a further refactoring
        Objects.RequireNonNull(oldDocIds);
        Objects.RequireNonNull(sortMap);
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
            VectorEncoding fieldEncoding = fieldInfo.GetVectorEncoding();
            if (fieldEncoding != expected)
            {
                throw new NotSupportedException("Cannot merge vectors encoded as [" + fieldEncoding + "] as " + expected);
            }
        }

        private static IList<S> MergeVectorValues<V, S>(KnnVectorsReader[] knnVectorsReaders, MergeState.DocMap[] docMaps, IOFunction<KnnVectorsReader, V> valuesSupplier, Func<MergeState.DocMap, V, S> newSub)
        {
            IList<S> subs = new List();
            for (int i = 0; i < knnVectorsReaders.Length; i++)
            {
                KnnVectorsReader knnVectorsReader = knnVectorsReaders[i];
                if (knnVectorsReader != null)
                {
                    V values = valuesSupplier.Apply(knnVectorsReader);
                    if (values != null)
                    {
                        subs.Add(newSub.Apply(docMaps[i], values));
                    }
                }
            }

            return subs;
        }

        /// <summary>
        /// Returns a merged view over all the segment's {@link FloatVectorValues}.
        /// </summary>
        public static FloatVectorValues MergeFloatVectorValues(FieldInfo fieldInfo, MergeState mergeState)
        {
            ValidateFieldEncoding(fieldInfo, VectorEncoding.FLOAT32);
            return new MergedFloat32VectorValues(MergeVectorValues(mergeState.knnVectorsReaders, mergeState.docMaps, ((knnVectorsReader) =>
            {
                return knnVectorsReader.GetFloatVectorValues(fieldInfo.name);
            }), ((docMap, values) =>
            {
                return new FloatVectorValuesSub(docMap, values);
            })), mergeState);
        }

        /// <summary>
        /// Returns a merged view over all the segment's {@link ByteVectorValues}.
        /// </summary>
        public static ByteVectorValues MergeByteVectorValues(FieldInfo fieldInfo, MergeState mergeState)
        {
            ValidateFieldEncoding(fieldInfo, VectorEncoding.BYTE);
            return new MergedByteVectorValues(MergeVectorValues(mergeState.knnVectorsReaders, mergeState.docMaps, ((knnVectorsReader) =>
            {
                return knnVectorsReader.GetByteVectorValues(fieldInfo.name);
            }), ((docMap, values) =>
            {
                return new ByteVectorValuesSub(docMap, values);
            })), mergeState);
        }

        internal class MergedFloat32VectorValues : FloatVectorValues
        {
            private readonly IList<FloatVectorValuesSub> subs;
            private readonly DocIDMerger<FloatVectorValuesSub> docIdMerger;
            private readonly int size;
            private int docId;
            internal FloatVectorValuesSub current;
            private MergedFloat32VectorValues(IList<FloatVectorValuesSub> subs, MergeState mergeState)
            {
                this.subs = subs;
                docIdMerger = DocIDMerger.Of(subs, mergeState.needsIndexSort);
                int totalSize = 0;
                foreach (FloatVectorValuesSub sub in subs)
                {
                    totalSize += sub.values.Count();
                }

                size = totalSize;
                docId = -1;
            }

            public override int DocID()
            {
                return docId;
            }

            public override int NextDoc()
            {
                current = docIdMerger.Next();
                if (current == null)
                {
                    docId = NO_MORE_DOCS;
                }
                else
                {
                    docId = current.mappedDocID;
                }

                return docId;
            }

            public override float[] VectorValue()
            {
                return current.values.VectorValue();
            }

            public override int Advance(int target)
            {
                throw new NotSupportedException();
            }

            public override int Size()
            {
                return size;
            }

            public override int Dimension()
            {
                return subs[0].values.Dimension();
            }

            public override VectorScorer Scorer(float[] target)
            {
                throw new NotSupportedException();
            }
        }

        internal class MergedByteVectorValues : ByteVectorValues
        {
            private readonly IList<ByteVectorValuesSub> subs;
            private readonly DocIDMerger<ByteVectorValuesSub> docIdMerger;
            private readonly int size;
            private int docId;
            internal ByteVectorValuesSub current;
            private MergedByteVectorValues(IList<ByteVectorValuesSub> subs, MergeState mergeState)
            {
                this.subs = subs;
                docIdMerger = DocIDMerger.Of(subs, mergeState.needsIndexSort);
                int totalSize = 0;
                foreach (ByteVectorValuesSub sub in subs)
                {
                    totalSize += sub.values.Count();
                }

                size = totalSize;
                docId = -1;
            }

            public override byte[] VectorValue()
            {
                return current.values.VectorValue();
            }

            public override int DocID()
            {
                return docId;
            }

            public override int NextDoc()
            {
                current = docIdMerger.Next();
                if (current == null)
                {
                    docId = NO_MORE_DOCS;
                }
                else
                {
                    docId = current.mappedDocID;
                }

                return docId;
            }

            public override int Advance(int target)
            {
                throw new NotSupportedException();
            }

            public override int Size()
            {
                return size;
            }

            public override int Dimension()
            {
                return subs[0].values.Dimension();
            }

            public override VectorScorer Scorer(byte[] target)
            {
                throw new NotSupportedException();
            }
        }
    }

    public abstract long RamBytesUsed();
}
