using static Org.Apache.Lucene.Codecs.Simpletext.SimpleTextKnnVectorsWriter;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class SimpleTextKnnVectorsReader : KnnVectorsReader
{
    private static readonly BytesRef EMPTY = new BytesRef("");
    private readonly SegmentReadState readState;
    private readonly IndexInput dataIn;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private readonly Dictionary<string, FieldEntry> fieldEntries = new Dictionary();
    internal SimpleTextKnnVectorsReader(SegmentReadState readState)
    {
        this.readState = readState;
        string metaFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextKnnVectorsFormat.META_EXTENSION);
        string vectorFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, SimpleTextKnnVectorsFormat.VECTOR_EXTENSION);
        bool success = false;
        try
        {
            using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = readState.directory.OpenChecksumInput(metaFileName))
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

                    fieldEntries.Put(fieldName, new FieldEntry(dimension, vectorDataOffset, vectorDataLength, docIds, readState.fieldInfos.FieldInfo(fieldName).GetVectorSimilarityFunction()));
                    fieldNumber = ReadInt(@in, FIELD_NUMBER);
                }

                SimpleTextUtil.CheckFooter(@in);
                dataIn = readState.directory.OpenInput(vectorFileName, IOContext.DEFAULT);
                success = true;
            }
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        if (info == null)
        {
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.GetVectorDimension();
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[field];
        if (fieldEntry == null)
        {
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
            // needed to pass TestSimpleTextKnnVectorsFormat#testDeleteAllVectorDocs
            return null;
        }

        int dimension = info.GetVectorDimension();
        if (dimension == 0)
        {
            throw new InvalidOperationException("KNN vectors readers should not be called on fields that don't enable KNN vectors");
        }

        FieldEntry fieldEntry = fieldEntries[field];
        if (fieldEntry == null)
        {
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

    public override void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        FloatVectorValues values = GetFloatVectorValues(field);
        if (target.Length != values.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension());
        }

        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.GetVectorSimilarityFunction();
        int doc;
        while ((doc = values.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (acceptDocs != null && acceptDocs[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated())
            {
                break;
            }

            float[] vector = values.VectorValue();
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
    {
        ByteVectorValues values = GetByteVectorValues(field);
        if (target.Length != values.Dimension())
        {
            throw new ArgumentException("vector query dimension: " + target.Length + " differs from field dimension: " + values.Dimension());
        }

        FieldInfo info = readState.fieldInfos.FieldInfo(field);
        VectorSimilarityFunction vectorSimilarity = info.GetVectorSimilarityFunction();
        int doc;
        while ((doc = values.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            if (acceptDocs != null && acceptDocs[doc] == false)
            {
                continue;
            }

            if (knnCollector.EarlyTerminated())
            {
                break;
            }

            byte[] vector = values.VectorValue();
            float score = vectorSimilarity.Compare(vector, target);
            knnCollector.Collect(doc, score);
            knnCollector.IncVisitedCount(1);
        }
    }

    public override void CheckIntegrity()
    {
        IndexInput clone = dataIn.Clone();
        clone.Seek(0);
        // in SimpleTextUtil.CHECKSUM):
        long footerStartPos = dataIn.Length() - (SimpleTextUtil.CHECKSUM.length + 21);
        Org.Apache.Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(clone);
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
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("SimpleText failure: footer does not start at expected position current=" + input.GetFilePointer() + " vs expected=" + footerStartPos, input);
                }

                SimpleTextUtil.CheckFooter(input);
                break;
            }
        }
    }

    public virtual void Dispose()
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
            values = new float[entry.Count()][entry.dimension];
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
            return entry.Count();
        }

        public override float[] VectorValue()
        {
            return values[curOrd];
        }

        public override int DocID()
        {
            if (curOrd == -1)
            {
                return -1;
            }
            else if (curOrd >= entry.Count())
            {
                // this is needed for TestSimpleTextKnnVectorsFormat.testAdvance test case
                return NO_MORE_DOCS;
            }

            return entry.ordToDoc[curOrd];
        }

        public override int NextDoc()
        {
            if (++curOrd < entry.Count())
            {
                return DocID();
            }

            return NO_MORE_DOCS;
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override VectorScorer Scorer(float[] target)
        {
            if (Size() == 0)
            {
                return null;
            }

            SimpleTextFloatVectorValues simpleTextFloatVectorValues = new SimpleTextFloatVectorValues(this);
            return new AnonymousVectorScorer(this, simpleTextFloatVectorValues, target);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                return this.pclass.entry.SimilarityFunction().Compare(simpleTextFloatVectorValues.VectorValue(), target);
            }

            public DocIdSetIterator GetEnumerator()
            {
                return simpleTextFloatVectorValues;
            }

            private readonly SimpleTextFloatVectorValues pclass;
            private readonly SimpleTextFloatVectorValues simpleTextFloatVectorValues;
            private readonly float[] target;
            public AnonymousVectorScorer(SimpleTextFloatVectorValues pclass, SimpleTextFloatVectorValues simpleTextFloatVectorValues, float[] target)
            {
                this.pclass = pclass;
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
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = Float.ParseFloat(floatStrings[i]);
            }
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
            values = new byte[entry.Count()][entry.dimension];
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
            return entry.Count();
        }

        public override byte[] VectorValue()
        {
            binaryValue.bytes = values[curOrd];
            return binaryValue.bytes;
        }

        public override int DocID()
        {
            if (curOrd == -1)
            {
                return -1;
            }
            else if (curOrd >= entry.Count())
            {
                // this is needed for TestSimpleTextKnnVectorsFormat.testAdvance test case
                return NO_MORE_DOCS;
            }

            return entry.ordToDoc[curOrd];
        }

        public override int NextDoc()
        {
            if (++curOrd < entry.Count())
            {
                return DocID();
            }

            return NO_MORE_DOCS;
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override VectorScorer Scorer(byte[] target)
        {
            if (Size() == 0)
            {
                return null;
            }

            SimpleTextByteVectorValues simpleTextByteVectorValues = new SimpleTextByteVectorValues(this);
            return new AnonymousVectorScorer1(this, simpleTextByteVectorValues, target);
        }

        private sealed class AnonymousVectorScorer1 : VectorScorer
        {
            public float Score()
            {
                return this.pclass.entry.SimilarityFunction().Compare(simpleTextByteVectorValues.VectorValue(), target);
            }

            public DocIdSetIterator GetEnumerator()
            {
                return simpleTextByteVectorValues;
            }

            private readonly SimpleTextByteVectorValues pclass;
            private readonly SimpleTextByteVectorValues simpleTextByteVectorValues;
            private readonly byte[] target;
            public AnonymousVectorScorer1(SimpleTextByteVectorValues pclass, SimpleTextByteVectorValues simpleTextByteVectorValues, byte[] target)
            {
                this.pclass = pclass;
                this.simpleTextByteVectorValues = simpleTextByteVectorValues;
                this.target = target;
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
            for (int i = 0; i < floatStrings.Length; i++)
            {
                value[i] = (byte)(Float.ParseFloat(floatStrings[i]));
            }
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
        return int.Parse(StripPrefix(prefix));
    }

    private long ParseLong(BytesRef prefix)
    {
        return long.Parse(StripPrefix(prefix));
    }

    private string StripPrefix(BytesRef prefix)
    {
        int prefixLen = prefix.length;
        return new string (scratch.Bytes(), prefixLen, scratch.Length() - prefixLen, StandardCharsets.UTF_8);
    }
}
