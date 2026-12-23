using Lucene.Codecs;
using static Lucene.Index.MultiDocValues;
using Lucene.Search;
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
using System.IO;

namespace Lucene.Index;
internal sealed class SlowCompositeCodecReaderWrapper : CodecReader
{
    internal static CodecReader Wrap(IList<CodecReader> readers)
    {
        switch (readers.Count)
        {
            case 0:
                throw new ArgumentException("Must take at least one reader, got 0");
            case 1:
                return readers[0];
            default:
                return new SlowCompositeCodecReaderWrapper(readers);
                break;
        }
    }

    private readonly LeafMetaData meta;
    private readonly CodecReader[] codecReaders;
    private readonly int[] docStarts;
    private readonly FieldInfos fieldInfos;
    private readonly Bits liveDocs;
    private SlowCompositeCodecReaderWrapper(IList<CodecReader> codecReaders)
    {
        this.codecReaders = codecReaders.ToArray();
        docStarts = new int[codecReaders.Count + 1];
        int i = 0;
        int docStart = 0;
        foreach (CodecReader reader in codecReaders)
        {
            i++;
            docStart += reader.MaxDoc();
            docStarts[i] = docStart;
        }

        int majorVersion = -1;
        Lucene.Util.Version minVersion = null;
        bool hasBlocks = false;
        foreach (CodecReader reader in codecReaders)
        {
            LeafMetaData readerMeta = reader.GetMetaData();
            if (majorVersion == -1)
            {
                majorVersion = readerMeta.createdVersionMajor;
            }
            else if (majorVersion != readerMeta.createdVersionMajor)
            {
                throw new ArgumentException("Cannot combine leaf readers created with different major versions");
            }

            if (minVersion == null)
            {
                minVersion = readerMeta.minVersion;
            }
            else if (minVersion.OnOrAfter(readerMeta.minVersion))
            {
                minVersion = readerMeta.minVersion;
            }

            hasBlocks |= readerMeta.hasBlocks;
        }

        meta = new LeafMetaData(majorVersion, minVersion, null, hasBlocks);
        MultiReader multiReader = new MultiReader(codecReaders.ToArray());
        fieldInfos = FieldInfos.GetMergedFieldInfos(multiReader);
        liveDocs = MultiBits.GetLiveDocs(multiReader);
    }

    private int DocIdToReaderId(int doc)
    {
        Objects.CheckIndex(doc, docStarts[docStarts.Length - 1]);
        int readerId = DummyArrays.BinarySearch(docStarts, doc);
        if (readerId < 0)
        {
            readerId = -2 - readerId;
        }

        return readerId;
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        StoredFieldsReader[] readers = DummyArrays.Stream(codecReaders).Map(v=>v.GetFieldsReader()).ToArray();
        return new SlowCompositeStoredFieldsReaderWrapper(this, readers, docStarts);
    }

    // Remap FieldInfos to make sure consumers only see field infos from the composite reader, not
    // from individual leaves
    private FieldInfo Remap(FieldInfo info)
    {
        return fieldInfos.FieldInfo(info.name);
    }

    private class SlowCompositeStoredFieldsReaderWrapper : StoredFieldsReader
    {
        private readonly StoredFieldsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositeStoredFieldsReaderWrapper(SlowCompositeCodecReaderWrapper pclass, StoredFieldsReader[] readers, int[] docStarts)
        {
            this.readers = readers;
            this.docStarts = docStarts;
            this.pclass = pclass;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(readers);
        }

        public override StoredFieldsReader Clone()
        {
            return new SlowCompositeStoredFieldsReaderWrapper(pclass, DummyArrays.Stream(readers).Map(v=>v.Clone()).ToArray(), docStarts);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (StoredFieldsReader reader in readers)
            {
                if (reader != null)
                {
                    reader.CheckIntegrity(merge);
                }
            }
        }

        public override void Prefetch(int docID)
        {
            int readerId = this.pclass.DocIdToReaderId(docID);
            readers[readerId].Prefetch(docID - docStarts[readerId]);
        }

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            int readerId = this.pclass.DocIdToReaderId(docID);
            readers[readerId].Document(docID - docStarts[readerId], new AnonymousStoredFieldVisitor(this, visitor));
        }

