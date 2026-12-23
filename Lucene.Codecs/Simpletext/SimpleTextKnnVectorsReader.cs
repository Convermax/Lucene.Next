using static Lucene.Codecs.Simpletext.SimpleTextKnnVectorsWriter;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Internal.Hppc;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
public class SimpleTextKnnVectorsReader : KnnVectorsReader
{
    private static readonly BytesRef EMPTY = new BytesRef("");
    private readonly SegmentReadState readState;
    private readonly IndexInput dataIn;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private readonly IntObjectHashMap<FieldEntry> fieldEntries = new IntObjectHashMap<FieldEntry>();
    internal SimpleTextKnnVectorsReader(SegmentReadState readState)
    {
        this.readState = readState;
        string metaFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextKnnVectorsFormat.META_EXTENSION);
        string vectorFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextKnnVectorsFormat.VECTOR_EXTENSION);
        try
        {
            using (Lucene.Store.ChecksumIndexInput @in = readState.directory.OpenChecksumInput(metaFileName))
            {
                int fieldNumber = ReadInt(@in, FIELD_NUMBER);
                while (fieldNumber != -1)
                {
                    string fieldName = ReadString(@in, FIELD_NAME);
                    long vectorDataOffset = ReadLong(@in, VECTOR_DATA_OFFSET);
                    long vectorDataLength = ReadLong(@in, VECTOR_DATA_LENGTH);
                    int dimension = ReadInt(@in, VECTOR_DIMENSION);
                    int size = ReadInt(@in, SIZE);
                    int[] docIds = new int[size];
                    for (int i = 0; i < size; i++)
                    {
                        docIds[i] = ReadInt(@in, EMPTY);
                    }

                    if (Asserts.Enabled && !(fieldEntries.ContainsKey(fieldNumber) == false))
                        throw new InvalidOperationException("fieldEntries.ContainsKey(fieldNumber)==false");
                    fieldEntries.Put(fieldNumber, new FieldEntry(dimension, vectorDataOffset, vectorDataLength, docIds, readState.fieldInfos.FieldInfo(fieldName).GetVectorSimilarityFunction()));
                    fieldNumber = ReadInt(@in, FIELD_NUMBER);
                }

                SimpleTextUtil.CheckFooter(@in);
                dataIn = readState.directory.OpenInput(vectorFileName, IOContext.DEFAULT);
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
        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        if (info == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.GetVectorDimension();
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[info.number];
        if (fieldEntry == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength);
        return new SimpleTextFloatVectorValues(fieldEntry, bytesSlice);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        if (info == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.GetVectorDimension();
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[info.number];
        if (fieldEntry == null)
        {
            // mirror the handling in Lucene90VectorReader#getVectorValues
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength);
        return new SimpleTextByteVectorValues(fieldEntry, bytesSlice);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        if (info == null)
        {
            return null;
        }

        int dimension = info.GetVectorDimension();
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries.Get(info.number);
        if (fieldEntry == null)
        {
            return null;
        }

        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + field + "\"; " + dimension + " != " + fieldEntry.dimension);
        }

        IndexInput bytesSlice = dataIn.Slice("vector-data", fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength);
        return new SimpleTextFloat16VectorValues(fieldEntry, bytesSlice);
    }

    public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        FloatVectorValues values = GetFloatVectorValues(field);
        if (target.Length != values.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension());
        }

        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.GetVectorSimilarityFunction();
        for (int ord = 0; ord < values.Size(); ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.Bits() != null && acceptDocs.Bits()[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated())
            {
                break;
            }

            float[] vector = values.VectorValue(ord);
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        ByteVectorValues values = GetByteVectorValues(field);
        if (target.Length != values.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension());
        }

        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.GetVectorSimilarityFunction();
        for (int ord = 0; ord < values.Size(); ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.Bits() != null && acceptDocs.Bits()[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated())
            {
                break;
            }

            byte[] vector = values.VectorValue(ord);
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        Float16VectorValues values = GetFloat16VectorValues(field);
        if (target.Length != values.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension());
        }

        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.GetVectorSimilarityFunction();
        for (int ord = 0; ord < values.Size(); ord++)
        {
            int doc = values.OrdToDoc(ord);
            if (acceptDocs.Bits() != null && acceptDocs.Bits().Get(doc) == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated())
            {
                break;
            }

            short[] vector = values.VectorValue(ord);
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
        long footerStartPos = dataIn.Length() - (SimpleTextUtil.CHECKSUM.length + 21);
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(clone);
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
            if (input.GetFilePointer() >= footerStartPos)
            {
                // Make sure we landed at precisely the right location:
                if (input.GetFilePointer() != footerStartPos)
                {
                    throw new Lucene.Index.CorruptIndexException("SimpleText failure: footer does not start at expected position current=" + input.GetFilePointer() + " vs expected=" + footerStartPos, input);
                }

                SimpleTextUtil.CheckFooter(input);
                break;
            }
        }
    }

    public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
    {
        Objects.RequireNonNull(fieldInfo);
        FieldEntry fieldEntry = fieldEntries[fieldInfo.number];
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
        FieldEntry fieldEntry = fieldEntries.Get(fieldInfo.number);
        if (fieldEntry == null)
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" not found");
        }

        return fieldEntry.Size();
    }

    public override void Dispose()
    {
        dataIn.Dispose();
    }

    private record FieldEntry(int dimension, long vectorDataOffset, long vectorDataLength, int[] ordToDoc, VectorSimilarityFunction similarityFunction)
    {
        internal virtual int Size()
        {
            return ordToDoc.Length;
        }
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
            values = new float[entry.Size()][];
            for(var i = 0; i < values.Length; i++)
            {
                values[i] = new float[entry.dimension];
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

        public override int Dimension()
        {
            return entry.dimension;
        }

        public override int Size()
        {
            return entry.Size();
        }

        public override float[] VectorValue(int ord)
        {
            return values[ord];
        }

        public override int OrdToDoc(int ord)
        {
            return entry.ordToDoc[ord];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateSparseIterator();
        }

        public override VectorScorer Scorer(float[] target)
        {
            if (Size() == 0)
            {
                return null;
            }

            SimpleTextFloatVectorValues simpleTextFloatVectorValues = new SimpleTextFloatVectorValues(this);
            DocIndexIterator iterator = simpleTextFloatVectorValues.GetEnumerator();
            return new AnonymousVectorScorer(this, iterator, simpleTextFloatVectorValues, target);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                int ord = iterator.Index();
                return this.pclass.entry.similarityFunction.Compare(simpleTextFloatVectorValues.VectorValue(ord), target);
            }

            public DocIdSetIterator GetEnumerator()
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
            string s = new BytesRef(scratch.Bytes(), 1, scratch.Length() - 2).Utf8ToString();
            string[] floatStrings = s.Split(",");
            if (Asserts.Enabled && !(floatStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " floats");
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = float.Parse(floatStrings[i], System.Globalization.CultureInfo.InvariantCulture);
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
            values = new short[entry.Size()][];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new short[entry.dimension];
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

        public override int Dimension()
        {
            return entry.dimension;
        }

        public override int Size()
        {
            return entry.Size();
        }

        public override short[] VectorValue(int ord)
        {
            return values[ord];
        }

        public override int OrdToDoc(int ord)
        {
            return entry.ordToDoc[ord];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateSparseIterator();
        }

        public override VectorScorer Scorer(short[] target)
        {
            if (Size() == 0)
            {
                return null;
            }

            SimpleTextFloat16VectorValues simpleTextFloat16VectorValues = new SimpleTextFloat16VectorValues(this);
            DocIndexIterator iterator = simpleTextFloat16VectorValues.GetEnumerator();
            return new AnonymousVectorScorer1(this, iterator, simpleTextFloat16VectorValues, target);
        }

        private sealed class AnonymousVectorScorer1(SimpleTextFloat16VectorValues pclass, DocIndexIterator iterator, SimpleTextFloat16VectorValues simpleTextFloat16VectorValues, short[] target) : VectorScorer
        {
            public float Score()
            {
                int ord = iterator.Index();
                return pclass.entry.similarityFunction.Compare(simpleTextFloat16VectorValues.VectorValue(ord), target);
            }

            public DocIdSetIterator GetEnumerator()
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
            string s = new BytesRef(scratch.Bytes(), 1, scratch.Length() - 2).Utf8ToString();
            string[] shortStrings = s.Split(",");
            if (Asserts.Enabled && !(shortStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " shorts");
            for (int i = 0; i < shortStrings.Length; i++)
            {
                value[i] = short.Parse(shortStrings[i].Trim(), System.Globalization.CultureInfo.InvariantCulture);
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
            values = new byte[entry.Size()][];
            for (var i = 0; i < values.Length; i++)
            {
                values[i] = new byte[entry.dimension];
            }
            binaryValue = new BytesRef(entry.dimension);
            binaryValue.length = binaryValue.bytes.Length;
            curOrd = -1;
            ReadAllVectors();
        }

        private SimpleTextByteVectorValues(SimpleTextByteVectorValues other)
        {
            this.entry = other.entry;
            this.@in = other.@in.Clone();
            this.values = other.values;
            this.binaryValue = new BytesRef(entry.dimension);
            this.binaryValue.length = binaryValue.bytes.Length;
            this.curOrd = other.curOrd;
        }

        public override int Dimension()
        {
            return entry.dimension;
        }

        public override int Size()
        {
            return entry.Size();
        }

        public override byte[] VectorValue(int ord)
        {
            binaryValue.bytes = values[ord];
            return binaryValue.bytes;
        }

        public override int OrdToDoc(int ord)
        {
            return entry.ordToDoc[ord];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateSparseIterator();
        }

        public override VectorScorer Scorer(byte[] target)
        {
            if (Size() == 0)
            {
                return null;
            }

            SimpleTextByteVectorValues simpleTextByteVectorValues = new SimpleTextByteVectorValues(this);
            return new AnonymousVectorScorer2(this, simpleTextByteVectorValues, target);
        }

        private sealed class AnonymousVectorScorer2 : VectorScorer
        {
            internal DocIndexIterator it;
            public float Score()
            {
                int ord = it.Index();
                return this.pclass.entry.similarityFunction.Compare(simpleTextByteVectorValues.VectorValue(ord), target);
            }

            public DocIdSetIterator GetEnumerator()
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
                it = simpleTextByteVectorValues.GetEnumerator();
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
            string s = new BytesRef(scratch.Bytes(), 1, scratch.Length() - 2).Utf8ToString();
            string[] floatStrings = s.Split(",");
            if (Asserts.Enabled && !(floatStrings.Length == value.Length))
                throw new InvalidOperationException(" read " + s + " when expecting " + value.Length + " floats");
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = (byte)(int)(float.Parse(floatStrings[i], System.Globalization.CultureInfo.InvariantCulture));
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
        if (Asserts.Enabled && !(StartsWith(prefix)))
            throw new InvalidOperationException("StartsWith(prefix)");
        return int.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private long ParseLong(BytesRef prefix)
    {
        if (Asserts.Enabled && !(StartsWith(prefix)))
            throw new InvalidOperationException("StartsWith(prefix)");
        return long.Parse(StripPrefix(prefix), CultureInfo.InvariantCulture);
    }

    private string StripPrefix(BytesRef prefix)
    {
        int prefixLen = prefix.length;
        return Encoding.UTF8.GetString(scratch.Bytes(), prefixLen, scratch.Length() - prefixLen);
    }
}
