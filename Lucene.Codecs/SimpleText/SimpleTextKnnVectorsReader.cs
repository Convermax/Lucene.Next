using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.SimpleText.SimpleTextKnnVectorsWriter;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// Reads vector values from a simple text format. All vectors are read up front and cached in RAM in
/// order to support random access. <b>FOR RECREATIONAL USE ONLY</b>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextKnnVectorsReader : KnnVectorsReader
{
    private static readonly BytesRef Empty = new BytesRef("");
    private readonly SegmentReadState readState;
    private readonly IndexInput dataIn;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private readonly IntObjectHashMap<FieldEntry> fieldEntries = new IntObjectHashMap<FieldEntry>();
    internal SimpleTextKnnVectorsReader(SegmentReadState readState)
    {
        this.readState = readState;
        string metaFileName = IndexFileNames.SegmentFileName(readState.SegmentInfo.Name, readState.SegmentSuffix, SimpleTextKnnVectorsFormat.MetaExtension);
        string vectorFileName = IndexFileNames.SegmentFileName(readState.SegmentInfo.Name, readState.SegmentSuffix, SimpleTextKnnVectorsFormat.VectorExtension);
        try
        {
            using (ChecksumIndexInput @in = readState.Directory.OpenChecksumInput(metaFileName))
            {
                int fieldNumber = ReadInt(@in, FieldNumber);
                while (fieldNumber != -1)
                {
                    string fieldName = ReadString(@in, FieldName);
                    long vectorDataOffset = ReadLong(@in, VectorDataOffset);
                    long vectorDataLength = ReadLong(@in, VectorDataLength);
                    int dimension = ReadInt(@in, VectorDimension);
                    int size = ReadInt(@in, Size);
                    int[] docIds = new int[size];
                    for (int i = 0; i < size; i++)
                    {
                        docIds[i] = ReadInt(@in, Empty);
                    }

                    if (Asserts.Enabled && !(fieldEntries.ContainsKey(fieldNumber) == false))
                        throw new InvalidOperationException("fieldEntries.ContainsKey(fieldNumber)==false");
                    fieldEntries.Put(fieldNumber, new FieldEntry(dimension, vectorDataOffset, vectorDataLength, docIds, readState.FieldInfos.GetFieldInfo(fieldName).VectorSimilarityFunction));
                    fieldNumber = ReadInt(@in, FieldNumber);
                }

                SimpleTextUtil.CheckFooter(@in);
                dataIn = readState.Directory.OpenInput(vectorFileName, IOContext.Default);
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        if (info == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.VectorDimension;
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[info.Number];
        if (fieldEntry == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        if (dimension != fieldEntry.Dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.Dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.VectorDataOffset, fieldEntry.VectorDataLength);
        return new SimpleTextFloatVectorValues(fieldEntry, bytesSlice);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        if (info == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.VectorDimension;
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[info.Number];
        if (fieldEntry == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        if (dimension != fieldEntry.Dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.Dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.VectorDataOffset, fieldEntry.VectorDataLength);
        return new SimpleTextByteVectorValues(fieldEntry, bytesSlice);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        if (info == null)
        {
            return null;
        }

        int dimension = info.VectorDimension;
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries.Get(info.Number);
        if (fieldEntry == null)
        {
            return null;
        }

        if (dimension != fieldEntry.Dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.Dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.VectorDataOffset, fieldEntry.VectorDataLength);
        return new SimpleTextFloat16VectorValues(fieldEntry, bytesSlice);
    }

    public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        FloatVectorValues values = GetFloatVectorValues(field);
        if (target.Length != values.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension);
        }

        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.VectorSimilarityFunction;
        for (int ord = 0; ord < values.Count; ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.GetBits() != null && acceptDocs.GetBits()[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated)
            {
                break;
            }

            float[] vector = values.GetVectorValue(ord);
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        ByteVectorValues values = GetByteVectorValues(field);
        if (target.Length != values.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension);
        }

        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.VectorSimilarityFunction;
        for (int ord = 0; ord < values.Count; ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.GetBits() != null && acceptDocs.GetBits()[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated)
            {
                break;
            }

            byte[] vector = values.GetVectorValue(ord);
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        Float16VectorValues values = GetFloat16VectorValues(field);
        if (target.Length != values.Dimension)
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension);
        }

        FieldInfo info = readState.FieldInfos.GetFieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.VectorSimilarityFunction;
        for (int ord = 0; ord < values.Count; ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.GetBits() != null && acceptDocs.GetBits().Get(doc) == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated)
            {
                break;
            }

            short[] vector = values.GetVectorValue(ord);
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        IndexInput clone = dataIn.Clone();
        clone.Seek(0);
        // checksum is fixed-width encoded with 20 bytes, plus 1 byte for newline (the space is included
        // in SimpleTextUtil.CHECKSUM):
        long footerStartPos = dataIn.Length - (SimpleTextUtil.checksum.Length + 21);
        ChecksumIndexInput input = new BufferedChecksumIndexInput(clone);
        // when there's no actual vector data written (e.g. tested in
        // TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs)
        // the first line in dataInput will be, checksum 00000000000000000000
        if (footerStartPos == 0)
        {
            SimpleTextUtil.CheckFooter(input);
            return;
        }

        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (input.FilePointer >= footerStartPos)
            {
                // Make sure we landed at precisely the right location:
                if (input.FilePointer != footerStartPos)
                {
                    throw new CorruptIndexException("SimpleText failure: footer does not start at expected position current=" + input.FilePointer + " vs expected=" + footerStartPos, input);
                }

                SimpleTextUtil.CheckFooter(input);
                break;
            }
        }
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        FieldEntry fieldEntry = fieldEntries[fieldInfo.Number];
        if (fieldEntry == null)
        {
            return null;
        }

        // all in-heap
        return Map.Of<string, long>();
    }

    public override int GetVectorCount(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        FieldEntry fieldEntry = fieldEntries.Get(fieldInfo.Number);
        if (fieldEntry == null)
        {
            throw new ArgumentException("field=\"" + fieldInfo.Name + "\" not found");
        }

        return fieldEntry.Count;
    }

    public override void Dispose()
    {
        dataIn.Dispose();
    }

    private record FieldEntry(int Dimension, long VectorDataOffset, long VectorDataLength, int[] OrdToDoc, VectorSimilarityFunction SimilarityFunction)
    {
        internal virtual int Count => OrdToDoc.Length;
    }

    private class SimpleTextFloatVectorValues : FloatVectorValues
    {
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly FieldEntry entry;
        private readonly IndexInput @in;
        private readonly float[][] values;
        internal int curOrd;
        internal SimpleTextFloatVectorValues(FieldEntry entry, IndexInput @in)
        {
            this.entry = entry;
            this.@in = @in;
            values = new float[entry.Count][];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new float[entry.Dimension];
            }
            curOrd = -1;
            ReadAllVectors();
        }

        private SimpleTextFloatVectorValues(SimpleTextFloatVectorValues other)
        {
            this.entry = other.entry;
            this.@in = other.@in.Clone();
            this.values = other.values;
            this.curOrd = other.curOrd;
        }

        public override int Dimension => entry.Dimension;

        public override int Count => entry.Count;

        public override float[] GetVectorValue(int ord)
        {
            return values[ord];
        }

        public override int OrdToDoc(int ord)
        {
            return entry.OrdToDoc[ord];
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateSparseIterator();
        }

        public override IVectorScorer GetScorer(float[] target)
        {
            if (Count == 0)
            {
                return null;
            }

            SimpleTextFloatVectorValues simpleTextFloatVectorValues = new SimpleTextFloatVectorValues(this);
            DocIndexIterator iterator = simpleTextFloatVectorValues.GetIterator();
            return new AnonymousVectorScorer(this, iterator, simpleTextFloatVectorValues, target);
        }

        private sealed class AnonymousVectorScorer : IVectorScorer
        {
            public float Score()
            {
                int ord = iterator.Index;
                return this.pclass.entry.SimilarityFunction.Compare(simpleTextFloatVectorValues.GetVectorValue(ord), target);
            }

            public DocIdSetIterator GetIterator()
            {
                return iterator;
            }

            private readonly SimpleTextFloatVectorValues pclass;
            private readonly DocIndexIterator iterator;
            private readonly SimpleTextFloatVectorValues simpleTextFloatVectorValues;
            private readonly float[] target;
            public AnonymousVectorScorer(SimpleTextFloatVectorValues pclass, DocIndexIterator iterator, SimpleTextFloatVectorValues simpleTextFloatVectorValues, float[] target)
            {
                this.pclass = pclass;
                this.iterator = iterator;
                this.simpleTextFloatVectorValues = simpleTextFloatVectorValues;
                this.target = target;
            }
        }

        private void ReadAllVectors()
        {
            foreach (float[] value in values)
            {
                ReadVector(value);
            }
        }

        private void ReadVector(float[] value)
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            // skip leading "[" and strip trailing "]"
            string s = new BytesRef(scratch.Bytes, 1, scratch.Length - 2).Utf8ToString();
            string[] floatStrings = s.Split(",");
            if (Asserts.Enabled && !(floatStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " floats");
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = float.Parse(floatStrings[i], NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        public override SimpleTextFloatVectorValues Copy()
        {
            return this;
        }
    }

    private class SimpleTextFloat16VectorValues : Float16VectorValues
    {
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly FieldEntry entry;
        private readonly IndexInput @in;
        private readonly short[][] values;

        internal int curOrd;

        internal SimpleTextFloat16VectorValues(FieldEntry entry, IndexInput @in)
        {
            this.entry = entry;
            this.@in = @in;
            values = new short[entry.Count][];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new short[entry.Dimension];
            }
            curOrd = -1;
            ReadAllVectors();
        }

        private SimpleTextFloat16VectorValues(SimpleTextFloat16VectorValues other)
        {
            this.entry = other.entry;
            this.@in = other.@in.Clone();
            this.values = other.values;
            this.curOrd = other.curOrd;
        }

        public override int Dimension => entry.Dimension;

        public override int Count => entry.Count;

        public override short[] GetVectorValue(int ord)
        {
            return values[ord];
        }

        public override int OrdToDoc(int ord)
        {
            return entry.OrdToDoc[ord];
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateSparseIterator();
        }

        public override IVectorScorer GetScorer(short[] target)
        {
            if (Count == 0)
            {
                return null;
            }

            SimpleTextFloat16VectorValues simpleTextFloat16VectorValues = new SimpleTextFloat16VectorValues(this);
            DocIndexIterator iterator = simpleTextFloat16VectorValues.GetIterator();
            return new AnonymousVectorScorer1(this, iterator, simpleTextFloat16VectorValues, target);
        }

        private sealed class AnonymousVectorScorer1(SimpleTextFloat16VectorValues pclass, DocIndexIterator iterator, SimpleTextFloat16VectorValues simpleTextFloat16VectorValues, short[] target) : IVectorScorer
        {
            public float Score()
            {
                int ord = iterator.Index;
                return pclass.entry.SimilarityFunction.Compare(simpleTextFloat16VectorValues.GetVectorValue(ord), target);
            }

            public DocIdSetIterator GetIterator()
            {
                return iterator;
            }
        }

        private void ReadAllVectors()
        {
            foreach (short[] value in values)
            {
                ReadVector(value);
            }
        }

        private void ReadVector(short[] value)
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            // skip leading "[" and strip trailing "]"
            string s = new BytesRef(scratch.Bytes, 1, scratch.Length - 2).Utf8ToString();
            string[] shortStrings = s.Split(",");
            if (Asserts.Enabled && !(shortStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " shorts");
            for (int i = 0; i < shortStrings.Length; i++)
            {
                value[i] = short.Parse(shortStrings[i].Trim(), CultureInfo.InvariantCulture);
            }
        }

        public override SimpleTextFloat16VectorValues Copy()
        {
            return this;
        }
    }

    private class SimpleTextByteVectorValues : ByteVectorValues
    {
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly FieldEntry entry;
        private readonly IndexInput @in;
        private readonly BytesRef binaryValue;
        private readonly byte[][] values;
        internal int curOrd;
        internal SimpleTextByteVectorValues(FieldEntry entry, IndexInput @in)
        {
            this.entry = entry;
            this.@in = @in;
            values = new byte[entry.Count][];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new byte[entry.Dimension];
            }
            binaryValue = new BytesRef(entry.Dimension);
            binaryValue.Length = binaryValue.Bytes.Length;
            curOrd = -1;
            ReadAllVectors();
        }

        private SimpleTextByteVectorValues(SimpleTextByteVectorValues other)
        {
            this.entry = other.entry;
            this.@in = other.@in.Clone();
            this.values = other.values;
            this.binaryValue = new BytesRef(entry.Dimension);
            this.binaryValue.Length = binaryValue.Bytes.Length;
            this.curOrd = other.curOrd;
        }

        public override int Dimension => entry.Dimension;

        public override int Count => entry.Count;

        public override byte[] GetVectorValue(int ord)
        {
            binaryValue.Bytes = values[ord];
            return binaryValue.Bytes;
        }

        public override int OrdToDoc(int ord)
        {
            return entry.OrdToDoc[ord];
        }

        public override DocIndexIterator GetIterator()
        {
            return CreateSparseIterator();
        }

        public override IVectorScorer GetScorer(byte[] target)
        {
            if (Count == 0)
            {
                return null;
            }

            SimpleTextByteVectorValues simpleTextByteVectorValues = new SimpleTextByteVectorValues(this);
            return new AnonymousVectorScorer2(this, simpleTextByteVectorValues, target);
        }

        private sealed class AnonymousVectorScorer2 : IVectorScorer
        {
            internal DocIndexIterator it;
            public float Score()
            {
                int ord = it.Index;
                return this.pclass.entry.SimilarityFunction.Compare(simpleTextByteVectorValues.GetVectorValue(ord), target);
            }

            public DocIdSetIterator GetIterator()
            {
                return it;
            }

            private readonly SimpleTextByteVectorValues pclass;
            private readonly SimpleTextByteVectorValues simpleTextByteVectorValues;
            private readonly byte[] target;
            public AnonymousVectorScorer2(SimpleTextByteVectorValues pclass, SimpleTextByteVectorValues simpleTextByteVectorValues, byte[] target)
            {
                this.pclass = pclass;
                this.simpleTextByteVectorValues = simpleTextByteVectorValues;
                this.target = target;
                it = simpleTextByteVectorValues.GetIterator();
            }
        }

        private void ReadAllVectors()
        {
            foreach (byte[] value in values)
            {
                ReadVector(value);
            }
        }

        private void ReadVector(byte[] value)
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            // skip leading "[" and strip trailing "]"
            string s = new BytesRef(scratch.Bytes, 1, scratch.Length - 2).Utf8ToString();
            string[] floatStrings = s.Split(",");
            if (Asserts.Enabled && !(floatStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " floats");
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = (byte)(int)float.Parse(floatStrings[i], NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        public override SimpleTextByteVectorValues Copy()
        {
            return this;
        }
    }

    private int ReadInt(IndexInput @in, BytesRef field)
    {
        SimpleTextUtil.ReadLine(@in, scratch);
        return ParseInt(field);
    }

    private long ReadLong(IndexInput @in, BytesRef field)
    {
        SimpleTextUtil.ReadLine(@in, scratch);
        return ParseLong(field);
    }

    private string ReadString(IndexInput @in, BytesRef field)
    {
        SimpleTextUtil.ReadLine(@in, scratch);
        return StripPrefix(field);
    }

    private bool StartsWith(BytesRef prefix)
    {
        return StringHelper.StartsWith(scratch.Get(), prefix);
    }

    private int ParseInt(BytesRef prefix)
    {
        if (Asserts.Enabled && !StartsWith(prefix))
            throw new InvalidOperationException("StartsWith(prefix)");
        return int.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private long ParseLong(BytesRef prefix)
    {
        if (Asserts.Enabled && !StartsWith(prefix))
            throw new InvalidOperationException("StartsWith(prefix)");
        return long.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private string StripPrefix(BytesRef prefix)
    {
        int prefixLen = prefix.Length;
        return Encoding.UTF8.GetString(scratch.Bytes, prefixLen, scratch.Length - prefixLen);
    }
}
