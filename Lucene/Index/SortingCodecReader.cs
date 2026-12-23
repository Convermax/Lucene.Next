using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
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

namespace Lucene.Index;
public sealed class SortingCodecReader : FilterCodecReader
{
    private record SortingBits(Bits @in, Lucene.Index.Sorter.DocMap docMap) : Bits
    {
        public virtual bool Get(int index)
        {
            return @in[docMap.NewToOld(index)];
        }

        public virtual int Length()
        {
            return @in.Length();
        }
    }

    private class SortingPointValues : PointValues
    {
        private readonly PointValues @in;
        private readonly Lucene.Index.Sorter.DocMap docMap;
        internal SortingPointValues(PointValues @in, Lucene.Index.Sorter.DocMap docMap)
        {
            this.@in = Objects.RequireNonNull(@in);
            this.docMap = docMap;
        }

        public override Lucene.Index.PointValues.PointTree GetPointTree()
        {
            return new SortingPointTree(@in.GetPointTree(), docMap);
        }

        public override byte[] GetMinPackedValue()
        {
            return @in.GetMinPackedValue();
        }

        public override byte[] GetMaxPackedValue()
        {
            return @in.GetMaxPackedValue();
        }

        public override int GetNumDimensions()
        {
            return @in.GetNumDimensions();
        }

        public override int GetNumIndexDimensions()
        {
            return @in.GetNumIndexDimensions();
        }

        public override int GetBytesPerDimension()
        {
            return @in.GetBytesPerDimension();
        }

        public override long Size()
        {
            return @in.Size();
        }

        public override int GetDocCount()
        {
            return @in.GetDocCount();
        }
    }

    private class SortingPointTree : PointValues.PointTree
    {
        private readonly PointValues.PointTree indexTree;
        private readonly Lucene.Index.Sorter.DocMap docMap;
        private readonly SortingIntersectVisitor sortingIntersectVisitor;
        internal SortingPointTree(PointValues.PointTree indexTree, Lucene.Index.Sorter.DocMap docMap)
        {
            this.indexTree = indexTree;
            this.docMap = docMap;
            this.sortingIntersectVisitor = new SortingIntersectVisitor(docMap);
        }

        public virtual PointValues.PointTree Clone()
        {
            return new SortingPointTree(indexTree.Clone(), docMap);
        }

        public virtual bool MoveToChild()
        {
            return indexTree.MoveToChild();
        }

        public virtual bool MoveToSibling()
        {
            return indexTree.MoveToSibling();
        }

        public virtual bool MoveToParent()
        {
            return indexTree.MoveToParent();
        }

        public virtual byte[] GetMinPackedValue()
        {
            return indexTree.GetMinPackedValue();
        }

        public virtual byte[] GetMaxPackedValue()
        {
            return indexTree.GetMaxPackedValue();
        }

        public virtual long Size()
        {
            return indexTree.Size();
        }

        public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
            sortingIntersectVisitor.SetIntersectVisitor(visitor);
            indexTree.VisitDocIDs(sortingIntersectVisitor);
        }

        public virtual void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            sortingIntersectVisitor.SetIntersectVisitor(visitor);
            indexTree.VisitDocValues(sortingIntersectVisitor);
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private class SortingIntersectVisitor : PointValues.IntersectVisitor
    {
        private readonly Lucene.Index.Sorter.DocMap docMap;
        private PointValues.IntersectVisitor visitor;
        internal SortingIntersectVisitor(Lucene.Index.Sorter.DocMap docMap)
        {
            this.docMap = docMap;
        }

        internal void SetIntersectVisitor(PointValues.IntersectVisitor visitor)
        {
            this.visitor = visitor;
        }

        public override void Visit(int docID)
        {
            visitor.Visit(docMap.OldToNew(docID));
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            visitor.Visit(docMap.OldToNew(docID), packedValue);
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return visitor.Compare(minPackedValue, maxPackedValue);
        }

        public override void Grow(int count)
        {
            visitor.Grow(count);
        }
    }

