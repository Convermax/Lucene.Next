using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Internal.Tests;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Index;
public class AssertingLeafReader : FilterLeafReader
{
    private static void AssertThread(string @object, ThreadWrapper creationThread)
    {
        if (creationThread != Thread.CurrentThread())
        {
            throw new InvalidOperationException(@object + " are only supposed to be consumed in " + "the thread in which they have been acquired. But was acquired in " + creationThread + " and consumed in " + Thread.CurrentThread() + ".");
        }
    }

    public AssertingLeafReader(LeafReader @in) : base(@in)
    {
        CacheHelper coreCacheHelper = @in.GetCoreCacheHelper();
        if (coreCacheHelper != null)
        {
            coreCacheHelper.AddClosedListener(((cacheKey) =>
            {
                object expectedKey = coreCacheHelper.GetKey();
            }));
        }

        CacheHelper readerCacheHelper = @in.GetReaderCacheHelper();
        if (readerCacheHelper != null)
        {
            readerCacheHelper.AddClosedListener(((cacheKey) =>
            {
                object expectedKey = readerCacheHelper.GetKey();
            }));
        }
    }

    public override Terms Terms(string field)
    {
        Terms terms = base.Terms(field);
        return terms == null ? null : new AssertingTerms(terms);
    }

    public override TermVectors TermVectors()
    {
        return new AssertingTermVectors(base.TermVectors());
    }

    public override StoredFields StoredFields()
    {
        return new AssertingStoredFields(base.StoredFields());
    }

    /// <summary>
    /// Wraps a StoredFields but with additional asserts
    /// </summary>
    public class AssertingStoredFields : StoredFields
    {
        private readonly StoredFields @in;
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        public AssertingStoredFields(StoredFields @in)
        {
            this.@in = @in;
        }