        private sealed class AnonymousStoredFieldVisitor : StoredFieldVisitor
        {
            public override Status NeedsField(FieldInfo fieldInfo)
            {
                return visitor.NeedsField(this.pclass.pclass.Remap(fieldInfo));
            }

            public override void BinaryField(FieldInfo fieldInfo, byte[] value)
            {
                visitor.BinaryField(this.pclass.pclass.Remap(fieldInfo), value);
            }

            public override void StringField(FieldInfo fieldInfo, string value)
            {
                visitor.StringField(this.pclass.pclass.Remap(fieldInfo), value);
            }

            public override void IntField(FieldInfo fieldInfo, int value)
            {
                visitor.IntField(this.pclass.pclass.Remap(fieldInfo), value);
            }

            public override void LongField(FieldInfo fieldInfo, long value)
            {
                visitor.LongField(this.pclass.pclass.Remap(fieldInfo), value);
            }

            public override void FloatField(FieldInfo fieldInfo, float value)
            {
                visitor.FloatField(this.pclass.pclass.Remap(fieldInfo), value);
            }

            public override void DoubleField(FieldInfo fieldInfo, double value)
            {
                visitor.DoubleField(this.pclass.pclass.Remap(fieldInfo), value);
            }
            private readonly SlowCompositeStoredFieldsReaderWrapper pclass;
            private StoredFieldVisitor visitor;

            public AnonymousStoredFieldVisitor(SlowCompositeStoredFieldsReaderWrapper pclass, StoredFieldVisitor visitor)
            {
                this.pclass = pclass;
                this.visitor = visitor;
            }
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    public override TermVectorsReader GetTermVectorsReader()
    {
        TermVectorsReader[] readers = DummyArrays.Stream(codecReaders).Map(v=>v.GetTermVectorsReader()).ToArray();
        return new SlowCompositeTermVectorsReaderWrapper(this, readers, docStarts);
    }

    private class SlowCompositeTermVectorsReaderWrapper : TermVectorsReader
    {
        private readonly TermVectorsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositeTermVectorsReaderWrapper(SlowCompositeCodecReaderWrapper pclass, TermVectorsReader[] readers, int[] docStarts)
        {
            this.pclass = pclass;
            this.readers = readers;
            this.docStarts = docStarts;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(readers);
        }

        public override TermVectorsReader Clone()
        {
            return new SlowCompositeTermVectorsReaderWrapper(pclass, DummyArrays.Stream(readers).Map(v=>v.Clone()).ToArray(), docStarts);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (TermVectorsReader reader in readers)
            {
                if (reader != null)
                {
                    reader.CheckIntegrity(merge);
                }
            }
        }

        public override void Prefetch(int doc)
        {
            int readerId = this.pclass.DocIdToReaderId(doc);
            TermVectorsReader reader = readers[readerId];
            if (reader != null)
            {
                reader.Prefetch(doc - docStarts[readerId]);
            }
        }

