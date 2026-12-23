using static Lucene.Index.FilterLeafReader;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Index;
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
    public class ExitableSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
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
            return WrapNumericDocValues(base.GetNumericDocValues(field));
        }

        private NumericDocValues WrapNumericDocValues(NumericDocValues numericDocValues)
        {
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

            private readonly Lucene.Index.NumericDocValues numericDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterNumericDocValues(Lucene.Index.NumericDocValues numericDocValues, ExitableFilterAtomicReader pclass) : base(numericDocValues)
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

            private readonly Lucene.Index.BinaryDocValues binaryDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterBinaryDocValues(Lucene.Index.BinaryDocValues binaryDocValues, ExitableFilterAtomicReader pclass) : base(binaryDocValues)
            {
                this.binaryDocValues = binaryDocValues;
                this.pclass = pclass;
            }
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            return WrapSortedDocValues(base.GetSortedDocValues(field));
        }

        private SortedDocValues WrapSortedDocValues(SortedDocValues sortedDocValues)
        {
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

            private readonly Lucene.Index.SortedDocValues sortedDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedDocValues(Lucene.Index.SortedDocValues sortedDocValues, ExitableFilterAtomicReader pclass) : base(sortedDocValues)
            {
                this.sortedDocValues = sortedDocValues;
                this.pclass = pclass;
            }
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            SortedNumericDocValues sortedNumericDocValues = base.GetSortedNumericDocValues(field);
            NumericDocValues numericDocValues = DocValues.UnwrapSingleton(sortedNumericDocValues);
            if (numericDocValues != null)
            {
                return DocValues.Singleton(WrapNumericDocValues(numericDocValues));
            }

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

            private readonly Lucene.Index.SortedNumericDocValues sortedNumericDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedNumericDocValues(Lucene.Index.SortedNumericDocValues sortedNumericDocValues, ExitableFilterAtomicReader pclass) : base(sortedNumericDocValues)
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

            SortedDocValues sortedDocValues = DocValues.UnwrapSingleton(sortedSetDocValues);
            if (sortedDocValues != null)
            {
                return DocValues.Singleton(WrapSortedDocValues(sortedDocValues));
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

            private readonly Lucene.Index.SortedSetDocValues sortedSetDocValues;
            private readonly ExitableFilterAtomicReader pclass;
            public AnonymousFilterSortedSetDocValues(Lucene.Index.SortedSetDocValues sortedSetDocValues, ExitableFilterAtomicReader pclass) : base(sortedSetDocValues)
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

            return new ExitableFloatVectorValues(this, vectorValues);
        }

        public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
        {
            FloatVectorValues vectorValues = @in.GetFloatVectorValues(field, access);
            if (vectorValues == null)
            {
                return null;
            }

            return new ExitableFloatVectorValues(this, vectorValues);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            Float16VectorValues vectorValues = @in.GetFloat16VectorValues(field);
            if (vectorValues == null)
            {
                return null;
            }

            return new ExitableFloat16VectorValues(this, vectorValues);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            ByteVectorValues vectorValues = @in.GetByteVectorValues(field);
            if (vectorValues == null)
            {
                return null;
            }

            return new ExitableByteVectorValues(this, vectorValues);
        }

        private class ExitableAcceptDocs : AcceptDocs
        {
            private readonly AcceptDocs @in;
            private Bits bits;
            internal ExitableAcceptDocs(AcceptDocs @in, ExitableFilterAtomicReader pclass)
            {
                this.pclass = pclass;
                this.@in = @in;
            }

            public override Bits Bits()
            {
                if (bits == null)
                {
                    // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
                    // match all docs to allow timeout checking.
                    Bits updatedAcceptDocs = @in.Bits() == null ? new Bits.MatchAllBits(this.pclass.MaxDoc()) : @in.Bits();
                    bits = new AnonymousBits(this, updatedAcceptDocs);
                }

                return bits;
            }

            private sealed class AnonymousBits : Bits
            {
                private static readonly int MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK = 16;
                private int calls;
                public bool Get(int index)
                {
                    if (calls++ % MAX_CALLS_BEFORE_QUERY_TIMEOUT_CHECK == 0)
                    {
                        this.pclass.pclass.CheckAndThrowForSearchVectors();
                    }

                    return updatedAcceptDocs[index];
                }

                public int Length()
                {
                    return updatedAcceptDocs.Length();
                }

                private readonly ExitableAcceptDocs pclass;
                private readonly // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
                // match all docs to allow timeout checking.
                Bits updatedAcceptDocs;
                public AnonymousBits(ExitableAcceptDocs pclass, // when acceptDocs is null due to no doc deleted, we will instantiate a new one that would
                // match all docs to allow timeout checking.
                Bits updatedAcceptDocs)
                {
                    this.pclass = pclass;
                    this.updatedAcceptDocs = updatedAcceptDocs;
                }
            }

            public override DocIdSetIterator GetEnumerator()
            {
                return new AnonymousFilterDocIdSetIterator(@in.GetEnumerator(), this);
            }

            private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
            {
                private int docToCheck = 0;
                public override int Advance(int target)
                {
                    int advance = base.Advance(target);
                    if (advance >= docToCheck)
                    {
                        this.pclass.pclass.CheckAndThrow(@in);
                        docToCheck = advance + DOCS_BETWEEN_TIMEOUT_CHECK;
                    }

                    return advance;
                }

                public override int NextDoc()
                {
                    int nextDoc = base.NextDoc();
                    if (nextDoc >= docToCheck)
                    {
                        this.pclass.pclass.CheckAndThrow(@in);
                        docToCheck = nextDoc + DOCS_BETWEEN_TIMEOUT_CHECK;
                    }

                    return nextDoc;
                }

                private readonly Lucene.Search.DocIdSetIterator @in;
                private readonly ExitableAcceptDocs pclass;
                public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator @in, ExitableAcceptDocs pclass) : base(@in)
                {
                    this.@in = @in;
                    this.pclass = pclass;
                }
            }

            public override int Cost()
            {
                return @in.Cost();
            }

            private readonly ExitableFilterAtomicReader pclass;
        }

        public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            AcceptDocs timeoutCheckingAcceptDocs = new ExitableAcceptDocs(acceptDocs, this);
            @in.SearchNearestVectors(field, target, knnCollector, timeoutCheckingAcceptDocs);
        }

        public override void SearchNearestVectors(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            AcceptDocs timeoutCheckingAcceptDocs = new ExitableAcceptDocs(acceptDocs, this);
            @in.SearchNearestVectors(field, target, knnCollector, timeoutCheckingAcceptDocs);
        }

        public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            AcceptDocs timeoutCheckingAcceptDocs = new ExitableAcceptDocs(acceptDocs, this);
            @in.SearchNearestVectors(field, target, knnCollector, timeoutCheckingAcceptDocs);
        }

        private void CheckAndThrowForSearchVectors()
        {
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to search nearest vectors. Timeout: " + queryTimeout.ToString() + ", Reader=" + @in);
            }
            else if (ThreadingUtils.Interrupted())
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
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to iterate over doc values. Timeout: " + queryTimeout.ToString() + ", DocValues=" + @in);
            }
            else if (ThreadingUtils.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over doc values. DocValues=" + @in);
            }
        }

        private class ExitableFloatVectorValues : FloatVectorValues
        {
            private readonly FloatVectorValues vectorValues;
            public ExitableFloatVectorValues(ExitableFilterAtomicReader pclass, FloatVectorValues vectorValues)
            {
                this.pclass = pclass;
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

            public override bool Prefetch(int ord, int count)
            {
                return vectorValues.Prefetch(ord, count);
            }

            public override int OrdToDoc(int ord)
            {
                return vectorValues.OrdToDoc(ord);
            }

            public override int Size()
            {
                return vectorValues.Size();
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
                // A caller that needs a second view, e.g. to prefetch ahead of the scoring position, still
                // has to get one that checks the timeout.
                return new ExitableFloatVectorValues(pclass, vectorValues.Copy());
            }

            private readonly ExitableFilterAtomicReader pclass;
        }

        private class ExitableFloat16VectorValues : Float16VectorValues
        {
            private readonly Float16VectorValues vectorValues;

            public ExitableFloat16VectorValues(ExitableFilterAtomicReader pclass, Float16VectorValues vectorValues)
            {
                this.pclass = pclass;
                this.vectorValues = vectorValues;
            }

            public override int Dimension()
            {
                return vectorValues.Dimension();
            }

            public override short[] VectorValue(int ord)
            {
                return vectorValues.VectorValue(ord);
            }

            public override bool Prefetch(int ord, int count)
            {
                return vectorValues.Prefetch(ord, count);
            }

            public override int OrdToDoc(int ord)
            {
                return vectorValues.OrdToDoc(ord);
            }

            public override int Size()
            {
                return vectorValues.Size();
            }

            public override DocIndexIterator GetEnumerator()
            {
                return CreateExitableIterator(vectorValues.GetEnumerator(), this.pclass.queryTimeout);
            }

            public override VectorScorer Scorer(short[] target)
            {
                return vectorValues.Scorer(target);
            }

            public override Float16VectorValues Copy()
            {
                // A caller that needs a second view, e.g. to prefetch ahead of the scoring position, still
                // has to get one that checks the timeout.
                return new ExitableFloat16VectorValues(pclass, vectorValues.Copy());
            }

            private readonly ExitableFilterAtomicReader pclass;
        }

        private class ExitableByteVectorValues : ByteVectorValues
        {
            private readonly ByteVectorValues vectorValues;
            public ExitableByteVectorValues(ExitableFilterAtomicReader pclass, ByteVectorValues vectorValues)
            {
                this.pclass = pclass;
                this.vectorValues = vectorValues;
            }

            public override int Dimension()
            {
                return vectorValues.Dimension();
            }

            public override int Size()
            {
                return vectorValues.Size();
            }

            public override byte[] VectorValue(int ord)
            {
                return vectorValues.VectorValue(ord);
            }

            public override bool Prefetch(int ord, int count)
            {
                return vectorValues.Prefetch(ord, count);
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
                // A caller that needs a second view, e.g. to prefetch ahead of the scoring position, still
                // has to get one that checks the timeout.
                return new ExitableByteVectorValues(pclass, vectorValues.Copy());
            }

            private readonly ExitableFilterAtomicReader pclass;
        }

    }

    private static KnnVectorValues.DocIndexIterator CreateExitableIterator(KnnVectorValues.DocIndexIterator @delegate, QueryTimeout queryTimeout)
    {
        return new AnonymousDocIndexIterator(queryTimeout, @delegate);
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
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to iterate over knn vector values. Timeout: " + queryTimeout.ToString() + ", KnnVectorValues=" + @delegate);
            }
            else if (ThreadingUtils.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over knn vector values. KnnVectorValues=" + @delegate);
            }
        }

        private readonly QueryTimeout queryTimeout;
        private readonly KnnVectorValues.DocIndexIterator @delegate;
        public AnonymousDocIndexIterator(QueryTimeout queryTimeout, KnnVectorValues.DocIndexIterator @delegate)
        {
            this.queryTimeout = queryTimeout;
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
        internal ExitablePointValues(PointValues @in, QueryTimeout queryTimeout)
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
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to iterate over point values. Timeout: " + queryTimeout.ToString() + ", PointValues=" + @in);
            }
            else if (ThreadingUtils.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while iterating over point values. PointValues=" + @in);
            }
        }

        public override Lucene.Index.PointValues.PointTree GetPointTree()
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
            return @in.Size();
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
        internal ExitablePointTree(PointValues pointValues, PointValues.PointTree @in, QueryTimeout queryTimeout)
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
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to intersect point values. Timeout: " + queryTimeout + ", PointValues=" + pointValues);
            }
            else if (ThreadingUtils.Interrupted())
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
            return @in.Size();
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
        internal ExitableIntersectVisitor(QueryTimeout queryTimeout)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        internal void SetIntersectVisitor(PointValues.IntersectVisitor @in)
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
            if (queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to intersect point values. Timeout: " + queryTimeout.ToString() + ", PointValues=" + @in);
            }
            else if (ThreadingUtils.Interrupted())
            {
                throw new ExitingReaderException("Interrupted while intersecting point values. PointValues=" + @in);
            }
        }

        public override void Visit(int docID)
        {
            CheckAndThrowWithSampling();
            @in.Visit(docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            CheckAndThrowWithSampling();
            @in.Visit(docID, packedValue);
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            CheckAndThrow();
            return @in.Compare(minPackedValue, maxPackedValue);
        }

        public override void Grow(int count)
        {
            CheckAndThrow();
            @in.Grow(count);
        }
    }

    /// <summary>
    /// Wrapper class for another Terms implementation that is used by ExitableFields.
    /// </summary>
    public class ExitableTerms : Lucene.Index.FilterLeafReader.FilterTerms
    {
        private readonly QueryTimeout queryTimeout;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableTerms(Terms terms, QueryTimeout queryTimeout) : base(terms)
        {
            this.queryTimeout = Objects.RequireNonNull(queryTimeout);
        }

        public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            Lucene.Index.TermsEnum termsEnum = @in.Intersect(compiled, startTerm, queryTimeout);
            return new ExitableTermsEnum(termsEnum, queryTimeout);
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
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
    public class ExitableTermsEnum : Lucene.Index.FilterLeafReader.FilterTermsEnum
    {
        // Create bit mask in the form of 0000 1111 for efficient checking
        // 15
        private static readonly int NUM_CALLS_PER_TIMEOUT_CHECK = (1 << 4) - 1;
        private int calls;
        private readonly QueryTimeout queryTimeout;
        /// <summary>
        /// Constructor *
        /// </summary>
        public ExitableTermsEnum(Lucene.Index.TermsEnum termsEnum, QueryTimeout queryTimeout) : base(termsEnum)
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
                if (queryTimeout())
                {
                    throw new ExitingReaderException("The request took too long to iterate over terms. Timeout: " + queryTimeout.ToString() + ", TermsEnum=" + @in);
                }
                else if (ThreadingUtils.Interrupted())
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
    public ExitableDirectoryReader(Lucene.Index.DirectoryReader @in, QueryTimeout queryTimeout) : base(@in, new ExitableSubReaderWrapper(queryTimeout))
    {
        this.queryTimeout = Objects.RequireNonNull(queryTimeout);
    }

    protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
    {
        Objects.RequireNonNull(queryTimeout, "Query timeout must not be null");
        return new ExitableDirectoryReader(@in, queryTimeout);
    }

    /// <summary>
    /// Wraps a provided DirectoryReader. Note that for convenience, the returned reader can be used
    /// normally (e.g. passed to {@link DirectoryReader#openIfChanged(DirectoryReader)}) and so on.
    /// </summary>
    public static Lucene.Index.DirectoryReader Wrap(Lucene.Index.DirectoryReader @in, QueryTimeout queryTimeout)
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