        public override void Prefetch(int docID)
        {
            AssertThread("StoredFields", creationThread);
            @in.Prefetch(docID);
        }

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            AssertThread("StoredFields", creationThread);
            @in.Document(docID, visitor);
        }
    }

    /// <summary>
    /// Wraps a TermVectors but with additional asserts
    /// </summary>
    public class AssertingTermVectors : TermVectors
    {
        private readonly TermVectors @in;
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        public AssertingTermVectors(TermVectors @in)
        {
            this.@in = @in;
        }

        public override void Prefetch(int docID)
        {
            AssertThread("TermVectors", creationThread);
            @in.Prefetch(docID);
        }

        public override Fields Get(int doc)
        {
            AssertThread("TermVectors", creationThread);
            Fields fields = @in[doc];
            return fields == null ? null : new AssertingFields(fields);
        }
    }

    /// <summary>
    /// Wraps a Fields but with additional asserts
    /// </summary>
    public class AssertingFields : Org.Apache.Lucene.Index.FilterLeafReader.FilterFields
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        public AssertingFields(Fields @in) : base(@in)
        {
        }

        public override IEnumerator<string> GetEnumerator()
        {
            AssertThread("Fields", creationThread);
            IEnumerator<string> iterator = base.GetEnumerator();
            return iterator;
        }

        public override Terms Terms(string field)
        {
            AssertThread("Fields", creationThread);
            Terms terms = base.Terms(field);
            return terms == null ? null : new AssertingTerms(terms);
        }
    }

    /// <summary>
    /// Wraps a Terms but with additional asserts
    /// </summary>
    public class AssertingTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        public AssertingTerms(Terms @in) : base(@in)
        {
        }

        public override Org.Apache.Lucene.Index.TermsEnum Intersect(CompiledAutomaton automaton, BytesRef bytes)
        {
            AssertThread("Terms", creationThread);
            Org.Apache.Lucene.Index.TermsEnum termsEnum = @in.Intersect(automaton, bytes);
            return new AssertingTermsEnum(termsEnum, HasFreqs());
        }

        public override BytesRef GetMin()
        {
            AssertThread("Terms", creationThread);
            BytesRef v = @in.GetMin();
            return v;
        }

        public override BytesRef GetMax()
        {
            AssertThread("Terms", creationThread);
            BytesRef v = @in.GetMax();
            return v;
        }

        public override int GetDocCount()
        {
            AssertThread("Terms", creationThread);
            int docCount = @in.GetDocCount();
            return docCount;
        }

        public override long GetSumDocFreq()
        {
            AssertThread("Terms", creationThread);
            long sumDf = @in.GetSumDocFreq();
            return sumDf;
        }

        public override long GetSumTotalTermFreq()
        {
            AssertThread("Terms", creationThread);
            long sumTtf = @in.GetSumTotalTermFreq();
            if (HasFreqs() == false)
            {
            }

            return sumTtf;
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            AssertThread("Terms", creationThread);
            Org.Apache.Lucene.Index.TermsEnum termsEnum = base.GetEnumerator();
            return new AssertingTermsEnum(termsEnum, HasFreqs());
        }

        public override string ToString()
        {
            return "AssertingTerms(" + @in + ")";
        }
    }

    internal static readonly VirtualMethod<Org.Apache.Lucene.Index.TermsEnum> SEEK_EXACT = new VirtualMethod(typeof(Org.Apache.Lucene.Index.TermsEnum), "seekExact", typeof(BytesRef));
    internal class AssertingTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private enum State
        {
            INITIAL,
            POSITIONED,
            UNPOSITIONED,
            TWO_PHASE_SEEKING
        }

        private State state = State.INITIAL;
        private readonly bool delegateOverridesSeekExact;
        private readonly bool hasFreqs;
        public AssertingTermsEnum(Org.Apache.Lucene.Index.TermsEnum @in, bool hasFreqs) : base(@in)
        {
            delegateOverridesSeekExact = SEEK_EXACT.IsOverriddenAsOf(@in.GetType());
            this.hasFreqs = hasFreqs;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            AssertThread("Terms enums", creationThread);
            // reuse if the codec reused
            PostingsEnum actualReuse;
            if (reuse is AssertingPostingsEnum)
            {
                actualReuse = ((AssertingPostingsEnum)(reuse)).Unwrap();
            }
            else
            {
                actualReuse = null;
            }

            PostingsEnum docs = base.Postings(actualReuse, flags);
            if (docs == actualReuse)
            {
                // codec reused, reset asserting state
                ((AssertingPostingsEnum)(reuse)).Reset();
                return reuse;
            }
            else
            {
                return new AssertingPostingsEnum(docs);
            }
        }

        public override ImpactsEnum Impacts(int flags)
        {
            AssertThread("Terms enums", creationThread);
            return new AssertingImpactsEnum(base.Impacts(flags));
        }

        // someone should not call next() after it returns null!!!!
        public override BytesRef Next()
        {
            AssertThread("Terms enums", creationThread);
            BytesRef result = base.Next();
            if (result == null)
            {
                state = State.UNPOSITIONED;
            }
            else
            {
                state = State.POSITIONED;
            }

            return result;
        }

        public override long Ord()
        {
            AssertThread("Terms enums", creationThread);
            return base.Ord();
        }

        public override int DocFreq()
        {
            AssertThread("Terms enums", creationThread);
            int df = base.DocFreq();
            return df;
        }

        public override long TotalTermFreq()
        {
            AssertThread("Terms enums", creationThread);
            long ttf = base.TotalTermFreq();
            if (hasFreqs)
            {
            }
            else
            {
            }

            return ttf;
        }

        public override BytesRef Term()
        {
            AssertThread("Terms enums", creationThread);
            BytesRef ret = base.Term();
            return ret;
        }

        public override void SeekExact(long ord)
        {
            AssertThread("Terms enums", creationThread);
            base.SeekExact(ord);
            state = State.POSITIONED;
        }

        public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
        {
            AssertThread("Terms enums", creationThread);
            Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = base.SeekCeil(term);
            if (result == SeekStatus.END)
            {
                state = State.UNPOSITIONED;
            }
            else
            {
                state = State.POSITIONED;
            }

            return result;
        }

        public override bool SeekExact(BytesRef text)
        {
            AssertThread("Terms enums", creationThread);
            bool result;
            if (delegateOverridesSeekExact)
            {
                result = @in.SeekExact(text);
            }
            else
            {
                result = base.SeekExact(text);
            }

            if (result)
            {
                state = State.POSITIONED;
            }
            else
            {
                state = State.UNPOSITIONED;
            }

            return result;
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            AssertThread("Terms enums", creationThread);
            IOBooleanSupplier @in = this.@in.PrepareSeekExact(text);
            if (@in == null)
            {
                return null;
            }

            state = State.TWO_PHASE_SEEKING;
            return (() =>
            {
                bool exists = @in.Get();
                if (exists)
                {
                    state = State.POSITIONED;
                }
                else
                {
                    state = State.UNPOSITIONED;
                }

                return exists;
            });
        }

        public override TermState TermState()
        {
            AssertThread("Terms enums", creationThread);
            return @in.TermState();
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            AssertThread("Terms enums", creationThread);
            @in.SeekExact(term, state);
            this.state = State.POSITIONED;
        }

        public override string ToString()
        {
            return "AssertingTermsEnum(" + @in + ")";
        }

        internal virtual void Reset()
        {
            state = State.INITIAL;
        }
    }

    internal enum DocsEnumState
    {
        START,
        ITERATING,
        FINISHED
    }

    /// <summary>
    /// Wraps a docsenum with additional checks
    /// </summary>
    public class AssertingPostingsEnum : FilterPostingsEnum
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private DocsEnumState state = DocsEnumState.START;
        internal int positionCount = 0;
        internal int positionMax = 0;
        private int doc;
        public AssertingPostingsEnum(PostingsEnum @in) : base(@in)
        {
            this.doc = @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Docs enums", creationThread);
            int nextDoc = base.NextDoc();
            if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
            {
                state = DocsEnumState.FINISHED;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.ITERATING;
                positionMax = base.Freq();
            }

            positionCount = 0;
            return doc = nextDoc;
        }

        public override int Advance(int target)
        {
            AssertThread("Docs enums", creationThread);
            int advanced = base.Advance(target);
            if (advanced == DocIdSetIterator.NO_MORE_DOCS)
            {
                state = DocsEnumState.FINISHED;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.ITERATING;
                positionMax = base.Freq();
            }

            positionCount = 0;
            return doc = advanced;
        }

        public override int DocID()
        {
            AssertThread("Docs enums", creationThread);
            return doc;
        }

        public override int Freq()
        {
            AssertThread("Docs enums", creationThread);
            int freq = base.Freq();
            return freq;
        }

        public override int NextPosition()
        {
            int position = base.NextPosition();
            positionCount++;
            return position;
        }

        public override int StartOffset()
        {
            return base.StartOffset();
        }

        public override int EndOffset()
        {
            return base.EndOffset();
        }

        public override BytesRef GetPayload()
        {
            BytesRef payload = base.GetPayload();
            return payload;
        }

        internal virtual void Reset()
        {
            state = DocsEnumState.START;
            doc = @in.DocID();
            positionCount = positionMax = 0;
        }
    }

    /// <summary>
    /// Wraps a {@link ImpactsEnum} with additional checks
    /// </summary>
    public class AssertingImpactsEnum : ImpactsEnum
    {
        private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
        private readonly AssertingPostingsEnum assertingPostings;
        private readonly ImpactsEnum @in;
        private int lastShallowTarget = -1;
        internal AssertingImpactsEnum(ImpactsEnum impacts)
        {
            @in = impacts;
            // inherit checks from AssertingPostingsEnum
            assertingPostings = new AssertingPostingsEnum(impacts);
        }

        public override void AdvanceShallow(int target)
        {
            lastShallowTarget = target;
            @in.AdvanceShallow(target);
        }

        public override Impacts GetImpacts()
        {
            Impacts impacts = @in.GetImpacts();
            INDEX_PACKAGE_ACCESS.CheckImpacts(impacts, Math.Max(DocID(), lastShallowTarget));
            return new AssertingImpacts(impacts, this);
        }

        public override int Freq()
        {
            return assertingPostings.Freq();
        }

        public override int NextPosition()
        {
            return assertingPostings.NextPosition();
        }

        public override int StartOffset()
        {
            return assertingPostings.StartOffset();
        }

        public override int EndOffset()
        {
            return assertingPostings.EndOffset();
        }

        public override BytesRef GetPayload()
        {
            return assertingPostings.GetPayload();
        }

        public override int DocID()
        {
            return assertingPostings.DocID();
        }

        public override int NextDoc()
        {
            return assertingPostings.NextDoc();
        }

        public override int Advance(int target)
        {
            return assertingPostings.Advance(target);
        }

        public override long Cost()
        {
            return assertingPostings.Cost();
        }
    }

    internal class AssertingImpacts : Impacts
    {
        private readonly Impacts @in;
        private readonly AssertingImpactsEnum impactsEnum;
        private readonly int validFor;
        internal AssertingImpacts(Impacts @in, AssertingImpactsEnum impactsEnum)
        {
            this.@in = @in;
            this.impactsEnum = impactsEnum;
            validFor = Math.Max(impactsEnum.DocID(), impactsEnum.lastShallowTarget);
        }

        public override int NumLevels()
        {
            return @in.NumLevels();
        }

        public override int GetDocIdUpTo(int level)
        {
            return @in.GetDocIdUpTo(level);
        }

        public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
        {
            return @in.GetImpacts(level);
        }
    }

    /// <summary>
    /// Wraps a NumericDocValues but with additional asserts
    /// </summary>
    public class AssertingNumericDocValues : NumericDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly NumericDocValues @in;
        private readonly int maxDoc;
        private int lastDocID = -1;
        private bool exists;
        public AssertingNumericDocValues(NumericDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
        }

        public override int DocID()
        {
            AssertThread("Numeric doc values", creationThread);
            return @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Numeric doc values", creationThread);
            int docID = @in.NextDoc();
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            int docID = @in.Advance(target);
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            exists = @in.AdvanceExact(target);
            lastDocID = target;
            return exists;
        }

        public override long Cost()
        {
            AssertThread("Numeric doc values", creationThread);
            long cost = @in.Cost();
            return cost;
        }

        public override long LongValue()
        {
            AssertThread("Numeric doc values", creationThread);
            return @in.LongValue();
        }

        public override string ToString()
        {
            return "AssertingNumericDocValues(" + @in + ")";
        }
    }

    /// <summary>
    /// Wraps a BinaryDocValues but with additional asserts
    /// </summary>
    public class AssertingBinaryDocValues : BinaryDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly BinaryDocValues @in;
        private readonly int maxDoc;
        private int lastDocID = -1;
        private bool exists;
        public AssertingBinaryDocValues(BinaryDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
        }

        public override int DocID()
        {
            AssertThread("Binary doc values", creationThread);
            return @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Binary doc values", creationThread);
            int docID = @in.NextDoc();
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Binary doc values", creationThread);
            int docID = @in.Advance(target);
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            exists = @in.AdvanceExact(target);
            lastDocID = target;
            return exists;
        }

        public override long Cost()
        {
            AssertThread("Binary doc values", creationThread);
            long cost = @in.Cost();
            return cost;
        }

        public override BytesRef BinaryValue()
        {
            AssertThread("Binary doc values", creationThread);
            return @in.BinaryValue();
        }

        public override string ToString()
        {
            return "AssertingBinaryDocValues(" + @in + ")";
        }
    }

    /// <summary>
    /// Wraps a SortedDocValues but with additional asserts
    /// </summary>
    public class AssertingSortedDocValues : SortedDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly SortedDocValues @in;
        private readonly int maxDoc;
        private readonly int valueCount;
        private int lastDocID = -1;
        private bool exists;
        public AssertingSortedDocValues(SortedDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.valueCount = @in.GetValueCount();
        }

        public override int DocID()
        {
            AssertThread("Sorted doc values", creationThread);
            return @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Sorted doc values", creationThread);
            int docID = @in.NextDoc();
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted doc values", creationThread);
            int docID = @in.Advance(target);
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            exists = @in.AdvanceExact(target);
            lastDocID = target;
            return exists;
        }

        public override long Cost()
        {
            AssertThread("Sorted doc values", creationThread);
            long cost = @in.Cost();
            return cost;
        }

        public override int OrdValue()
        {
            AssertThread("Sorted doc values", creationThread);
            int ord = @in.OrdValue();
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            AssertThread("Sorted doc values", creationThread);
            BytesRef result = @in.LookupOrd(ord);
            return result;
        }

        public override int GetValueCount()
        {
            AssertThread("Sorted doc values", creationThread);
            int valueCount = @in.GetValueCount();
            return valueCount;
        }

        public override int LookupTerm(BytesRef key)
        {
            AssertThread("Sorted doc values", creationThread);
            int result = @in.LookupTerm(key);
            return result;
        }
    }

    /// <summary>
    /// Wraps a SortedNumericDocValues but with additional asserts
    /// </summary>
    public class AssertingSortedNumericDocValues : SortedNumericDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly SortedNumericDocValues @in;
        private readonly int maxDoc;
        private int lastDocID = -1;
        private int valueUpto;
        private bool exists;
        private AssertingSortedNumericDocValues(SortedNumericDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
        }

        public static SortedNumericDocValues Create(SortedNumericDocValues @in, int maxDoc)
        {
            NumericDocValues singleDocValues = DocValues.UnwrapSingleton(@in);
            if (singleDocValues == null)
            {
                return new AssertingSortedNumericDocValues(@in, maxDoc);
            }
            else
            {
                NumericDocValues assertingDocValues = new AssertingNumericDocValues(singleDocValues, maxDoc);
                return DocValues.Singleton(assertingDocValues);
            }
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            int docID = @in.NextDoc();
            lastDocID = docID;
            valueUpto = 0;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            int docID = @in.Advance(target);
            lastDocID = docID;
            valueUpto = 0;
            exists = docID != NO_MORE_DOCS;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            exists = @in.AdvanceExact(target);
            lastDocID = target;
            valueUpto = 0;
            return exists;
        }

        public override long Cost()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            long cost = @in.Cost();
            return cost;
        }

        public override long NextValue()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            valueUpto++;
            return @in.NextValue();
        }

        public override int DocValueCount()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            return @in.DocValueCount();
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues but with additional asserts
    /// </summary>
    public class AssertingSortedSetDocValues : SortedSetDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly SortedSetDocValues @in;
        private readonly int maxDoc;
        private readonly long valueCount;
        private int lastDocID = -1;
        private int ordsRetrieved;
        private bool exists;
        private AssertingSortedSetDocValues(SortedSetDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.valueCount = @in.GetValueCount();
        }

        public static SortedSetDocValues Create(SortedSetDocValues @in, int maxDoc)
        {
            SortedDocValues singleDocValues = DocValues.UnwrapSingleton(@in);
            if (singleDocValues == null)
            {
                return new AssertingSortedSetDocValues(@in, maxDoc);
            }
            else
            {
                SortedDocValues assertingDocValues = new AssertingSortedDocValues(singleDocValues, maxDoc);
                return DocValues.Singleton(assertingDocValues);
            }
        }

        public override int DocID()
        {
            AssertThread("Sorted set doc values", creationThread);
            return @in.DocID();
        }

        public override int NextDoc()
        {
            AssertThread("Sorted set doc values", creationThread);
            int docID = @in.NextDoc();
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            ordsRetrieved = 0;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted set doc values", creationThread);
            int docID = @in.Advance(target);
            lastDocID = docID;
            exists = docID != NO_MORE_DOCS;
            ordsRetrieved = 0;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            exists = @in.AdvanceExact(target);
            lastDocID = target;
            ordsRetrieved = 0;
            return exists;
        }

        public override long Cost()
        {
            AssertThread("Sorted set doc values", creationThread);
            long cost = @in.Cost();
            return cost;
        }

        public override long NextOrd()
        {
            AssertThread("Sorted set doc values", creationThread);
            ordsRetrieved++;
            long ord = @in.NextOrd();
            return ord;
        }

        public override int DocValueCount()
        {
            return @in.DocValueCount();
        }

        public override BytesRef LookupOrd(long ord)
        {
            AssertThread("Sorted set doc values", creationThread);
            BytesRef result = @in.LookupOrd(ord);
            return result;
        }

        public override long GetValueCount()
        {
            AssertThread("Sorted set doc values", creationThread);
            long valueCount = @in.GetValueCount();
            return valueCount;
        }

        public override long LookupTerm(BytesRef key)
        {
            AssertThread("Sorted set doc values", creationThread);
            long result = @in.LookupTerm(key);
            return result;
        }
    }

    /// <summary>
    /// Wraps a DocValuesSkipper but with additional asserts
    /// </summary>
    public class AssertingDocValuesSkipper : DocValuesSkipper
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly DocValuesSkipper @in;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public AssertingDocValuesSkipper(DocValuesSkipper @in)
        {
            this.@in = @in;
        }

        public override void Advance(int target)
        {
            AssertThread("Doc values skipper", creationThread);
            @in.Advance(target);
        }

        private bool Iterating()
        {
            return MaxDocID(0) != -1 && MinDocID(0) != -1 && MaxDocID(0) != DocIdSetIterator.NO_MORE_DOCS && MinDocID(0) != DocIdSetIterator.NO_MORE_DOCS;
        }

        public override int NumLevels()
        {
            AssertThread("Doc values skipper", creationThread);
            return @in.NumLevels();
        }

        public override int MinDocID(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels());
            int minDocID = @in.MinDocID(level);
            if (level > 0)
            {
            }

            return minDocID;
        }

        public override int MaxDocID(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels());
            int maxDocID = @in.MaxDocID(level);
            if (level > 0)
            {
            }

            return maxDocID;
        }

        public override long MinValue(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels());
            return @in.MinValue(level);
        }

        public override long MaxValue(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels());
            return @in.MaxValue(level);
        }

        public override int DocCount(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels());
            return @in.DocCount(level);
        }

        public override long MinValue()
        {
            AssertThread("Doc values skipper", creationThread);
            return @in.MinValue();
        }

        public override long MaxValue()
        {
            AssertThread("Doc values skipper", creationThread);
            return @in.MaxValue();
        }

        public override int DocCount()
        {
            AssertThread("Doc values skipper", creationThread);
            return @in.DocCount();
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues but with additional asserts
    /// </summary>
    public class AssertingPointValues : PointValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        private readonly PointValues @in;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public AssertingPointValues(PointValues @in, int maxDoc)
        {
            this.@in = @in;
            AssertStats(maxDoc);
        }

        public virtual PointValues GetWrapped()
        {
            return @in;
        }

        private void AssertStats(int maxDoc)
        {
        }

        public override Org.Apache.Lucene.Index.PointValues.PointTree GetPointTree()
        {
            AssertThread("Points", creationThread);
            return new AssertingPointTree(@in, @in.GetPointTree());
        }

        public override byte[] GetMinPackedValue()
        {
            AssertThread("Points", creationThread);
            return Objects.RequireNonNull(@in.GetMinPackedValue());
        }

        public override byte[] GetMaxPackedValue()
        {
            AssertThread("Points", creationThread);
            return Objects.RequireNonNull(@in.GetMaxPackedValue());
        }

        public override int GetNumDimensions()
        {
            AssertThread("Points", creationThread);
            return @in.GetNumDimensions();
        }

        public override int GetNumIndexDimensions()
        {
            AssertThread("Points", creationThread);
            return @in.GetNumIndexDimensions();
        }

        public override int GetBytesPerDimension()
        {
            AssertThread("Points", creationThread);
            return @in.GetBytesPerDimension();
        }

        public override long Size()
        {
            AssertThread("Points", creationThread);
            return @in.Count();
        }

        public override int GetDocCount()
        {
            AssertThread("Points", creationThread);
            return @in.GetDocCount();
        }
    }

    internal class AssertingPointTree : PointValues.PointTree
    {
        internal readonly PointValues pointValues;
        internal readonly PointValues.PointTree @in;
        internal AssertingPointTree(PointValues pointValues, PointValues.PointTree @in)
        {
            this.pointValues = pointValues;
            this.@in = @in;
        }

        public virtual PointValues.PointTree Clone()
        {
            return new AssertingPointTree(pointValues, @in.Clone());
        }

        public virtual bool MoveToChild()
        {
            return @in.MoveToChild();
        }

        public virtual bool MoveToSibling()
        {
            return @in.MoveToSibling();
        }

        public virtual bool MoveToParent()
        {
            return @in.MoveToParent();
        }

        public virtual byte[] GetMinPackedValue()
        {
            return @in.GetMinPackedValue();
        }

        public virtual byte[] GetMaxPackedValue()
        {
            return @in.GetMaxPackedValue();
        }

        public virtual long Size()
        {
            long size = @in.Count();
            return size;
        }

        public virtual void VisitDocIDs(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            @in.VisitDocIDs(new AssertingIntersectVisitor(pointValues.GetNumDimensions(), pointValues.GetNumIndexDimensions(), pointValues.GetBytesPerDimension(), visitor));
        }

        public virtual void VisitDocValues(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            @in.VisitDocValues(new AssertingIntersectVisitor(pointValues.GetNumDimensions(), pointValues.GetNumIndexDimensions(), pointValues.GetBytesPerDimension(), visitor));
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    /// <summary>
    /// Validates in the 1D case that all points are visited in order, and point values are in bounds
    /// of the last cell checked
    /// </summary>
    internal class AssertingIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        internal readonly Org.Apache.Lucene.Index.PointValues.IntersectVisitor @in;
        internal readonly int numDataDims;
        internal readonly int numIndexDims;
        internal readonly int bytesPerDim;
        internal readonly byte[] lastDocValue;
        internal readonly byte[] lastMinPackedValue;
        internal readonly byte[] lastMaxPackedValue;
        private Org.Apache.Lucene.Index.PointValues.Relation lastCompareResult;
        private int lastDocID = -1;
        private int docBudget;
        internal AssertingIntersectVisitor(int numDataDims, int numIndexDims, int bytesPerDim, Org.Apache.Lucene.Index.PointValues.IntersectVisitor @in)
        {
            this.@in = @in;
            this.numDataDims = numDataDims;
            this.numIndexDims = numIndexDims;
            this.bytesPerDim = bytesPerDim;
            lastMaxPackedValue = new byte[numDataDims * bytesPerDim];
            lastMinPackedValue = new byte[numDataDims * bytesPerDim];
            if (numDataDims == 1)
            {
                lastDocValue = new byte[bytesPerDim];
            }
            else
            {
                lastDocValue = null;
            }
        }

        public virtual void Visit(int docID)
        {
            @in.Visit(docID);
        }

        public virtual void Visit(int docID, byte[] packedValue)
        {
            if (lastCompareResult != null)
            {
                // This doc's packed value should be contained in the last cell passed to compare:
                for (int dim = 0; dim < numIndexDims; dim++)
                {
                }

                lastCompareResult = null;
            }

            if (numDataDims == 1)
            {
                int cmp = DummyArrays.CompareUnsigned(lastDocValue, 0, bytesPerDim, packedValue, 0, bytesPerDim);
                if (cmp < 0)
                {
                }
                else if (cmp == 0)
                {
                }
                else
                {
                }

                Array.Copy(packedValue, 0, lastDocValue, 0, bytesPerDim);
                lastDocID = docID;
            }

            @in.Visit(docID, packedValue);
        }

        public virtual void Grow(int count)
        {
            @in.Grow(count);
            docBudget = count;
        }

        public virtual Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            for (int dim = 0; dim < numIndexDims; dim++)
            {
            }

            Array.Copy(maxPackedValue, 0, lastMaxPackedValue, 0, numIndexDims * bytesPerDim);
            Array.Copy(minPackedValue, 0, lastMinPackedValue, 0, numIndexDims * bytesPerDim);
            lastCompareResult = @in.Compare(minPackedValue, maxPackedValue);
            return lastCompareResult;
        }
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        NumericDocValues dv = base.GetNumericDocValues(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (dv != null)
        {
            return new AssertingNumericDocValues(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        BinaryDocValues dv = base.GetBinaryDocValues(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (dv != null)
        {
            return new AssertingBinaryDocValues(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        SortedDocValues dv = base.GetSortedDocValues(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (dv != null)
        {
            return new AssertingSortedDocValues(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        SortedNumericDocValues dv = base.GetSortedNumericDocValues(field);
        if (dv != null)
        {
            return AssertingSortedNumericDocValues.Create(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        SortedSetDocValues dv = base.GetSortedSetDocValues(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (dv != null)
        {
            return new AssertingSortedSetDocValues(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        DocValuesSkipper skipper = base.GetDocValuesSkipper(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (skipper != null)
        {
            return new AssertingDocValuesSkipper(skipper);
        }
        else
        {
            return null;
        }
    }

    public override NumericDocValues GetNormValues(string field)
    {
        NumericDocValues dv = base.GetNormValues(field);
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (dv != null)
        {
            return new AssertingNumericDocValues(dv, MaxDoc());
        }
        else
        {
            return null;
        }
    }

    public override PointValues GetPointValues(string field)
    {
        PointValues values = @in.GetPointValues(field);
        if (values == null)
        {
            return null;
        }

        return new AssertingPointValues(values, MaxDoc());
    }

    /// <summary>
    /// Wraps a Bits but with additional asserts
    /// </summary>
    public class AssertingBits : Bits
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread();
        internal readonly Bits @in;
        public AssertingBits(Bits @in)
        {
            this.@in = @in;
        }

        public virtual bool Get(int index)
        {
            AssertThread("Bits", creationThread);
            return @in[index];
        }

        public virtual int Length()
        {
            AssertThread("Bits", creationThread);
            return @in.Length();
        }
    }

    public override Bits GetLiveDocs()
    {
        Bits liveDocs = base.GetLiveDocs();
        if (liveDocs != null)
        {
            liveDocs = new AssertingBits(liveDocs);
        }
        else
        {
        }

        return liveDocs;
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }
}