        public override Fields Get(int doc)
        {
            int readerId = this.pclass.DocIdToReaderId(doc);
            TermVectorsReader reader = readers[readerId];
            if (reader == null)
            {
                return null;
            }

            return reader[doc - docStarts[readerId]];
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    public override NormsProducer GetNormsReader()
    {
        return new SlowCompositeNormsProducer(this, codecReaders);
    }

    private class SlowCompositeNormsProducer : NormsProducer
    {
        private readonly CodecReader[] codecReaders;
        private readonly NormsProducer[] producers;
        internal SlowCompositeNormsProducer(SlowCompositeCodecReaderWrapper pclass, CodecReader[] codecReaders)
        {
            this.pclass = pclass;
            this.codecReaders = codecReaders;
            this.producers = DummyArrays.Stream(codecReaders).Map(v=>v.GetNormsReader()).ToArray();
        }

        public override void Dispose()
        {
            IOUtils.Dispose(producers);
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return MultiDocValues.GetNormValues(new MultiReader(codecReaders), field.name);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (NormsProducer producer in producers)
            {
                if (producer != null)
                {
                    producer.CheckIntegrity(merge);
                }
            }
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    private record DocValuesSub<T>(T sub, int docStart, int ordStart)
        where T: KnnVectorValues
    {
        internal virtual DocValuesSub<T> Copy()
        {
            if (sub == null)
            {
                // a segment with no vectors for the field: nothing to copy, and the record is immutable
                return this;
            }

            return new DocValuesSub<T>((T)((sub.Copy())), docStart, ordStart);
        }
    }

    private class MergedDocIterator<T> : KnnVectorValues.DocIndexIterator
        where T : KnnVectorValues
    {
        internal readonly IEnumerator<DocValuesSub<T>> it;
        internal DocValuesSub<T> current;
        internal KnnVectorValues.DocIndexIterator currentIterator;
        internal int ord = -1;
        internal int doc = -1;
        internal MergedDocIterator(IList<DocValuesSub<T>> subs)
        {
            this.it = subs.GetEnumerator();
            current = it.Next();
            currentIterator = CurrentIterator();
        }

        public override int DocID()
        {
            return doc;
        }

        public override int Index()
        {
            return ord;
        }

        public override int NextDoc()
        {
            while (true)
            {
                if (current.sub != null)
                {
                    int next = currentIterator.NextDoc();
                    if (next != NO_MORE_DOCS)
                    {
                        ++ord;
                        return doc = current.docStart + next;
                    }
                }

                if (it.MoveNext() == false)
                {
                    ord = NO_MORE_DOCS;
                    return doc = NO_MORE_DOCS;
                }

                current = it.Current;
                currentIterator = CurrentIterator();
                ord = current.ordStart - 1;
            }
        }

        private KnnVectorValues.DocIndexIterator CurrentIterator()
        {
            if (current.sub != null)
            {
                return current.sub.GetEnumerator();
            }
            else
            {
                return null;
            }
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        return new SlowCompositeDocValuesProducerWrapper(this, codecReaders, docStarts);
    }

    private class SlowCompositeDocValuesProducerWrapper : DocValuesProducer
    {
        private readonly CodecReader[] codecReaders;
        private readonly DocValuesProducer[] producers;
        private readonly int[] docStarts;
        private readonly Dictionary<string, OrdinalMap> cachedOrdMaps = new Dictionary<string, OrdinalMap>();
        internal SlowCompositeDocValuesProducerWrapper(SlowCompositeCodecReaderWrapper pclass, CodecReader[] codecReaders, int[] docStarts)
        {
            this.pclass = pclass;
            this.codecReaders = codecReaders;
            this.producers = DummyArrays.Stream(codecReaders).Map(v=>v.GetDocValuesReader()).ToArray();
            this.docStarts = docStarts;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(producers);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (DocValuesProducer producer in producers)
            {
                if (producer != null)
                {
                    producer.CheckIntegrity(merge);
                }
            }
        }

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            return MultiDocValues.GetNumericValues(new MultiReader(codecReaders), field.name);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            return MultiDocValues.GetBinaryValues(new MultiReader(codecReaders), field.name);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            OrdinalMap? map = null;
            lock (cachedOrdMaps)
            {
                map = cachedOrdMaps.GetValueOrDefault(field.name);
                if (map == null)
                {
                    // uncached, or not a multi dv
                    SortedDocValues dv = MultiDocValues.GetSortedValues(new MultiReader(codecReaders), field.name);
                    if (dv is MultiSortedDocValues msdv)
                    {
                        map = msdv.mapping;
                        cachedOrdMaps.Put(field.name, map);
                    }

                    return dv;
                }
            }

            int size = codecReaders.Length;
            SortedDocValues[] values = new SortedDocValues[size];
            long totalCost = 0;
            for (int i = 0; i < size; i++)
            {
                LeafReader reader = codecReaders[i];
                SortedDocValues v = reader.GetSortedDocValues(field.name);
                if (v == null)
                {
                    v = DocValues.EmptySorted();
                }

                values[i] = v;
                totalCost += v.Cost();
            }

            return new MultiSortedDocValues(values, docStarts, map, totalCost);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            return MultiDocValues.GetSortedNumericValues(new MultiReader(codecReaders), field.name);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            OrdinalMap map = null;
            lock (cachedOrdMaps)
            {
                map = cachedOrdMaps.GetValueOrDefault(field.name);
                if (map == null)
                {
                    // uncached, or not a multi dv
                    SortedSetDocValues dv = MultiDocValues.GetSortedSetValues(new MultiReader(codecReaders), field.name);
                    if (dv is MultiSortedSetDocValues mssdv)
                    {
                        map = mssdv.mapping;
                        cachedOrdMaps.Put(field.name, map);
                    }

                    return dv;
                }
            }

            if (Asserts.Enabled && !(map != null))
                throw new InvalidOperationException("map!=null");
            int size = codecReaders.Length;
            SortedSetDocValues[] values = new SortedSetDocValues[size];
            long totalCost = 0;
            for (int i = 0; i < size; i++)
            {
                LeafReader reader = codecReaders[i];
                SortedSetDocValues v = reader.GetSortedSetDocValues(field.name);
                if (v == null)
                {
                    v = DocValues.EmptySortedSet();
                }

                values[i] = v;
                totalCost += v.Cost();
            }

            return new MultiSortedSetDocValues(values, docStarts, map, totalCost);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            throw new NotSupportedException("This method is for searching not for merging");
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    public override FieldsProducer GetPostingsReader()
    {
        FieldsProducer[] producers = DummyArrays.Stream(codecReaders).Map(v=>v.GetPostingsReader()).ToArray();
        return new SlowCompositeFieldsProducerWrapper(producers, docStarts);
    }

    private class SlowCompositeFieldsProducerWrapper : FieldsProducer
    {
        private readonly FieldsProducer[] producers;
        private readonly MultiFields fields;
        internal SlowCompositeFieldsProducerWrapper(FieldsProducer[] producers, int[] docStarts)
        {
            this.producers = producers;
            IList<Fields> subs = new List<Fields>();
            IList<ReaderSlice> slices = new List<ReaderSlice>();
            int i = 0;
            foreach (FieldsProducer producer in producers)
            {
                if (producer != null)
                {
                    subs.Add(producer);
                    slices.Add(new ReaderSlice(docStarts[i], docStarts[i + 1], i));
                }

                i++;
            }

            fields = new MultiFields(subs.ToArray(), slices.ToArray());
        }

        public override void Dispose()
        {
            IOUtils.Dispose(producers);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (FieldsProducer producer in producers)
            {
                if (producer != null)
                {
                    producer.CheckIntegrity(merge);
                }
            }
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return fields.GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            return fields.Terms(field);
        }

        public override int Size()
        {
            return fields.Count();
        }
    }

    public override PointsReader GetPointsReader()
    {
        return new SlowCompositePointsReaderWrapper(this, codecReaders, docStarts);
    }

    private record PointValuesSub(PointValues sub, int docBase):ValidatedRecord
    {
        protected override void Validate()
        {
            Objects.RequireNonNull(sub);
        }
    }

    private class SlowCompositePointsReaderWrapper : PointsReader
    {
        private readonly CodecReader[] codecReaders;
        private readonly PointsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositePointsReaderWrapper(SlowCompositeCodecReaderWrapper pclass, CodecReader[] codecReaders, int[] docStarts)
        {
            this.pclass = pclass;
            this.codecReaders = codecReaders;
            this.readers = DummyArrays.Stream(codecReaders).Map(v=>v.GetPointsReader()).ToArray();
            this.docStarts = docStarts;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(readers);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (PointsReader reader in readers)
            {
                if (reader != null)
                {
                    reader.CheckIntegrity(merge);
                }
            }
        }

        public override PointValues GetValues(string field)
        {
            IList<PointValuesSub> values = new List<PointValuesSub>();
            for (int i = 0; i < readers.Length; ++i)
            {
                FieldInfo fi = codecReaders[i].GetFieldInfos().FieldInfo(field);
                if (fi != null && fi.GetPointDimensionCount() > 0)
                {
                    PointValues v = readers[i].GetValues(field);
                    if (v != null)
                    {
                        // Apparently FieldInfo can claim a field has points, yet the returned
                        // PointValues is null
                        values.Add(new PointValuesSub(v, docStarts[i]));
                    }
                }
            }

            if (values.IsEmpty())
            {
                return null;
            }

            return new AnonymousPointValues(values);
        }

        private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
        {
            public override void Visit(int docID, byte[] packedValue)
            {
                visitor.Visit(docStart + docID, packedValue);
            }

            public override void Visit(int docID)
            {
                visitor.Visit(docStart + docID);
            }

            public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                return visitor.Compare(minPackedValue, maxPackedValue);
            }

            public override void Grow(int count)
            {
                visitor.Grow(count);
            }

            private readonly Lucene.Index.PointValues.IntersectVisitor visitor;
            private readonly int docStart;
            public AnonymousLuceneIndexPointValuesIntersectVisitor(Lucene.Index.PointValues.IntersectVisitor visitor, int docStart)
            {
                this.visitor = visitor;
                this.docStart = docStart;
            }
        }

        private sealed class AnonymousLuceneIndexPointValuesPointTree : Lucene.Index.PointValues.PointTree
        {
            private IList<PointValuesSub> values;

            public AnonymousLuceneIndexPointValuesPointTree(IList<PointValuesSub> values)
            {
                this.values = values;
            }

            public Lucene.Index.PointValues.PointTree Clone()
            {
                return this;
            }

            public void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor)
            {
                foreach (PointValuesSub sub in values)
                {
                    sub.sub.GetPointTree().VisitDocValues(WrapIntersectVisitor(visitor, sub.docBase));
                }
            }

            public void VisitDocIDs(Lucene.Index.PointValues.IntersectVisitor visitor)
            {
                foreach (PointValuesSub sub in values)
                {
                    sub.sub.GetPointTree().VisitDocIDs(WrapIntersectVisitor(visitor, sub.docBase));
                }
            }

            private Lucene.Index.PointValues.IntersectVisitor WrapIntersectVisitor(Lucene.Index.PointValues.IntersectVisitor visitor, int docStart)
            {
                return new AnonymousLuceneIndexPointValuesIntersectVisitor(visitor, docStart);
            }

            public long Size()
            {
                long size = 0;
                foreach (PointValuesSub sub in values)
                {
                    size += sub.sub.Size();
                }

                return size;
            }

            public bool MoveToSibling()
            {
                return false;
            }

            public bool MoveToParent()
            {
                return false;
            }

            public bool MoveToChild()
            {
                return false;
            }

            public byte[] GetMinPackedValue()
            {
                byte[] minPackedValue = null;
                foreach (PointValuesSub sub in values)
                {
                    if (minPackedValue == null)
                    {
                        minPackedValue = (byte[])sub.sub.GetMinPackedValue().Clone();
                    }
                    else
                    {
                        byte[] leafMinPackedValue = sub.sub.GetMinPackedValue();
                        int numIndexDimensions = sub.sub.GetNumIndexDimensions();
                        int numBytesPerDimension = sub.sub.GetBytesPerDimension();
                        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
                        for (int i = 0; i < numIndexDimensions; ++i)
                        {
                            if (comparator(leafMinPackedValue, i * numBytesPerDimension, minPackedValue, i * numBytesPerDimension) < 0)
                            {
                                Array.Copy(leafMinPackedValue, i * numBytesPerDimension, minPackedValue, i * numBytesPerDimension, numBytesPerDimension);
                            }
                        }
                    }
                }

                return minPackedValue;
            }

            public byte[] GetMaxPackedValue()
            {
                byte[] maxPackedValue = null;
                foreach (PointValuesSub sub in values)
                {
                    if (maxPackedValue == null)
                    {
                        maxPackedValue = (byte[])sub.sub.GetMaxPackedValue().Clone();
                    }
                    else
                    {
                        byte[] leafMinPackedValue = sub.sub.GetMaxPackedValue();
                        int numIndexDimensions = sub.sub.GetNumIndexDimensions();
                        int numBytesPerDimension = sub.sub.GetBytesPerDimension();
                        ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(numBytesPerDimension);
                        for (int i = 0; i < numIndexDimensions; ++i)
                        {
                            if (comparator(leafMinPackedValue, i * numBytesPerDimension, maxPackedValue, i * numBytesPerDimension) > 0)
                            {
                                Array.Copy(leafMinPackedValue, i * numBytesPerDimension, maxPackedValue, i * numBytesPerDimension, numBytesPerDimension);
                            }
                        }
                    }
                }

                return maxPackedValue;
            }

            object System.ICloneable.Clone()
            {
                return Clone();
            }
        }

        private sealed class AnonymousPointValues : PointValues
        {
            public override Lucene.Index.PointValues.PointTree GetPointTree()
            {
                return new AnonymousLuceneIndexPointValuesPointTree(values);
            }

            public override byte[] GetMinPackedValue()
            {
                return GetPointTree().GetMinPackedValue();
            }

            public override byte[] GetMaxPackedValue()
            {
                return GetPointTree().GetMaxPackedValue();
            }

            public override int GetNumDimensions()
            {
                return values[0].sub.GetNumDimensions();
            }

            public override int GetNumIndexDimensions()
            {
                return values[0].sub.GetNumIndexDimensions();
            }

            public override int GetBytesPerDimension()
            {
                return values[0].sub.GetBytesPerDimension();
            }

            public override long Size()
            {
                return GetPointTree().Size();
            }

            public override int GetDocCount()
            {
                int docCount = 0;
                foreach (PointValuesSub sub in values)
                {
                    docCount += sub.sub.GetDocCount();
                }

                return docCount;
            }

            private readonly IList<PointValuesSub> values;
            public AnonymousPointValues(IList<PointValuesSub> values)
            {
                this.values = values;
            }
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    public override KnnVectorsReader GetVectorReader()
    {
        return new SlowCompositeKnnVectorsReaderWrapper(this, codecReaders, docStarts);
    }

    private class SlowCompositeKnnVectorsReaderWrapper : KnnVectorsReader
    {
        private readonly CodecReader[] codecReaders;
        private readonly KnnVectorsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositeKnnVectorsReaderWrapper(SlowCompositeCodecReaderWrapper pclass, CodecReader[] codecReaders, int[] docStarts)
        {
            this.pclass = pclass;
            this.codecReaders = codecReaders;
            this.readers = DummyArrays.Stream(codecReaders).Map(v=>v.GetVectorReader()).ToArray();
            this.docStarts = docStarts;
        }

        public override void Dispose()
        {
            IOUtils.Dispose(readers);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            foreach (KnnVectorsReader reader in readers)
            {
                if (reader != null)
                {
                    reader.CheckIntegrity(merge);
                }
            }
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            IList<DocValuesSub<FloatVectorValues>> subs = new List<DocValuesSub<FloatVectorValues>>();
            int i = 0;
            int dimension = -1;
            int size = 0;
            foreach (CodecReader reader in codecReaders)
            {
                FloatVectorValues values = reader.GetFloatVectorValues(field);
                subs.Add(new DocValuesSub<FloatVectorValues>(values, docStarts[i], size));
                if (values != null)
                {
                    if (dimension == -1)
                    {
                        dimension = values.Dimension();
                    }

                    size += values.Size();
                }

                i++;
            }

            return new MergedFloatVectorValues(dimension, size, subs);
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            Dictionary<string, long> map = new Dictionary<string, long>();
            foreach (var reader in readers)
            {
                map = KnnVectorsReader.MergeOffHeapByteSizeMaps(map, reader.GetOffHeapByteSize(fieldInfo));
            }

            return map;
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            int count = 0;
            for (int i = 0; i < readers.Length; i++)
            {
                FieldInfo subFieldInfo = codecReaders[i].GetFieldInfos().FieldInfo(fieldInfo.name);
                if (subFieldInfo != null && subFieldInfo.GetVectorDimension() > 0)
                {
                    count += readers[i].GetVectorCount(subFieldInfo);
                }
            }

            return count;
        }

        internal class MergedFloatVectorValues : FloatVectorValues
        {
            internal readonly int dimension;
            internal readonly int size;
            internal readonly IList<DocValuesSub<FloatVectorValues>> subs;
            internal readonly MergedDocIterator<FloatVectorValues> iter;
            internal readonly int[] starts;
            internal int lastSubIndex;
            internal MergedFloatVectorValues(int dimension, int size, IList<DocValuesSub<FloatVectorValues>> subs)
            {
                this.dimension = dimension;
                this.size = size;
                this.subs = subs;
                iter = new MergedDocIterator<FloatVectorValues>(subs);
                // [0, start(1), ..., size] - we want the extra element
                // to avoid checking for out-of-array bounds
                starts = new int[subs.Count + 1];
                for (int i = 0; i < subs.Count; i++)
                {
                    starts[i] = subs[i].ordStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<FloatVectorValues> GetEnumerator()
            {
                return iter;
            }

            public override int Dimension()
            {
                return dimension;
            }

            public override int Size()
            {
                return size;
            }

            public override FloatVectorValues Copy()
            {
                IList<DocValuesSub<FloatVectorValues>> subsCopy = new List<DocValuesSub<FloatVectorValues>>();
                foreach (DocValuesSub<FloatVectorValues> sub in subs)
                {
                    subsCopy.Add(sub.Copy());
                }

                return new MergedFloatVectorValues(dimension, size, subsCopy);
            }

            public override float[] VectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<FloatVectorValues> sub = subs[lastSubIndex];
                if (Asserts.Enabled && !(sub.sub != null))
                    throw new InvalidOperationException("sub.sub!=null");
                return (sub.sub).VectorValue(ord - sub.ordStart);
            }
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            IList<DocValuesSub<ByteVectorValues>> subs = new List<DocValuesSub<ByteVectorValues>>();
            int i = 0;
            int dimension = -1;
            int size = 0;
            foreach (CodecReader reader in codecReaders)
            {
                ByteVectorValues values = reader.GetByteVectorValues(field);
                subs.Add(new DocValuesSub<ByteVectorValues>(values, docStarts[i], size));
                if (values != null)
                {
                    if (dimension == -1)
                    {
                        dimension = values.Dimension();
                    }

                    size += values.Size();
                }

                i++;
            }

            return new MergedByteVectorValues(dimension, size, subs);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            IList<DocValuesSub<Float16VectorValues>> subs = new List<DocValuesSub<Float16VectorValues>>();
            int i = 0;
            int dimension = -1;
            int size = 0;
            foreach (CodecReader reader in codecReaders)
            {
                Float16VectorValues values = reader.GetFloat16VectorValues(field);
                subs.Add(new DocValuesSub<Float16VectorValues>(values, docStarts[i], size));
                if (values != null)
                {
                    if (dimension == -1)
                    {
                        dimension = values.Dimension();
                    }

                    size += values.Size();
                }

                i++;
            }

            return new MergedFloat16VectorValues(dimension, size, subs);
        }

        internal class MergedFloat16VectorValues : Float16VectorValues
        {
            internal readonly int dimension;
            internal readonly int size;
            internal readonly IList<DocValuesSub<Float16VectorValues>> subs;
            internal readonly MergedDocIterator<Float16VectorValues> iter;
            internal readonly int[] starts;
            internal int lastSubIndex;

            internal MergedFloat16VectorValues(int dimension, int size, IList<DocValuesSub<Float16VectorValues>> subs)
            {
                this.dimension = dimension;
                this.size = size;
                this.subs = subs;
                iter = new MergedDocIterator<Float16VectorValues>(subs);
                // [0, start(1), ..., size] - we want the extra element
                // to avoid checking for out-of-array bounds
                starts = new int[subs.Count + 1];
                for (int i = 0; i < subs.Count; i++)
                {
                    starts[i] = subs[i].ordStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<Float16VectorValues> GetEnumerator()
            {
                return iter;
            }

            public override int Dimension()
            {
                return dimension;
            }

            public override int Size()
            {
                return size;
            }

            public override Float16VectorValues Copy()
            {
                IList<DocValuesSub<Float16VectorValues>> subsCopy = new List<DocValuesSub<Float16VectorValues>>();
                foreach (DocValuesSub<Float16VectorValues> sub in subs)
                {
                    subsCopy.Add(sub.Copy());
                }

                return new MergedFloat16VectorValues(dimension, size, subsCopy);
            }

            public override short[] VectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<Float16VectorValues> sub = subs[lastSubIndex];
                if (Asserts.Enabled && !(sub.sub != null))
                    throw new InvalidOperationException("sub.sub!=null");
                return (sub.sub).VectorValue(ord - sub.ordStart);
            }
        }

        internal class MergedByteVectorValues : ByteVectorValues
        {
            internal readonly int dimension;
            internal readonly int size;
            internal readonly IList<DocValuesSub<ByteVectorValues>> subs;
            internal readonly MergedDocIterator<ByteVectorValues> iter;
            internal readonly int[] starts;
            internal int lastSubIndex;
            internal MergedByteVectorValues(int dimension, int size, IList<DocValuesSub<ByteVectorValues>> subs)
            {
                this.dimension = dimension;
                this.size = size;
                this.subs = subs;
                iter = new MergedDocIterator<ByteVectorValues>(subs);
                // [0, start(1), ..., size] - we want the extra element
                // to avoid checking for out-of-array bounds
                starts = new int[subs.Count + 1];
                for (int i = 0; i < subs.Count; i++)
                {
                    starts[i] = subs[i].ordStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<ByteVectorValues> GetEnumerator()
            {
                return iter;
            }

            public override int Dimension()
            {
                return dimension;
            }

            public override int Size()
            {
                return size;
            }

            public override byte[] VectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.  We maintain lastSubIndex since we expect some
                // repetition.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<ByteVectorValues> sub = subs[lastSubIndex];
                return sub.sub.VectorValue(ord - sub.ordStart);
            }

            public override ByteVectorValues Copy()
            {
                IList<DocValuesSub<ByteVectorValues>> newSubs = new List<DocValuesSub<ByteVectorValues>>();
                foreach (DocValuesSub<ByteVectorValues> sub in subs)
                {
                    newSubs.Add(sub.Copy());
                }

                return new MergedByteVectorValues(dimension, size, newSubs);
            }
        }

        private static int FindSub(int ord, int lastSubIndex, int[] starts)
        {
            if (ord >= starts[lastSubIndex])
            {
                if (ord >= starts[lastSubIndex + 1])
                {
                    return BinarySearchStarts(starts, ord, lastSubIndex + 1, starts.Length);
                }
            }
            else
            {
                return BinarySearchStarts(starts, ord, 0, lastSubIndex);
            }

            return lastSubIndex;
        }

        private static int BinarySearchStarts(int[] starts, int ord, int from, int to)
        {
            int pos = DummyArrays.BinarySearch(starts, from, to, ord);
            if (pos < 0)
            {
                // subtract one since binarySearch returns an *insertion point*
                return -2 - pos;
            }
            else
            {
                while (pos < starts.Length - 1 && starts[pos + 1] == ord)
                {
                    // DummyArrays.binarySearch can return any of a sequence of repeated value
                    // but we always want the last one
                    ++pos;
                }

                return pos;
            }
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        private readonly SlowCompositeCodecReaderWrapper pclass;
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return null;
    }

    public override FieldInfos GetFieldInfos()
    {
        return fieldInfos;
    }

    public override Bits GetLiveDocs()
    {
        return liveDocs;
    }

    public override LeafMetaData GetMetaData()
    {
        return meta;
    }

    internal int numDocs = -1;
    public override int NumDocs()
    {
        lock (this)
        {
            // Compute the number of docs lazily, in case some leaves need to recompute it the first time it
            // is called, see BaseCompositeReader#numDocs.
            if (numDocs == -1)
            {
                numDocs = 0;
                foreach (CodecReader reader in codecReaders)
                {
                    numDocs += reader.NumDocs();
                }
            }

            return numDocs;
        }
    }

    public override int MaxDoc()
    {
        return docStarts[docStarts.Length - 1];
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return null;
    }
}
