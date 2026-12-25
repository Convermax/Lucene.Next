using Lucene.Codecs;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Index.MultiDocValues;

namespace Lucene.Index;

/// <summary>
/// A merged <see cref="CodecReader"/> view of multiple <see cref="CodecReader"/>. This view is primarily
/// targeted at merging, not searching.
/// </summary>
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
        }
    }

    private readonly LeafMetaData meta;
    private readonly CodecReader[] codecReaders;
    private readonly int[] docStarts;
    private readonly FieldInfos fieldInfos;
    private readonly IBits liveDocs;
    private SlowCompositeCodecReaderWrapper(IList<CodecReader> codecReaders)
    {
        this.codecReaders = codecReaders.ToArray();
        docStarts = new int[codecReaders.Count + 1];
        int i = 0;
        int docStart = 0;
        foreach (CodecReader reader in codecReaders)
        {
            i++;
            docStart += reader.MaxDoc;
            docStarts[i] = docStart;
        }

        int majorVersion = -1;
        Version minVersion = null;
        bool hasBlocks = false;
        foreach (CodecReader reader in codecReaders)
        {
            LeafMetaData readerMeta = reader.MetaData;
            if (majorVersion == -1)
            {
                majorVersion = readerMeta.CreatedVersionMajor;
            }
            else if (majorVersion != readerMeta.CreatedVersionMajor)
            {
                throw new ArgumentException("Cannot combine leaf readers created with different major versions");
            }

            if (minVersion == null)
            {
                minVersion = readerMeta.MinVersion;
            }
            else if (minVersion.OnOrAfter(readerMeta.MinVersion))
            {
                minVersion = readerMeta.MinVersion;
            }

            hasBlocks |= readerMeta.HasBlocks;
        }

        meta = new LeafMetaData(majorVersion, minVersion, null, hasBlocks);
        MultiReader multiReader = new MultiReader(codecReaders.ToArray());
        fieldInfos = FieldInfos.GetMergedFieldInfos(multiReader);
        liveDocs = MultiBits.GetLiveDocs(multiReader);
    }

    private int DocIdToReaderId(int doc)
    {
        Objects.CheckIndex(doc, docStarts[docStarts.Length - 1]);
        int readerId = Arrays.BinarySearch(docStarts, doc);
        if (readerId < 0)
        {
            readerId = -2 - readerId;
        }

        return readerId;
    }

    public override StoredFieldsReader FieldsReader
    {
        get
        {
            StoredFieldsReader[] readers = Arrays.Stream(codecReaders).Map(v => v.FieldsReader).ToArray();
            return new SlowCompositeStoredFieldsReaderWrapper(this, readers, docStarts);
        }
    }

    // Remap FieldInfos to make sure consumers only see field infos from the composite reader, not
    // from individual leaves
    private FieldInfo Remap(FieldInfo info)
    {
        return fieldInfos.GetFieldInfo(info.Name);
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
            return new SlowCompositeStoredFieldsReaderWrapper(pclass, Arrays.Stream(readers).Map(v => v.Clone()).ToArray(), docStarts);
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

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            int readerId = this.pclass.DocIdToReaderId(docID);
            readers[readerId].VisitDocument(docID - docStarts[readerId], new AnonymousStoredFieldVisitor(this, visitor));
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

    public override TermVectorsReader TermVectorsReader
    {
        get
        {
            TermVectorsReader[] readers = Arrays.Stream(codecReaders).Map(v => v.TermVectorsReader).ToArray();
            return new SlowCompositeTermVectorsReaderWrapper(this, readers, docStarts);
        }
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
            return new SlowCompositeTermVectorsReaderWrapper(pclass, Arrays.Stream(readers).Map(v => v.Clone()).ToArray(), docStarts);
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

    public override NormsProducer NormsReader => new SlowCompositeNormsProducer(codecReaders);

    private class SlowCompositeNormsProducer : NormsProducer
    {
        private readonly CodecReader[] codecReaders;
        private readonly NormsProducer[] producers;
        internal SlowCompositeNormsProducer(CodecReader[] codecReaders)
        {
            this.codecReaders = codecReaders;
            this.producers = Arrays.Stream(codecReaders).Map(v => v.NormsReader).ToArray();
        }

        public override void Dispose()
        {
            IOUtils.Dispose(producers);
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return MultiDocValues.GetNormValues(new MultiReader(codecReaders), field.Name);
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
    }

    private record DocValuesSub<T>(T Sub, int DocStart, int OrdStart)
        where T : KnnVectorValues
    {
        internal virtual DocValuesSub<T> Copy()
        {
            if (Sub == null)
            {
                // a segment with no vectors for the field: nothing to copy, and the record is immutable
                return this;
            }

            return new DocValuesSub<T>((T)Sub.Copy(), DocStart, OrdStart);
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

        public override int DocID => doc;

        public override int Index => ord;

        public override int NextDoc()
        {
            while (true)
            {
                if (current.Sub != null)
                {
                    int next = currentIterator.NextDoc();
                    if (next != NoMoreDocs)
                    {
                        ++ord;
                        return doc = current.DocStart + next;
                    }
                }

                if (it.MoveNext() == false)
                {
                    ord = NoMoreDocs;
                    return doc = NoMoreDocs;
                }

                current = it.Current;
                currentIterator = CurrentIterator();
                ord = current.OrdStart - 1;
            }
        }

        private KnnVectorValues.DocIndexIterator CurrentIterator()
        {
            if (current.Sub != null)
            {
                return current.Sub.GetIterator();
            }
            else
            {
                return null;
            }
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }
    }

    public override DocValuesProducer DocValuesReader => new SlowCompositeDocValuesProducerWrapper(codecReaders, docStarts);

    private class SlowCompositeDocValuesProducerWrapper : DocValuesProducer
    {
        private readonly CodecReader[] codecReaders;
        private readonly DocValuesProducer[] producers;
        private readonly int[] docStarts;
        private readonly Dictionary<string, OrdinalMap> cachedOrdMaps = new Dictionary<string, OrdinalMap>();
        internal SlowCompositeDocValuesProducerWrapper(CodecReader[] codecReaders, int[] docStarts)
        {
            this.codecReaders = codecReaders;
            this.producers = Arrays.Stream(codecReaders).Map(v => v.DocValuesReader).ToArray();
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
            return MultiDocValues.GetNumericValues(new MultiReader(codecReaders), field.Name);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            return MultiDocValues.GetBinaryValues(new MultiReader(codecReaders), field.Name);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            OrdinalMap? map = null;
            lock (cachedOrdMaps)
            {
                map = cachedOrdMaps.GetValueOrDefault(field.Name);
                if (map == null)
                {
                    // uncached, or not a multi dv
                    SortedDocValues dv = MultiDocValues.GetSortedValues(new MultiReader(codecReaders), field.Name);
                    if (dv is MultiSortedDocValues msdv)
                    {
                        map = msdv.Mapping;
                        cachedOrdMaps.Put(field.Name, map);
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
                SortedDocValues v = reader.GetSortedDocValues(field.Name);
                if (v == null)
                {
                    v = DocValues.EmptySorted();
                }

                values[i] = v;
                totalCost += v.Cost;
            }

            return new MultiSortedDocValues(values, docStarts, map, totalCost);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            return MultiDocValues.GetSortedNumericValues(new MultiReader(codecReaders), field.Name);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            OrdinalMap map = null;
            lock (cachedOrdMaps)
            {
                map = cachedOrdMaps.GetValueOrDefault(field.Name);
                if (map == null)
                {
                    // uncached, or not a multi dv
                    SortedSetDocValues dv = MultiDocValues.GetSortedSetValues(new MultiReader(codecReaders), field.Name);
                    if (dv is MultiSortedSetDocValues mssdv)
                    {
                        map = mssdv.Mapping;
                        cachedOrdMaps.Put(field.Name, map);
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
                SortedSetDocValues v = reader.GetSortedSetDocValues(field.Name);
                if (v == null)
                {
                    v = DocValues.EmptySortedSet();
                }

                values[i] = v;
                totalCost += v.Cost;
            }

            return new MultiSortedSetDocValues(values, docStarts, map, totalCost);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            throw new NotSupportedException("This method is for searching not for merging");
        }
    }

    public override FieldsProducer PostingsReader
    {
        get
        {
            FieldsProducer[] producers = Arrays.Stream(codecReaders).Map(v => v.PostingsReader).ToArray();
            return new SlowCompositeFieldsProducerWrapper(producers, docStarts);
        }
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

        public override Terms GetTerms(string field)
        {
            return fields.GetTerms(field);
        }

        public override int Count => fields.Count();
    }

    public override PointsReader PointsReader => new SlowCompositePointsReaderWrapper(codecReaders, docStarts);

    private record PointValuesSub(PointValues Sub, int DocBase) : ValidatedRecord
    {
        protected override void Validate()
        {
            Objects.RequireNonNull(Sub);
        }
    }

    private class SlowCompositePointsReaderWrapper : PointsReader
    {
        private readonly CodecReader[] codecReaders;
        private readonly PointsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositePointsReaderWrapper(CodecReader[] codecReaders, int[] docStarts)
        {
            this.codecReaders = codecReaders;
            this.readers = Arrays.Stream(codecReaders).Map(v => v.PointsReader).ToArray();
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
                FieldInfo fi = codecReaders[i].FieldInfos.GetFieldInfo(field);
                if (fi != null && fi.PointDimensionCount > 0)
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

        private sealed class AnonymousIntersectVisitor : PointValues.IntersectVisitor
        {
            public override void Visit(int docID, byte[] packedValue)
            {
                visitor.Visit(docStart + docID, packedValue);
            }

            public override void Visit(int docID)
            {
                visitor.Visit(docStart + docID);
            }

            public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                return visitor.Compare(minPackedValue, maxPackedValue);
            }

            public override void Grow(int count)
            {
                visitor.Grow(count);
            }

            private readonly PointValues.IntersectVisitor visitor;
            private readonly int docStart;
            public AnonymousIntersectVisitor(PointValues.IntersectVisitor visitor, int docStart)
            {
                this.visitor = visitor;
                this.docStart = docStart;
            }
        }

        private sealed class AnonymousPointTree : PointValues.IPointTree
        {
            private IList<PointValuesSub> values;

            public AnonymousPointTree(IList<PointValuesSub> values)
            {
                this.values = values;
            }

            public PointValues.IPointTree Clone()
            {
                return this;
            }

            public void VisitDocValues(PointValues.IntersectVisitor visitor)
            {
                foreach (PointValuesSub sub in values)
                {
                    sub.Sub.GetPointTree().VisitDocValues(WrapIntersectVisitor(visitor, sub.DocBase));
                }
            }

            public void VisitDocIDs(PointValues.IntersectVisitor visitor)
            {
                foreach (PointValuesSub sub in values)
                {
                    sub.Sub.GetPointTree().VisitDocIDs(WrapIntersectVisitor(visitor, sub.DocBase));
                }
            }

            private PointValues.IntersectVisitor WrapIntersectVisitor(PointValues.IntersectVisitor visitor, int docStart)
            {
                return new AnonymousIntersectVisitor(visitor, docStart);
            }

            public long Count
            {
                get
                {
                    long size = 0;
                    foreach (PointValuesSub sub in values)
                    {
                        size += sub.Sub.Count;
                    }

                    return size;
                }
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

            public byte[] MinPackedValue
            {
                get
                {
                    byte[] minPackedValue = null;
                    foreach (PointValuesSub sub in values)
                    {
                        if (minPackedValue == null)
                        {
                            minPackedValue = (byte[])sub.Sub.MinPackedValue.Clone();
                        }
                        else
                        {
                            byte[] leafMinPackedValue = sub.Sub.MinPackedValue;
                            int numIndexDimensions = sub.Sub.NumIndexDimensions;
                            int numBytesPerDimension = sub.Sub.BytesPerDimension;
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
            }

            public byte[] MaxPackedValue
            {
                get
                {
                    byte[] maxPackedValue = null;
                    foreach (PointValuesSub sub in values)
                    {
                        if (maxPackedValue == null)
                        {
                            maxPackedValue = (byte[])sub.Sub.MaxPackedValue.Clone();
                        }
                        else
                        {
                            byte[] leafMinPackedValue = sub.Sub.MaxPackedValue;
                            int numIndexDimensions = sub.Sub.NumIndexDimensions;
                            int numBytesPerDimension = sub.Sub.BytesPerDimension;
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
            }

            object ICloneable.Clone()
            {
                return Clone();
            }
        }

        private sealed class AnonymousPointValues : PointValues
        {
            public override PointValues.IPointTree GetPointTree()
            {
                return new AnonymousPointTree(values);
            }

            public override byte[] MinPackedValue => GetPointTree().MinPackedValue;

            public override byte[] MaxPackedValue => GetPointTree().MaxPackedValue;

            public override int NumDimensions => values[0].Sub.NumDimensions;

            public override int NumIndexDimensions => values[0].Sub.NumIndexDimensions;

            public override int BytesPerDimension => values[0].Sub.BytesPerDimension;

            public override long Count => GetPointTree().Count;

            public override int DocCount
            {
                get
                {
                    int docCount = 0;
                    foreach (PointValuesSub sub in values)
                    {
                        docCount += sub.Sub.DocCount;
                    }

                    return docCount;
                }
            }

            private readonly IList<PointValuesSub> values;
            public AnonymousPointValues(IList<PointValuesSub> values)
            {
                this.values = values;
            }
        }
    }

    public override KnnVectorsReader VectorReader => new SlowCompositeKnnVectorsReaderWrapper(codecReaders, docStarts);

    private class SlowCompositeKnnVectorsReaderWrapper : KnnVectorsReader
    {
        private readonly CodecReader[] codecReaders;
        private readonly KnnVectorsReader[] readers;
        private readonly int[] docStarts;
        internal SlowCompositeKnnVectorsReaderWrapper(CodecReader[] codecReaders, int[] docStarts)
        {
            this.codecReaders = codecReaders;
            this.readers = Arrays.Stream(codecReaders).Map(v => v.VectorReader).ToArray();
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
                        dimension = values.Dimension;
                    }

                    size += values.Count;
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
                FieldInfo subFieldInfo = codecReaders[i].FieldInfos.GetFieldInfo(fieldInfo.Name);
                if (subFieldInfo != null && subFieldInfo.VectorDimension > 0)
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
                    starts[i] = subs[i].OrdStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<FloatVectorValues> GetIterator()
            {
                return iter;
            }

            public override int Dimension => dimension;

            public override int Count => size;

            public override FloatVectorValues Copy()
            {
                IList<DocValuesSub<FloatVectorValues>> subsCopy = new List<DocValuesSub<FloatVectorValues>>();
                foreach (DocValuesSub<FloatVectorValues> sub in subs)
                {
                    subsCopy.Add(sub.Copy());
                }

                return new MergedFloatVectorValues(dimension, size, subsCopy);
            }

            public override float[] GetVectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<FloatVectorValues> sub = subs[lastSubIndex];
                if (Asserts.Enabled && !(sub.Sub != null))
                    throw new InvalidOperationException("sub.sub!=null");
                return sub.Sub.GetVectorValue(ord - sub.OrdStart);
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
                        dimension = values.Dimension;
                    }

                    size += values.Count;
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
                        dimension = values.Dimension;
                    }

                    size += values.Count;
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
                    starts[i] = subs[i].OrdStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<Float16VectorValues> GetIterator()
            {
                return iter;
            }

            public override int Dimension => dimension;

            public override int Count => size;

            public override Float16VectorValues Copy()
            {
                IList<DocValuesSub<Float16VectorValues>> subsCopy = new List<DocValuesSub<Float16VectorValues>>();
                foreach (DocValuesSub<Float16VectorValues> sub in subs)
                {
                    subsCopy.Add(sub.Copy());
                }

                return new MergedFloat16VectorValues(dimension, size, subsCopy);
            }

            public override short[] GetVectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<Float16VectorValues> sub = subs[lastSubIndex];
                if (Asserts.Enabled && !(sub.Sub != null))
                    throw new InvalidOperationException("sub.sub!=null");
                return sub.Sub.GetVectorValue(ord - sub.OrdStart);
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
                    starts[i] = subs[i].OrdStart;
                }

                starts[starts.Length - 1] = size;
            }

            public override MergedDocIterator<ByteVectorValues> GetIterator()
            {
                return iter;
            }

            public override int Dimension => dimension;

            public override int Count => size;

            public override byte[] GetVectorValue(int ord)
            {
                if (Asserts.Enabled && !(ord >= 0 && ord < size))
                    throw new InvalidOperationException("ord>=0&&ord<size");
                // We need to implement fully random-access API here in order to support callers like
                // SortingCodecReader that rely on it.  We maintain lastSubIndex since we expect some
                // repetition.
                lastSubIndex = FindSub(ord, lastSubIndex, starts);
                DocValuesSub<ByteVectorValues> sub = subs[lastSubIndex];
                return sub.Sub.GetVectorValue(ord - sub.OrdStart);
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
            int pos = Arrays.BinarySearch(starts, from, to, ord);
            if (pos < 0)
            {
                // subtract one since binarySearch returns an *insertion point*
                return -2 - pos;
            }
            else
            {
                while (pos < starts.Length - 1 && starts[pos + 1] == ord)
                {
                    // Arrays.binarySearch can return any of a sequence of repeated value
                    // but we always want the last one
                    ++pos;
                }

                return pos;
            }
        }

        public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }
    }

    public override ICacheHelper CoreCacheHelper => null;

    public override FieldInfos FieldInfos => fieldInfos;

    public override IBits LiveDocs => liveDocs;

    public override LeafMetaData MetaData => meta;

    internal int numDocs = -1;
    public override int NumDocs
    {
        get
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
                        numDocs += reader.NumDocs;
                    }
                }

                return numDocs;
            }
        }
    }

    public override int MaxDoc => docStarts[docStarts.Length - 1];

    public override ICacheHelper ReaderCacheHelper => null;
}
