using static Org.Apache.Lucene.Index.FilterLeafReader;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Index;
public class ExitableDirectoryReader : FilterDirectoryReader
{
    private readonly QueryTimeout queryTimeout;
    /// <summary>
    /// Exception that is thrown to prematurely terminate a term enumeration.
    /// </summary>
    public class ExitingReaderException : Exception
    {
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitingReaderException(string msg) : base(msg)
        {
        }
    }

    /// <summary>
    /// Wrapper class for a SubReaderWrapper that is used by the ExitableDirectoryReader.
    /// </summary>
    public class ExitableSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        private readonly QueryTimeout queryTimeout;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableSubReaderWrapper(QueryTimeout queryTimeout)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        public override LeafReader Wrap(LeafReader reader)
        {
            return new ExitableFilterAtomicReader(reader, queryTimeout);
        }
    }

    /// <summary>
    /// Wrapper class for another FilterAtomicReader. This is used by ExitableSubReaderWrapper.
    /// </summary>
    public class ExitableFilterAtomicReader : FilterLeafReader
    {
        private readonly QueryTimeout queryTimeout;
        internal static readonly int DOCS_BETWEEN_TIMEOUT_CHECK = 1000;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableFilterAtomicReader(LeafReader @in, QueryTimeout queryTimeout) : base(@in)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        public override PointValues GetPointValues(string field)
        {
            PointValues pointValues = @in.GetPointValues(field);
            if (pointValues == null)
            {
                return null;
            }

            return new ExitablePointValues(pointValues, queryTimeout);
        }

        public override Terms Terms(string field)
        {
            Terms terms = @in.Terms(field);
            if (terms == null)
            {
                return null;
            }

            return new ExitableTerms(terms, queryTimeout);
        }

        // this impl does not change deletes or data so we can delegate the
        // CacheHelpers
        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override NumericDocValues GetNumericDocValues(string field)
        {
            NumericDocValues numericDocValues = base.GetNumericDocValues(field);
            if (numericDocValues == null)
            {
                return null;
            }

            return new AnonymousFilterNumericDocValues(numericDocValues, this);
        }

        private sealed class AnonymousFilterNumericDocValues : FilterNumericDocValues
        {
            private int docToCheck = 0;
            public override int Advance(int target)
            {
                int advance = base.Advance(target);
                if (advance >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = advance + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advance;
            }

            public override bool AdvanceExact(int target)
            {
                bool advanceExact = base.AdvanceExact(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advanceExact;
            }

            public override int NextDoc()
            {
                int nextDoc = base.NextDoc();
                if (nextDoc >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return nextDoc;
            }

            private readonly Org.Apache.Lucene.Index.NumericDocValues numericDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterNumericDocValues(Org.Apache.Lucene.Index.NumericDocValues numericDocValues, ExitableFilterAtomicReader pclass) : base(numericDocValues)
            {
                this.numericDocValues = numericDocValues;
                this.pclass = pclass;
            }
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            BinaryDocValues binaryDocValues = base.GetBinaryDocValues(field);
            if (binaryDocValues == null)
            {
                return null;
            }

            return new AnonymousFilterBinaryDocValues(binaryDocValues, this);
        }

        private sealed class AnonymousFilterBinaryDocValues : FilterBinaryDocValues
        {
            private int docToCheck = 0;
            public override int Advance(int target)
            {
                int advance = base.Advance(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advance;
            }

            public override bool AdvanceExact(int target)
            {
                bool advanceExact = base.AdvanceExact(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advanceExact;
            }

            public override int NextDoc()
            {
                int nextDoc = base.NextDoc();
                if (nextDoc >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return nextDoc;
            }

            private readonly Org.Apache.Lucene.Index.BinaryDocValues binaryDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterBinaryDocValues(Org.Apache.Lucene.Index.BinaryDocValues binaryDocValues, ExitableFilterAtomicReader pclass) : base(binaryDocValues)
            {
                this.binaryDocValues = binaryDocValues;
                this.pclass = pclass;
            }
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            SortedDocValues sortedDocValues = base.GetSortedDocValues(field);
            if (sortedDocValues == null)
            {
                return null;
            }

            return new AnonymousFilterSortedDocValues(sortedDocValues, this);
        }

        private sealed class AnonymousFilterSortedDocValues : FilterSortedDocValues
        {
            private int docToCheck = 0;
            public override int Advance(int target)
            {
                int advance = base.Advance(target);
                if (advance >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = advance + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advance;
            }

            public override bool AdvanceExact(int target)
            {
                bool advanceExact = base.AdvanceExact(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advanceExact;
            }

            public override int NextDoc()
            {
                int nextDoc = base.NextDoc();
                if (nextDoc >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return nextDoc;
            }

            private readonly Org.Apache.Lucene.Index.SortedDocValues sortedDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedDocValues(Org.Apache.Lucene.Index.SortedDocValues sortedDocValues, ExitableFilterAtomicReader pclass) : base(sortedDocValues)
            {
                this.sortedDocValues = sortedDocValues;
                this.pclass = pclass;
            }
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            SortedNumericDocValues sortedNumericDocValues = base.GetSortedNumericDocValues(field);
            if (sortedNumericDocValues == null)
            {
                return null;
            }

            return new AnonymousFilterSortedNumericDocValues(sortedNumericDocValues, this);
        }

        private sealed class AnonymousFilterSortedNumericDocValues : FilterSortedNumericDocValues
        {
            private int docToCheck = 0;
            public override int Advance(int target)
            {
                int advance = base.Advance(target);
                if (advance >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = advance + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advance;
            }

            public override bool AdvanceExact(int target)
            {
                bool advanceExact = base.AdvanceExact(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advanceExact;
            }

            public override int NextDoc()
            {
                int nextDoc = base.NextDoc();
                if (nextDoc >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return nextDoc;
            }

            private readonly Org.Apache.Lucene.Index.SortedNumericDocValues sortedNumericDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedNumericDocValues(Org.Apache.Lucene.Index.SortedNumericDocValues sortedNumericDocValues, ExitableFilterAtomicReader pclass) : base(sortedNumericDocValues)
            {
                this.sortedNumericDocValues = sortedNumericDocValues;
                this.pclass = pclass;
            }
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            SortedSetDocValues sortedSetDocValues = base.GetSortedSetDocValues(field);
            if (sortedSetDocValues == null)
            {
                return null;
            }

            return new AnonymousFilterSortedSetDocValues(sortedSetDocValues, this);
        }

        private sealed class AnonymousFilterSortedSetDocValues : FilterSortedSetDocValues
        {
            private int docToCheck = 0;
            public override int Advance(int target)
            {
                int advance = base.Advance(target);
                if (advance >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = advance + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advance;
            }

            public override bool AdvanceExact(int target)
            {
                bool advanceExact = base.AdvanceExact(target);
                if (target >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = target + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return advanceExact;
            }

            public override int NextDoc()
            {
                int nextDoc = base.NextDoc();
                if (nextDoc >= docToCheck)
                {
                    this.pclass.CheckAndThrow(@in);
                    docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                }

                return nextDoc;
            }

            private readonly Org.Apache.Lucene.Index.SortedSetDocValues sortedSetDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedSetDocValues(Org.Apache.Lucene.Index.SortedSetDocValues sortedSetDocValues, ExitableFilterAtomicReader pclass) : base(sortedSetDocValues)
            {
                this.sortedSetDocValues = sortedSetDocValues;
                this.pclass = pclass;
            }
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            FloatVectorValues vectorValues = @in.GetFloatVectorValues(field);
            if (vectorValues == null)
            {
                return null;
            }

            return new ExitableFloatVectorValues(vectorValues);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            ByteVectorValues vectorValues = @in.GetByteVectorValues(field);
            if (vectorValues == null)
            {
                return null;
            }

            return new ExitableByteVectorValues(vectorValues);
        }

        public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs = acceptDocs == null ? new Bits.MatchAllBits(MaxDoc()) : acceptDocs;
            Bits timeoutCheckingAcceptDocs = new AnonymousBits(this, updatedAcceptDocs);
            @in.SearchNearestVectors(field, target, knnCollector, timeoutCheckingAcceptDocs);
        }

        private sealed class AnonymousBits : Bits
        {
            private static readonly int MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK = 16;
            private int calls;
            public bool Get(int index)
            {
                if (calls++ % MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK == 0)
                {
                    this.pclass.CheckAndThrowForSearchVectors();
                }

                return updatedAcceptDocs[index];
            }

            public int Length()
            {
                return updatedAcceptDocs.Length();
            }

            private readonly ExitableFilterAtomicReader pclass;
            private readonly // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs;
            public AnonymousBits(ExitableFilterAtomicReader pclass, // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs)
            {
                this.pclass = pclass;
                this.updatedAcceptDocs = updatedAcceptDocs;
            }
        }

        public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs = acceptDocs == null ? new Bits.MatchAllBits(MaxDoc()) : acceptDocs;
            Bits timeoutCheckingAcceptDocs = new AnonymousBits1(this, updatedAcceptDocs);
            @in.SearchNearestVectors(field, target, knnCollector, timeoutCheckingAcceptDocs);
        }

        private sealed class AnonymousBits1 : Bits
        {
            private static readonly int MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK = 16;
            private int calls;
            public bool Get(int index)
            {
                if (calls++ % MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK == 0)
                {
                    this.pclass.CheckAndThrowForSearchVectors();
                }

                return updatedAcceptDocs[index];
            }

            public int Length()
            {
                return updatedAcceptDocs.Length();
            }

            private readonly ExitableFilterAtomicReader pclass;
            private readonly // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs;
            public AnonymousBits1(ExitableFilterAtomicReader pclass, // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
            // match all docs to allow timeout checking.
            Bits updatedAcceptDocs)
            {
                this.pclass = pclass;
                this.updatedAcceptDocs = updatedAcceptDocs;
            }
        }

        private void CheckAndThrowForSearchVectors()
        {
            if (queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to search nearest vectors. Timeout: " + queryTimeout.ToString() + ", Reader=" + @in);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while searching nearest vectors. Reader=" + @in);
            }
        }

        /// <summary>
        /// Throws {@link ExitingReaderException} if {@link QueryTimeout#shouldExit()} returns true, or
        /// if {@link Thread#interrupted()} returns true.
        /// </summary>
        /// <param name = "in">underneath docValues</param>
        private void CheckAndThrow(DocIdSetIterator @in)
        {
            if (queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to iterate over doc values. Timeout: " + queryTimeout.ToString() + ", DocValues=" + @in);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over doc values. DocValues=" + @in);
            }
        }

        private class ExitableFloatVectorValues : FloatVectorValues
        {
            private readonly FloatVectorValues vectorValues;
            public ExitableFloatVectorValues(FloatVectorValues vectorValues)
            {
                this.vectorValues = vectorValues;
            }

            public override int Dimension()
            {
                return vectorValues.Dimension();
            }

            public override float[] VectorValue(int ord)
            {
                return vectorValues.VectorValue(ord);
            }

            public override int OrdToDoc(int ord)
            {
                return vectorValues.OrdToDoc(ord);
            }

            public override int Size()
            {
                return vectorValues.Count();
            }

            public override DocIndexIterator GetEnumerator()
            {
                return CreateExitableIterator(vectorValues.GetEnumerator(), this.pclass.queryTimeout);
            }

            public override VectorScorer Scorer(float[] target)
            {
                return vectorValues.Scorer(target);
            }

            public override FloatVectorValues Copy()
            {
                throw new NotSupportedException();
            }

            private readonly ExitableFilterAtomicReader pclass;
        }

        private class ExitableByteVectorValues : ByteVectorValues
        {
            private readonly ByteVectorValues vectorValues;
            public ExitableByteVectorValues(ByteVectorValues vectorValues)
            {
                this.vectorValues = vectorValues;
            }

            public override int Dimension()
            {
                return vectorValues.Dimension();
            }

            public override int Size()
            {
                return vectorValues.Count();
            }

            public override byte[] VectorValue(int ord)
            {
                return vectorValues.VectorValue(ord);
            }

            public override int OrdToDoc(int ord)
            {
                return vectorValues.OrdToDoc(ord);
            }

            public override DocIndexIterator GetEnumerator()
            {
                return CreateExitableIterator(vectorValues.GetEnumerator(), this.pclass.queryTimeout);
            }

            public override VectorScorer Scorer(byte[] target)
            {
                return vectorValues.Scorer(target);
            }

            public override ByteVectorValues Copy()
            {
                throw new NotSupportedException();
            }

            private readonly ExitableFilterAtomicReader pclass;
        }
    }

    private static KnnVectorValues.DocIndexIterator CreateExitableIterator(KnnVectorValues.DocIndexIterator @delegate, QueryTimeout queryTimeout)
    {
        return new AnonymousDocIndexIterator(this, @delegate);
    }

    private sealed class AnonymousDocIndexIterator : KnnVectorValues.DocIndexIterator
    {
        private int nextCheck;
        public override int Index()
        {
            return @delegate.Index();
        }

        public override int DocID()
        {
            return @delegate.DocID();
        }

        public override int NextDoc()
        {
            int doc = @delegate.NextDoc();
            if (doc >= nextCheck)
            {
                CheckAndThrow();
                nextCheck = doc + ExitableFilterAtomicReader.DOCS_BETWEEN_TIMEOUT_CHECK;
            }

            return doc;
        }

        public override long Cost()
        {
            return @delegate.Cost();
        }

        public override int Advance(int target)
        {
            int doc = @delegate.Advance(target);
            if (doc >= nextCheck)
            {
                CheckAndThrow();
                nextCheck = doc + ExitableFilterAtomicReader.DOCS_BETWEEN_TIMEOUT_CHECK;
            }

            return doc;
        }

        private void CheckAndThrow()
        {
            if (this.pclass.queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to iterate over knn vector values. Timeout: " + this.pclass.queryTimeout.ToString() + ", KnnVectorValues=" + @delegate);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over knn vector values. KnnVectorValues=" + @delegate);
            }
        }

        private readonly ExitableDirectoryReader pclass;
        private readonly KnnVectorValues.DocIndexIterator @delegate;
        public AnonymousDocIndexIterator(ExitableDirectoryReader pclass, KnnVectorValues.DocIndexIterator @delegate)
        {
            this.pclass = pclass;
            this.@delegate = @delegate;
        }
    }

    /// <summary>
    /// Wrapper class for another PointValues implementation that is used by ExitableFields.
    /// </summary>
    private class ExitablePointValues : PointValues
    {
        private readonly PointValues @in;
        private readonly QueryTimeout queryTimeout;
        private ExitablePointValues(PointValues @in, QueryTimeout queryTimeout)
        {
            this.@in = @in;
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
            CheckAndThrow();
        }

        /// <summary>
        /// Throws {@link ExitingReaderException} if {@link QueryTimeout#shouldExit()} returns true, or
        /// if {@link Thread#interrupted()} returns true.
        /// </summary>
        private void CheckAndThrow()
        {
            if (queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to iterate over point values. Timeout: " + queryTimeout.ToString() + ", PointValues=" + @in);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over point values. PointValues=" + @in);
            }
        }

        public override Org.Apache.Lucene.Index.PointValues.PointTree GetPointTree()
        {
            CheckAndThrow();
            return new ExitablePointTree(@in, @in.GetPointTree(), queryTimeout);
        }

        public override byte[] GetMinPackedValue()
        {
            CheckAndThrow();
            return @in.GetMinPackedValue();
        }

        public override byte[] GetMaxPackedValue()
        {
            CheckAndThrow();
            return @in.GetMaxPackedValue();
        }

        public override int GetNumDimensions()
        {
            CheckAndThrow();
            return @in.GetNumDimensions();
        }

        public override int GetNumIndexDimensions()
        {
            CheckAndThrow();
            return @in.GetNumIndexDimensions();
        }

        public override int GetBytesPerDimension()
        {
            CheckAndThrow();
            return @in.GetBytesPerDimension();
        }

        public override long Size()
        {
            CheckAndThrow();
            return @in.Count();
        }

        public override int GetDocCount()
        {
            CheckAndThrow();
            return @in.GetDocCount();
        }
    }

    private class ExitablePointTree : PointValues.PointTree
    {
        private static readonly int MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK = 16;
        private readonly PointValues pointValues;
        private readonly PointValues.PointTree @in;
        private readonly ExitableIntersectVisitor exitableIntersectVisitor;
        private readonly QueryTimeout queryTimeout;
        private int calls;
        private ExitablePointTree(PointValues pointValues, PointValues.PointTree @in, QueryTimeout queryTimeout)
        {
            this.pointValues = pointValues;
            this.@in = @in;
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
            this.exitableIntersectVisitor = new ExitableIntersectVisitor(queryTimeout);
        }

        /// <summary>
        /// Throws {@link ExitingReaderException} if {@link QueryTimeout#shouldExit()} returns true, or
        /// if {@link Thread#interrupted()} returns true.
        /// </summary>
        private void CheckAndThrowWithSampling()
        {
            if (calls++ % MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK == 0)
            {
                CheckAndThrow();
            }
        }

        private void CheckAndThrow()
        {
            if (queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to intersect point values. Timeout: " + queryTimeout + ", PointValues=" + pointValues);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while intersecting point values. PointValues=" + @in);
            }
        }

        public virtual PointValues.PointTree Clone()
        {
            CheckAndThrow();
            return new ExitablePointTree(pointValues, @in.Clone(), queryTimeout);
        }

        public virtual bool MoveToChild()
        {
            CheckAndThrowWithSampling();
            return @in.MoveToChild();
        }

        public virtual bool MoveToSibling()
        {
            CheckAndThrowWithSampling();
            return @in.MoveToSibling();
        }

        public virtual bool MoveToParent()
        {
            CheckAndThrowWithSampling();
            return @in.MoveToParent();
        }

        public virtual byte[] GetMinPackedValue()
        {
            CheckAndThrowWithSampling();
            return @in.GetMinPackedValue();
        }

        public virtual byte[] GetMaxPackedValue()
        {
            CheckAndThrowWithSampling();
            return @in.GetMaxPackedValue();
        }

        public virtual long Size()
        {
            CheckAndThrow();
            return @in.Count();
        }

        public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
            CheckAndThrow();
            @in.VisitDocIDs(visitor);
        }

        public virtual void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            CheckAndThrow();
            exitableIntersectVisitor.SetIntersectVisitor(visitor);
            @in.VisitDocValues(exitableIntersectVisitor);
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private class ExitableIntersectVisitor : PointValues.IntersectVisitor
    {
        private static readonly int MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK = 16;
        private PointValues.IntersectVisitor @in;
        private readonly QueryTimeout queryTimeout;
        private int calls;
        private ExitableIntersectVisitor(QueryTimeout queryTimeout)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        private void SetIntersectVisitor(PointValues.IntersectVisitor @in)
        {
            this.@in = @in;
        }

        /// <summary>
        /// Throws {@link ExitingReaderException} if {@link QueryTimeout#shouldExit()} returns true, or
        /// if {@link Thread#interrupted()} returns true.
        /// </summary>
        private void CheckAndThrowWithSampling()
        {
            if (calls++ % MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK == 0)
            {
                CheckAndThrow();
            }
        }

        private void CheckAndThrow()
        {
            if (queryTimeout.ShouldExit())
            {
                throw new ExitingReaderException("The request took too long to intersect point values. Timeout: " + queryTimeout.ToString() + ", PointValues=" + @in);
            }
            else if (Thread.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while intersecting point values. PointValues=" + @in);
            }
        }

        public virtual void Visit(int docID)
        {
            CheckAndThrowWithSampling();
            @in.Visit(docID);
        }

        public virtual void Visit(int docID, byte[] packedValue)
        {
            CheckAndThrowWithSampling();
            @in.Visit(docID, packedValue);
        }

        public virtual PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            CheckAndThrow();
            return @in.Compare(minPackedValue, maxPackedValue);
        }

        public virtual void Grow(int count)
        {
            CheckAndThrow();
            @in.Grow(count);
        }
    }

    /// <summary>
    /// Wrapper class for another Terms implementation that is used by ExitableFields.
    /// </summary>
    public class ExitableTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
    {
        private readonly QueryTimeout queryTimeout;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableTerms(Terms terms, QueryTimeout queryTimeout) : base(terms)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        public override Org.Apache.Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            return new ExitableTermsEnum(@in.Intersect(compiled, startTerm), queryTimeout);
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            return new ExitableTermsEnum(@in.GetEnumerator(), queryTimeout);
        }

        public override BytesRef GetMin()
        {
            return @in.GetMin();
        }

        public override BytesRef GetMax()
        {
            return @in.GetMax();
        }
    }

    /// <summary>
    /// Wrapper class for TermsEnum that is used by ExitableTerms for implementing an exitable
    /// enumeration of terms.
    /// </summary>
    public class ExitableTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
    {
        // Create bit mask in the form of 0000 1111 for efficient checking
        // 15
        private static readonly int NUM_CALLS_PER_TIMEOUT_CHECK = (1 << 4) - 1;
        private int calls;
        private readonly QueryTimeout queryTimeout;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableTermsEnum(Org.Apache.Lucene.Index.TermsEnum termsEnum, QueryTimeout queryTimeout) : base(termsEnum)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
            CheckTimeoutWithSampling();
        }

        /// <summary>
        /// Throws {@link ExitingReaderException} if {@link QueryTimeout#shouldExit()} returns true, or
        /// if {@link Thread#interrupted()} returns true.
        /// </summary>
        private void CheckTimeoutWithSampling()
        {
            if ((calls++ & NUM_CALLS_PER_TIMEOUT_CHECK) == 0)
            {
                if (queryTimeout.ShouldExit())
                {
                    throw new ExitingReaderException("The request took too long to iterate over terms. Timeout: " + queryTimeout.ToString() + ", TermsEnum=" + @in);
                }
                else if (Thread.Interrupted())
                {
                    throw new ExitingReaderException("Interrupted while iterating over terms. TermsEnum=" + @in);
                }
            }
        }

        public override BytesRef Next()
        {
            // Before every iteration, check if the iteration should exit
            CheckTimeoutWithSampling();
            return @in.Next();
        }
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name = "in">DirectoryReader that this ExitableDirectoryReader wraps around to make it Exitable.</param>
    /// <param name = "queryTimeout">The object to periodically check if the query should time out.</param>
    public ExitableDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in, QueryTimeout queryTimeout) : base(@in, new ExitableSubReaderWrapper(queryTimeout))
    {
        this.queryTimeout = Objects.RequireNonNull(queryTimeout);
    }

    protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
    {
        Objects.RequireNonNull(queryTimeout, "Query timeout must not be null");
        return new ExitableDirectoryReader(@in, queryTimeout);
    }

    /// <summary>
    /// Wraps a provided DirectoryReader. Note that for convenience, the returned reader can be used
    /// normally (e.g. passed to {@link DirectoryReader#openIfChanged(DirectoryReader)}) and so on.
    /// </summary>
    public static Org.Apache.Lucene.Index.DirectoryReader Wrap(Org.Apache.Lucene.Index.DirectoryReader @in, QueryTimeout queryTimeout)
    {
        Objects.RequireNonNull(queryTimeout, "Query timeout must not be null");
        return new ExitableDirectoryReader(@in, queryTimeout);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }

    public override string ToString()
    {
        return "ExitableDirectoryReader(" + @in.ToString() + ")";
    }
}
