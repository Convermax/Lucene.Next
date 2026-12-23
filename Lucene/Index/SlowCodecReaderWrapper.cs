using Lucene.Codecs;
using Lucene.Search;
using Lucene.Util;
using Lucene.Store;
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
public sealed class SlowCodecReaderWrapper
{
    /// <summary>
    /// No instantiation
    /// </summary>
    private SlowCodecReaderWrapper()
    {
    }

    /// <summary>
    /// Returns a {@code CodecReader} view of reader.
    /// 
    /// <p>If {@code reader} is already a {@code CodecReader}, it is returned directly. Otherwise, a
    /// (slow) view is returned.
    /// </summary>
    public static CodecReader Wrap(LeafReader reader)
    {
        if (reader is CodecReader cr)
        {
            return cr;
        }
        else
        {
            // simulate it slowly, over the leafReader api:
            reader.CheckIntegrity();
            return new AnonymousCodecReader(reader);
        }
    }

    private sealed class AnonymousCodecReader : CodecReader
    {
        public override TermVectorsReader GetTermVectorsReader()
        {
            reader.EnsureOpen();
            return ReaderToTermVectorsReader(reader);
        }

        public override StoredFieldsReader GetFieldsReader()
        {
            reader.EnsureOpen();
            return ReaderToStoredFieldsReader(reader);
        }

        public override NormsProducer GetNormsReader()
        {
            reader.EnsureOpen();
            return ReaderToNormsProducer(reader);
        }

        public override DocValuesProducer GetDocValuesReader()
        {
            reader.EnsureOpen();
            return ReaderToDocValuesProducer(reader);
        }

        public override KnnVectorsReader GetVectorReader()
        {
            reader.EnsureOpen();
            return ReaderToVectorReader(reader);
        }

        public override FieldsProducer GetPostingsReader()
        {
            reader.EnsureOpen();
            try
            {
                return ReaderToFieldsProducer(reader);
            }
            catch (System.IO.IOException bogus)
            {
                throw new InvalidOperationException(nameof(IOException), bogus);
            }
        }

        public override FieldInfos GetFieldInfos()
        {
            return reader.GetFieldInfos();
        }

        public override PointsReader GetPointsReader()
        {
            return PointValuesToReader(reader);
        }

        public override Bits GetLiveDocs()
        {
            return reader.GetLiveDocs();
        }

        public override int NumDocs()
        {
            return reader.NumDocs();
        }

        public override int MaxDoc()
        {
            return reader.MaxDoc();
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return reader.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return reader.GetReaderCacheHelper();
        }

        public override string ToString()
        {
            return "SlowCodecReaderWrapper(" + reader + ")";
        }

        public override LeafMetaData GetMetaData()
        {
            return reader.GetMetaData();
        }