    /// <summary>
    /// Factory for SortingValuesIterator. This enables us to create new iterators as needed without
    /// recomputing the sorting mappings.
    /// </summary>
    public class SortingIteratorSupplier/* : Func<SortingValuesIterator>*/
    {
        private readonly FixedBitSet docBits;
        private readonly int[] docToOrd;
        private readonly int size;
        internal SortingIteratorSupplier(FixedBitSet docBits, int[] docToOrd, int size)
        {
            this.docBits = docBits;
            this.docToOrd = docToOrd;
            this.size = size;
        }

        public virtual SortingValuesIterator Get()
        {
            return new SortingValuesIterator(docBits, docToOrd, size);
        }

        public virtual int Size()
        {
            return size;
        }
    }

    /// <summary>
    /// Creates a factory for SortingValuesIterator. Does the work of computing the (new docId to old
    /// ordinal) mapping, and caches the result, enabling it to create new iterators cheaply.
    /// </summary>
    /// <param name = "values">the values over which to iterate</param>
    /// <param name = "docMap">the mapping from "old" docIds to "new" (sorted) docIds.</param>
    public static SortingIteratorSupplier IteratorSupplier(KnnVectorValues values, Lucene.Index.Sorter.DocMap docMap)
    {
        int[] docToOrd = new int[docMap.Size()];
        FixedBitSet docBits = new FixedBitSet(docMap.Size());
        int count = 0;
        // Note: docToOrd will contain zero for docids that have no vector. This is OK though
        // because the iterator cannot be positioned on such docs
        KnnVectorValues.DocIndexIterator iter = values.GetEnumerator();
        for (int doc = iter.NextDoc(); doc != NO_MORE_DOCS; doc = iter.NextDoc())
        {
            int newDocId = docMap.OldToNew(doc);
            if (newDocId != -1)
            {
                docToOrd[newDocId] = iter.Index();
                docBits.Set(newDocId);
                ++count;
            }
        }

        return new SortingIteratorSupplier(docBits, docToOrd, count);
    }

    /// <summary>
    /// Iterator over KnnVectorValues accepting a mapping to differently-sorted docs. Consequently
    /// index() may skip around, not increasing monotonically as iteration proceeds.
    /// </summary>
    public class SortingValuesIterator : KnnVectorValues.DocIndexIterator
    {
        private readonly FixedBitSet docBits;
        private readonly DocIdSetIterator docsWithValues;
        private readonly int[] docToOrd;
        internal int doc = -1;
        internal SortingValuesIterator(FixedBitSet docBits, int[] docToOrd, int size)
        {
            this.docBits = docBits;
            this.docToOrd = docToOrd;
            docsWithValues = new BitSetIterator(docBits, size);
        }

        public override int DocID()
        {
            return doc;
        }

        public override int Index()
        {
            if (Asserts.Enabled && !(docBits[doc]))
                throw new InvalidOperationException("docBits[doc]");
            return docToOrd[doc];
        }

        public override int NextDoc()
        {
            if (doc != NO_MORE_DOCS)
            {
                doc = docsWithValues.NextDoc();
            }

            return doc;
        }