        private readonly LeafReader reader;
        public AnonymousCodecReader(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private static PointsReader PointValuesToReader(LeafReader reader)
    {
        return new AnonymousPointsReader(reader);
    }

    private sealed class AnonymousPointsReader : PointsReader
    {
        public override PointValues GetValues(string field)
        {
            return reader.GetPointValues(field);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly LeafReader reader;
        public AnonymousPointsReader(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private static KnnVectorsReader ReaderToVectorReader(LeafReader reader)
    {
        return new AnonymousKnnVectorsReader(reader);
    }

    private sealed class AnonymousKnnVectorsReader : KnnVectorsReader
    {
        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return reader.GetFloatVectorValues(field);
        }

        public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
        {
            return reader.GetFloatVectorValues(field, access);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return reader.GetByteVectorValues(field);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            return reader.GetFloat16VectorValues(field);
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            reader.SearchNearestVectors(field, target, knnCollector, acceptDocs);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            SegmentReader segmentReader = SegmentReader(reader);
            var vectorsReader = segmentReader.GetVectorReader();
            vectorsReader = vectorsReader.UnwrapReaderForField(fieldInfo.name);
            return vectorsReader.GetOffHeapByteSize(fieldInfo);
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            SegmentReader segmentReader = UnwrapSegmentReader(reader);
            if (segmentReader != null)
            {
                var vectorsReader = segmentReader.GetVectorReader();
                vectorsReader = vectorsReader.UnwrapReaderForField(fieldInfo.name);
                return vectorsReader.GetVectorCount(fieldInfo);
            }

            return base.GetVectorCount(fieldInfo);
        }

        internal static SegmentReader SegmentReader(LeafReader reader)
        {
            SegmentReader segmentReader = UnwrapSegmentReader(reader);
            if (segmentReader == null)
            {
                throw new InvalidOperationException("unexpected reader [" + reader + "]");
            }

            return segmentReader;
        }

        internal static SegmentReader UnwrapSegmentReader(LeafReader reader)
        {
            if (reader is SegmentReader sr)
            {
                return sr;
            }
            else if (reader is FilterLeafReader fReader)
            {
                return UnwrapSegmentReader(FilterLeafReader.Unwrap(fReader));
            }
            else if (reader is FilterCodecReader codecfReader)
            {
                return UnwrapSegmentReader(FilterCodecReader.Unwrap(codecfReader));
            }

            return null;
        }

        public override void Dispose()
        {
        }

        private readonly LeafReader reader;
        public AnonymousKnnVectorsReader(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private static NormsProducer ReaderToNormsProducer(LeafReader reader)
    {
        return new AnonymousNormsProducer(reader);
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return reader.GetNormValues(field.name);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly LeafReader reader;
        public AnonymousNormsProducer(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private static DocValuesProducer ReaderToDocValuesProducer(LeafReader reader)
    {
        return new AnonymousDocValuesProducer(reader);
    }

    private sealed class AnonymousDocValuesProducer : DocValuesProducer
    {
        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            return reader.GetNumericDocValues(field.name);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            return reader.GetBinaryDocValues(field.name);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            return reader.GetSortedDocValues(field.name);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            return reader.GetSortedNumericDocValues(field.name);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            return reader.GetSortedSetDocValues(field.name);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            return reader.GetDocValuesSkipper(field.name);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly LeafReader reader;
        public AnonymousDocValuesProducer(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private static StoredFieldsReader ReaderToStoredFieldsReader(LeafReader reader)
    {
        StoredFields storedFields;
        try
        {
            storedFields = reader.StoredFields();
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }

        return new AnonymousStoredFieldsReader(storedFields, reader);
    }

    private sealed class AnonymousStoredFieldsReader : StoredFieldsReader
    {
        public override void Prefetch(int docID)
        {
            storedFields.Prefetch(docID);
        }

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            storedFields.Document(docID, visitor);
        }

        public override StoredFieldsReader Clone()
        {
            return ReaderToStoredFieldsReader(reader);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly StoredFields storedFields;
        private readonly LeafReader reader;
        public AnonymousStoredFieldsReader(StoredFields storedFields, LeafReader reader)
        {
            this.storedFields = storedFields;
            this.reader = reader;
        }
    }

    private static TermVectorsReader ReaderToTermVectorsReader(LeafReader reader)
    {
        TermVectors termVectors;
        try
        {
            termVectors = reader.TermVectors();
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException),e);
        }

        return new AnonymousTermVectorsReader(termVectors, reader);
    }

    private sealed class AnonymousTermVectorsReader : TermVectorsReader
    {
        public override void Prefetch(int docID)
        {
            termVectors.Prefetch(docID);
        }

        public override Fields Get(int docID)
        {
            return termVectors[docID];
        }

        public override TermVectorsReader Clone()
        {
            return ReaderToTermVectorsReader(reader);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly TermVectors termVectors;
        private readonly LeafReader reader;
        public AnonymousTermVectorsReader(TermVectors termVectors, LeafReader reader)
        {
            this.termVectors = termVectors;
            this.reader = reader;
        }
    }

    private static FieldsProducer ReaderToFieldsProducer(LeafReader reader)
    {
        List<string> indexedFields = new List<string>();
        foreach (FieldInfo fieldInfo in reader.GetFieldInfos())
        {
            if (fieldInfo.GetIndexOptions() != IndexOptions.NONE)
            {
                indexedFields.Add(fieldInfo.name);
            }
        }

        Collections.Sort(indexedFields);
        return new AnonymousFieldsProducer(indexedFields, reader);
    }

    private sealed class AnonymousFieldsProducer : FieldsProducer
    {
        public override IEnumerator<string> GetEnumerator()
        {
            return indexedFields.GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            return reader.Terms(field);
        }

        public override int Size()
        {
            return indexedFields.Count;
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private readonly List<string> indexedFields;
        private readonly LeafReader reader;
        public AnonymousFieldsProducer(List<string> indexedFields, LeafReader reader)
        {
            this.indexedFields = indexedFields;
            this.reader = reader;
        }
    }
}