        public override long Cost()
        {
            return docBits.Cardinality();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Sorting FloatVectorValues that maps ordinals using the provided sortMap
    /// </summary>
    private class SortingFloatVectorValues : FloatVectorValues
    {
        internal readonly FloatVectorValues @delegate;
        internal readonly SortingIteratorSupplier iteratorSupplier;
        internal SortingFloatVectorValues(FloatVectorValues @delegate, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate;
            if (Asserts.Enabled && !(@delegate != null))
                throw new InvalidOperationException("@delegate!=null");
            // SortingValuesIterator consumes the iterator and records the docs and ord mapping
            iteratorSupplier = IteratorSupplier(@delegate, sortMap);
        }

        internal SortingFloatVectorValues(FloatVectorValues @delegate, SortingIteratorSupplier iteratorSupplier)
        {
            this.@delegate = @delegate;
            this.iteratorSupplier = iteratorSupplier;
        }

        public override float[] VectorValue(int ord)
        {
            // ords are interpreted in the delegate's ord-space.
            return @delegate.VectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            // ords are interpreted in the delegate's ord-space, as in vectorValue().
            return @delegate.Prefetch(ord, count);
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return iteratorSupplier.Size();
        }

        public override FloatVectorValues Copy()
        {
            // the mapping is immutable, so the copy shares it
            return new SortingFloatVectorValues(@delegate.Copy(), iteratorSupplier);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier.Get();
        }
    }

    private class SortingByteVectorValues : ByteVectorValues
    {
        internal readonly ByteVectorValues @delegate;
        internal readonly SortingIteratorSupplier iteratorSupplier;
        internal SortingByteVectorValues(ByteVectorValues @delegate, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate;
            // SortingValuesIterator consumes the iterator and records the docs and ord mapping
            iteratorSupplier = IteratorSupplier(@delegate, sortMap);
        }

        internal SortingByteVectorValues(ByteVectorValues @delegate, SortingIteratorSupplier iteratorSupplier)
        {
            this.@delegate = @delegate;
            this.iteratorSupplier = iteratorSupplier;
        }

        public override byte[] VectorValue(int ord)
        {
            return @delegate.VectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            // ords are interpreted in the delegate's ord-space, as in vectorValue().
            return @delegate.Prefetch(ord, count);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier.Get();
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return iteratorSupplier.Size();
        }

        public override ByteVectorValues Copy()
        {
            // the mapping is immutable, so the copy shares it
            return new SortingByteVectorValues(@delegate.Copy(), iteratorSupplier);
        }
    }

    private class SortingFloat16VectorValues : Float16VectorValues
    {
        internal readonly Float16VectorValues @delegate;
        internal readonly SortingIteratorSupplier iteratorSupplier;

        internal SortingFloat16VectorValues(Float16VectorValues @delegate, Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate;
            // SortingValuesIterator consumes the iterator and records the docs and ord mapping
            iteratorSupplier = IteratorSupplier(@delegate, sortMap);
        }

        internal SortingFloat16VectorValues(Float16VectorValues @delegate, SortingIteratorSupplier iteratorSupplier)
        {
            this.@delegate = @delegate;
            this.iteratorSupplier = iteratorSupplier;
        }

        public override short[] VectorValue(int ord)
        {
            return @delegate.VectorValue(ord);
        }

        public override bool Prefetch(int ord, int count)
        {
            // ords are interpreted in the delegate's ord-space, as in vectorValue().
            return @delegate.Prefetch(ord, count);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier.Get();
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return iteratorSupplier.Size();
        }

        public override Float16VectorValues Copy()
        {
            // the mapping is immutable, so the copy shares it
            return new SortingFloat16VectorValues(@delegate.Copy(), iteratorSupplier);
        }
    }

    /// <summary>
    /// Return a sorted view of <code>reader</code> according to the order defined by <code>sort</code>
    /// . If the reader is already sorted, this method might return the reader as-is.
    /// </summary>
    public static CodecReader Wrap(CodecReader reader, Sort sort)
    {
        return Wrap(reader, new Lucene.Index.Sorter(sort).Sort(reader), sort);
    }

    /// <summary>
    /// Expert: same as {@link #wrap(lucene.index.CodecReader, Sort)} but operates directly
    /// on a {@link Sorter.DocMap}.
    /// </summary>
    public static CodecReader Wrap(CodecReader reader, Lucene.Index.Sorter.DocMap docMap, Sort sort)
    {
        LeafMetaData metaData = reader.GetMetaData();
        LeafMetaData newMetaData = new LeafMetaData(metaData.createdVersionMajor, metaData.minVersion, sort, metaData.hasBlocks);
        if (docMap == null)
        {
            // the reader is already sorted
            return new AnonymousFilterCodecReader(reader, newMetaData);
        }

        if (reader.MaxDoc() != docMap.Size())
        {
            throw new ArgumentException("reader.maxDoc() should be equal to docMap.size(), got " + reader.MaxDoc() + " != " + docMap.Size());
        }

        if (Asserts.Enabled && !(Sorter.IsConsistent(docMap)))
            throw new InvalidOperationException("Sorter.IsConsistent(docMap)");
        return new SortingCodecReader(reader, docMap, newMetaData);
    }

    private sealed class AnonymousFilterCodecReader : FilterCodecReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

        public override LeafMetaData GetMetaData()
        {
            return newMetaData;
        }

        public override string ToString()
        {
            return "SortingCodecReader(" + @in + ")";
        }

        private readonly Lucene.Index.CodecReader reader;
        private readonly LeafMetaData newMetaData;
        public AnonymousFilterCodecReader(Lucene.Index.CodecReader reader, LeafMetaData newMetaData) : base(reader)
        {
            this.reader = reader;
            this.newMetaData = newMetaData;
        }
    }

    // pkg-protected to avoid synthetic accessor methods
    internal readonly Lucene.Index.Sorter.DocMap docMap;
    internal readonly LeafMetaData metaData;
    private SortingCodecReader(CodecReader @in, Lucene.Index.Sorter.DocMap docMap, LeafMetaData metaData) : base(@in)
    {
        this.docMap = docMap;
        this.metaData = metaData;
    }

    public override FieldsProducer GetPostingsReader()
    {
        FieldsProducer postingsReader = @in.GetPostingsReader();
        if (postingsReader == null)
        {
            return null;
        }

        return new AnonymousFieldsProducer(this, postingsReader);
    }

    private sealed class AnonymousFieldsProducer : FieldsProducer
    {
        public override void Dispose()
        {
            postingsReader.Dispose();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            postingsReader.CheckIntegrity(merge);
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return postingsReader.GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            Terms terms = postingsReader.Terms(field);
            return terms == null ? null : new FreqProxTermsWriter.SortingTerms(terms, this.pclass.@in.GetFieldInfos().FieldInfo(field).GetIndexOptions(), this.pclass.docMap);
        }

        public override int Size()
        {
            return postingsReader.Count();
        }

        private readonly SortingCodecReader pclass;
        private readonly FieldsProducer postingsReader;
        public AnonymousFieldsProducer(SortingCodecReader pclass, FieldsProducer postingsReader)
        {
            this.pclass = pclass;
            this.postingsReader = postingsReader;
        }
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        StoredFieldsReader @delegate = @in.GetFieldsReader();
        if (@delegate == null)
        {
            return null;
        }

        return NewStoredFieldsReader(@delegate);
    }

    private StoredFieldsReader NewStoredFieldsReader(StoredFieldsReader @delegate)
    {
        return new AnonymousStoredFieldsReader(this, @delegate);
    }

    private sealed class AnonymousStoredFieldsReader : StoredFieldsReader
    {
        public override void Prefetch(int docID)
        {
            @delegate.Prefetch(this.pclass.docMap.NewToOld(docID));
        }

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            @delegate.Document(this.pclass.docMap.NewToOld(docID), visitor);
        }

        public override StoredFieldsReader Clone()
        {
            return this.pclass.NewStoredFieldsReader(@delegate.Clone());
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        private readonly SortingCodecReader pclass;
        private readonly StoredFieldsReader @delegate;
        public AnonymousStoredFieldsReader(SortingCodecReader pclass, StoredFieldsReader @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    public override Bits GetLiveDocs()
    {
        Bits inLiveDocs = @in.GetLiveDocs();
        if (inLiveDocs == null)
        {
            return null;
        }
        else
        {
            return new SortingBits(inLiveDocs, docMap);
        }
    }

    public override PointsReader GetPointsReader()
    {
        PointsReader @delegate = @in.GetPointsReader();
        if (@delegate == null)
        {
            return null;
        }

        return new AnonymousPointsReader(this, @delegate);
    }

    private sealed class AnonymousPointsReader : PointsReader
    {
        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override PointValues GetValues(string field)
        {
            PointValues values = @delegate.GetValues(field);
            if (values == null)
            {
                return null;
            }

            return new SortingPointValues(values, this.pclass.docMap);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        private readonly SortingCodecReader pclass;
        private readonly PointsReader @delegate;
        public AnonymousPointsReader(SortingCodecReader pclass, PointsReader @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    public override KnnVectorsReader GetVectorReader()
    {
        KnnVectorsReader @delegate = @in.GetVectorReader();
        if (@delegate == null)
        {
            return null;
        }

        return new AnonymousKnnVectorsReader(this, @delegate);
    }

    private sealed class AnonymousKnnVectorsReader : KnnVectorsReader
    {
        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return new SortingFloatVectorValues(@delegate.GetFloatVectorValues(field), this.pclass.docMap);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return new SortingByteVectorValues(@delegate.GetByteVectorValues(field), this.pclass.docMap);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            return new SortingFloat16VectorValues(@delegate.GetFloat16VectorValues(field), pclass.docMap);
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

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            return @delegate.GetOffHeapByteSize(fieldInfo);
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            return @delegate.GetVectorCount(fieldInfo);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        private readonly SortingCodecReader pclass;
        private readonly KnnVectorsReader @delegate;
        public AnonymousKnnVectorsReader(SortingCodecReader pclass, KnnVectorsReader @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    public override NormsProducer GetNormsReader()
    {
        NormsProducer @delegate = @in.GetNormsReader();
        if (@delegate == null)
        {
            return null;
        }

        return new AnonymousNormsProducer(this, @delegate);
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return new NumericDocValuesWriter.SortingNumericDocValues(this.pclass.GetOrCreateNorms(field.name, (() => this.pclass.GetNumericDocValues(@delegate.GetNorms(field)))));
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        private readonly NormsProducer @delegate;
        private readonly SortingCodecReader pclass;
        public AnonymousNormsProducer(SortingCodecReader pclass, NormsProducer @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        DocValuesProducer @delegate = @in.GetDocValuesReader();
        if (@delegate == null)
        {
            return null;
        }

        return new AnonymousDocValuesProducer(this, @delegate);
    }

    private sealed class AnonymousDocValuesProducer : DocValuesProducer
    {
        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            return new NumericDocValuesWriter.SortingNumericDocValues(this.pclass.GetOrCreateDV(field.name, (() => this.pclass.GetNumericDocValues(@delegate.GetNumeric(field)))));
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            return new BinaryDocValuesWriter.SortingBinaryDocValues(this.pclass.GetOrCreateDV(field.name, (() => new BinaryDocValuesWriter.BinaryDVs(this.pclass.MaxDoc(), this.pclass.docMap, @delegate.GetBinary(field)))));
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            SortedDocValues oldDocValues = @delegate.GetSorted(field);
            return new SortedDocValuesWriter.SortingSortedDocValues(oldDocValues, this.pclass.GetOrCreateDV(field.name, (() =>
            {
                int[] ords = new int[this.pclass.MaxDoc()];
                DummyArrays.Fill(ords, -1);
                int docID;
                while ((docID = oldDocValues.NextDoc()) != NO_MORE_DOCS)
                {
                    int newDocID = this.pclass.docMap.OldToNew(docID);
                    ords[newDocID] = oldDocValues.OrdValue();
                }

                return ords;
            })));
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            SortedNumericDocValues oldDocValues = @delegate.GetSortedNumeric(field);
            return new SortedNumericDocValuesWriter.SortingSortedNumericDocValues(oldDocValues, this.pclass.GetOrCreateDV(field.name, (() => new SortedNumericDocValuesWriter.LongValues(this.pclass.MaxDoc(), this.pclass.docMap, oldDocValues, PackedInts.FAST))));
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            SortedSetDocValues oldDocValues = @delegate.GetSortedSet(field);
            return new SortedSetDocValuesWriter.SortingSortedSetDocValues(oldDocValues, this.pclass.GetOrCreateDV(field.name, (() => new SortedSetDocValuesWriter.DocOrds(this.pclass.MaxDoc(), this.pclass.docMap, oldDocValues, PackedInts.FAST, SortedSetDocValuesWriter.DocOrds.START_BITS_PER_VALUE))));
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            // We can hardly return information about min/max values if doc IDs have been reordered.
            return null;
        }

        private readonly DocValuesProducer @delegate;
        private readonly SortingCodecReader pclass;
        public AnonymousDocValuesProducer(SortingCodecReader pclass, DocValuesProducer @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    private NumericDocValuesWriter.NumericDVs GetNumericDocValues(NumericDocValues oldNumerics)
    {
        FixedBitSet docsWithField = new FixedBitSet(MaxDoc());
        long[] values = new long[MaxDoc()];
        int docID;
        while ((docID = oldNumerics.NextDoc()) != NO_MORE_DOCS)
        {
            int newDocID = docMap.OldToNew(docID);
            docsWithField.Set(newDocID);
            values[newDocID] = oldNumerics.LongValue();
        }

        return new NumericDocValuesWriter.NumericDVs(values, docsWithField);
    }

    public override TermVectorsReader GetTermVectorsReader()
    {
        return NewTermVectorsReader(@in.GetTermVectorsReader());
    }

    private TermVectorsReader NewTermVectorsReader(TermVectorsReader @delegate)
    {
        if (@delegate == null)
        {
            return null;
        }

        return new AnonymousTermVectorsReader(this, @delegate);
    }

    private sealed class AnonymousTermVectorsReader : TermVectorsReader
    {
        public override void Prefetch(int doc)
        {
            @delegate.Prefetch(this.pclass.docMap.NewToOld(doc));
        }

        public override Fields Get(int doc)
        {
            return @delegate[this.pclass.docMap.NewToOld(doc)];
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override TermVectorsReader Clone()
        {
            return this.pclass.NewTermVectorsReader(@delegate.Clone());
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        private readonly SortingCodecReader pclass;
        private readonly TermVectorsReader @delegate;
        public AnonymousTermVectorsReader(SortingCodecReader pclass, TermVectorsReader @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    public override string ToString()
    {
        return "SortingCodecReader(" + @in + ")";
    }

    // no caching on sorted views
    public override CacheHelper GetCoreCacheHelper()
    {
        return null;
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return null;
    }

    public override LeafMetaData GetMetaData()
    {
        return metaData;
    }

    // we try to cache the last used DV or Norms instance since during merge
    // this instance is used more than once. We could in addition to this single instance
    // also cache the fields that are used for sorting since we do the work twice for these fields
    private string cachedField;
    private object cachedObject;
    private bool cacheIsNorms;
    private T GetOrCreateNorms<T>(string field, IOSupplier<T> supplier)
    {
        return GetOrCreate(field, true, supplier);
    }

    private T GetOrCreate<T>(string field, bool norms, IOSupplier<T> supplier)
    {
        lock (this)
        {
            if ((field.Equals(cachedField) && cacheIsNorms == norms) == false)
            {
                if (Asserts.Enabled && !(AssertCreatedOnlyOnce(field, norms)))
                    throw new InvalidOperationException("AssertCreatedOnlyOnce(field,norms)");
                cachedObject = supplier();
                cachedField = field;
                cacheIsNorms = norms;
            }

            if (Asserts.Enabled && !(cachedObject != null))
                throw new InvalidOperationException("cachedObject!=null");
            return (T)(cachedObject);
        }
    }

    // only with assertions enabled
    private readonly Dictionary<string, int> cacheStats = new Dictionary<string, int>();
    private bool AssertCreatedOnlyOnce(string field, bool norms)
    {
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(this)))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        // this is mainly there to make sure we change anything in the way we merge we realize it early
        int? timesCached = cacheStats.Compute(field + "N:" + norms, ((_, i) => i == null ? 1 : i + 1));
        if (timesCached > 1)
        {
            if (Asserts.Enabled && !(norms == false))
                throw new InvalidOperationException("[" + field + "] norms must not be cached twice");
            bool isSortField = false;
            // For things that aren't sort fields, it's possible for sort to be null here
            // In the event that we accidentally cache twice, its better not to throw an NPE
            if (metaData.sort != null)
            {
                foreach (SortField sf in metaData.sort.GetSort())
                {
                    if (field.Equals(sf.GetField()))
                    {
                        isSortField = true;
                        break;
                    }
                }
            }

            if (Asserts.Enabled && !(timesCached == 2))
                throw new InvalidOperationException("[" + field + "] must not be cached more than twice but was cached: " + timesCached + " times isSortField: " + isSortField);
            if (Asserts.Enabled && !(isSortField))
                throw new InvalidOperationException("only sort fields should be cached twice but [" + field + "] is not a sort field");
        }

        return true;
    }

    private T GetOrCreateDV<T>(string field, IOSupplier<T> supplier)
    {
        return GetOrCreate(field, false, supplier);
    }
}
