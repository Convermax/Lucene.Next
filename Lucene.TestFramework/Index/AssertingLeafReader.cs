using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Util;
using Lucene.Util.Automaton;
using static Lucene.Index.PointValues;

namespace Lucene.Tests.Index;

public class AssertingLeafReader : FilterLeafReader
{
    private static void AssertThread(string @object, ThreadWrapper creationThread)
    {
        if (creationThread != Thread.CurrentThread)
        {
            throw new InvalidOperationException(@object + " are only supposed to be consumed in " + "the thread in which they have been acquired. But was acquired in " + creationThread + " and consumed in " + JavaText.Format(Thread.CurrentThread) + ".");
        }
    }

    public AssertingLeafReader(LeafReader @in) : base(@in)
    {
        // check some basic reader sanity
        if (Asserts.Enabled && !(@in.MaxDoc >= 0))
            throw new InvalidOperationException("@in.MaxDoc()>=0");
        if (Asserts.Enabled && !(@in.NumDocs <= @in.MaxDoc))
            throw new InvalidOperationException("@in.NumDocs()<=@in.MaxDoc()");
        if (Asserts.Enabled && !(@in.NumDeletedDocs + @in.NumDocs == @in.MaxDoc))
            throw new InvalidOperationException("@in.NumDeletedDocs()+@in.NumDocs()==@in.MaxDoc()");
        if (Asserts.Enabled && !(!@in.HasDeletions || @in.NumDeletedDocs > 0 && @in.NumDocs < @in.MaxDoc))
            throw new InvalidOperationException("!@in.HasDeletions()||@in.NumDeletedDocs()>0&&@in.NumDocs()<@in.MaxDoc()");
        ICacheHelper coreCacheHelper = @in.CoreCacheHelper;
        if (coreCacheHelper != null)
        {
            coreCacheHelper.AddClosedListener((cacheKey) =>
            {
                object expectedKey = coreCacheHelper.Key;
                if (Asserts.Enabled && !(expectedKey == cacheKey))
                    throw new InvalidOperationException("Core closed listener called on a different key " + expectedKey + " <> " + cacheKey);
            });
        }

        ICacheHelper readerCacheHelper = @in.ReaderCacheHelper;
        if (readerCacheHelper != null)
        {
            readerCacheHelper.AddClosedListener((cacheKey) =>
            {
                object expectedKey = readerCacheHelper.Key;
                if (Asserts.Enabled && !(expectedKey == cacheKey))
                    throw new InvalidOperationException("Core closed listener called on a different key " + expectedKey + " <> " + cacheKey);
            });
        }
    }

    public override Terms GetTerms(string field)
    {
        Terms terms = base.GetTerms(field);
        return terms == null ? null : new AssertingTerms(terms);
    }

    public override TermVectors GetTermVectors()
    {
        return new AssertingTermVectors(base.GetTermVectors());
    }

    public override StoredFields GetStoredFields()
    {
        return new AssertingStoredFields(base.GetStoredFields());
    }

    /// <summary>
    /// Wraps a StoredFields but with additional asserts
    /// </summary>
    public class AssertingStoredFields : StoredFields
    {
        private readonly StoredFields @in;
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        public AssertingStoredFields(StoredFields @in)
        {
            this.@in = @in;
        }

        public override void Prefetch(int docID)
        {
            AssertThread("StoredFields", creationThread);
            @in.Prefetch(docID);
        }

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            AssertThread("StoredFields", creationThread);
            @in.VisitDocument(docID, visitor);
        }
    }

    /// <summary>
    /// Wraps a TermVectors but with additional asserts
    /// </summary>
    public class AssertingTermVectors : TermVectors
    {
        private readonly TermVectors @in;
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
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
    public class AssertingFields : FilterLeafReader.FilterFields
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        public AssertingFields(Fields @in) : base(@in)
        {
        }

        public override IEnumerator<string> GetEnumerator()
        {
            AssertThread("Fields", creationThread);
            IEnumerator<string> iterator = base.GetEnumerator();
            if (Asserts.Enabled && !(iterator != null))
                throw new InvalidOperationException("iterator!=null");
            return iterator;
        }

        public override Terms GetTerms(string field)
        {
            AssertThread("Fields", creationThread);
            Terms terms = base.GetTerms(field);
            return terms == null ? null : new AssertingTerms(terms);
        }
    }

    /// <summary>
    /// Wraps a Terms but with additional asserts
    /// </summary>
    public class AssertingTerms : FilterLeafReader.FilterTerms
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        public AssertingTerms(Terms @in) : base(@in)
        {
        }

        public override TermsEnum Intersect(CompiledAutomaton automaton, BytesRef bytes)
        {
            AssertThread("Terms", creationThread);
            TermsEnum termsEnum = @in.Intersect(automaton, bytes);
            if (Asserts.Enabled && !(termsEnum != null))
                throw new InvalidOperationException("termsEnum!=null");
            if (Asserts.Enabled && !(bytes == null || bytes.IsValid()))
                throw new InvalidOperationException("bytes==null||bytes.IsValid()");
            return new AssertingTermsEnum(termsEnum, HasFreqs);
        }

        public override TermsEnum Intersect(CompiledAutomaton automaton, BytesRef bytes, QueryTimeout queryTimeout)
        {
            AssertThread("Terms", creationThread);
            TermsEnum termsEnum = @in.Intersect(automaton, bytes, queryTimeout);
            if (Asserts.Enabled && !(termsEnum != null))
                throw new InvalidOperationException("termsEnum!=null");
            if (Asserts.Enabled && !(bytes == null || bytes.IsValid()))
                throw new InvalidOperationException("bytes==null||bytes.IsValid()");
            return new AssertingTermsEnum(termsEnum, HasFreqs);
        }

        public override BytesRef Min
        {
            get
            {
                AssertThread("Terms", creationThread);
                BytesRef v = @in.Min;
                if (Asserts.Enabled && !(v == null || v.IsValid()))
                    throw new InvalidOperationException("v==null||v.IsValid()");
                return v;
            }
        }

        public override BytesRef Max
        {
            get
            {
                AssertThread("Terms", creationThread);
                BytesRef v = @in.Max;
                if (Asserts.Enabled && !(v == null || v.IsValid()))
                    throw new InvalidOperationException("v==null||v.IsValid()");
                return v;
            }
        }

        public override int DocCount
        {
            get
            {
                AssertThread("Terms", creationThread);
                int docCount = @in.DocCount;
                if (Asserts.Enabled && !(docCount > 0))
                    throw new InvalidOperationException("docCount>0");
                return docCount;
            }
        }

        public override long SumDocFreq
        {
            get
            {
                AssertThread("Terms", creationThread);
                long sumDf = @in.SumDocFreq;
                if (Asserts.Enabled && !(sumDf >= DocCount))
                    throw new InvalidOperationException("sumDf>=GetDocCount()");
                return sumDf;
            }
        }

        public override long SumTotalTermFreq
        {
            get
            {
                AssertThread("Terms", creationThread);
                long sumTtf = @in.SumTotalTermFreq;
                if (HasFreqs == false)
                {
                    if (Asserts.Enabled && !(sumTtf == @in.SumDocFreq))
                        throw new InvalidOperationException("sumTtf==@in.GetSumDocFreq()");
                }

                if (Asserts.Enabled && !(sumTtf >= SumDocFreq))
                    throw new InvalidOperationException("sumTtf>=GetSumDocFreq()");
                return sumTtf;
            }
        }

        public override TermsEnum GetIterator()
        {
            AssertThread("Terms", creationThread);
            TermsEnum termsEnum = base.GetIterator();
            if (Asserts.Enabled && !(termsEnum != null))
                throw new InvalidOperationException("termsEnum!=null");
            return new AssertingTermsEnum(termsEnum, HasFreqs);
        }

        public override string ToString()
        {
            return "AssertingTerms(" + @in + ")";
        }
    }

    internal static readonly VirtualMethod<TermsEnum> SeekExact = new VirtualMethod<TermsEnum>(typeof(TermsEnum), "SeekExact", typeof(BytesRef));
    internal class AssertingTermsEnum : FilterLeafReader.FilterTermsEnum
    {
        private readonly ThreadWrapper creationThread = ThreadWrapper.Create(Thread.CurrentThread);
        private enum State
        {
            Initial,
            Positioned,
            Unpositioned,
            TwoPhaseSeeking
        }

        private State state = State.Initial;
        private readonly bool delegateOverridesSeekExact;
        private readonly bool hasFreqs;
        public AssertingTermsEnum(TermsEnum @in, bool hasFreqs) : base(@in)
        {
            delegateOverridesSeekExact = AssertingLeafReader.SeekExact.IsOverriddenAsOf(@in.GetType());
            this.hasFreqs = hasFreqs;
        }

        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state == State.Positioned))
                throw new InvalidOperationException("docs(...) called on unpositioned TermsEnum");
            // reuse if the codec reused
            PostingsEnum actualReuse;
            if (reuse is AssertingPostingsEnum)
            {
                actualReuse = ((AssertingPostingsEnum)reuse).Unwrap();
            }
            else
            {
                actualReuse = null;
            }

            PostingsEnum docs = base.GetPostings(actualReuse, flags);
            if (Asserts.Enabled && !(docs != null))
                throw new InvalidOperationException("docs!=null");
            if (docs == actualReuse)
            {
                // codec reused, reset asserting state
                ((AssertingPostingsEnum)reuse).Reset();
                return reuse;
            }
            else
            {
                return new AssertingPostingsEnum(docs);
            }
        }

        public override ImpactsEnum GetImpacts(int flags)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state == State.Positioned))
                throw new InvalidOperationException("docs(...) called on unpositioned TermsEnum");
            if (Asserts.Enabled && !((flags & PostingsEnum.Freqs) != 0))
                throw new InvalidOperationException("Freqs should be requested on impacts");
            return new AssertingImpactsEnum(base.GetImpacts(flags));
        }

        // TODO: we should separately track if we are 'at the end' ?
        // someone should not call next() after it returns null!!!!
        public override BytesRef Next()
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state == State.Initial || state == State.Positioned))
                throw new InvalidOperationException("next() called on unpositioned TermsEnum");
            BytesRef result = base.Next();
            if (result == null)
            {
                state = State.Unpositioned;
            }
            else
            {
                if (Asserts.Enabled && !result.IsValid())
                    throw new InvalidOperationException("result.IsValid()");
                state = State.Positioned;
            }

            return result;
        }

        public override long Ord
        {
            get
            {
                AssertThread("Terms enums", creationThread);
                if (Asserts.Enabled && !(state == State.Positioned))
                    throw new InvalidOperationException("ord() called on unpositioned TermsEnum");
                return base.Ord;
            }
        }

        public override int DocFreq
        {
            get
            {
                AssertThread("Terms enums", creationThread);
                if (Asserts.Enabled && !(state == State.Positioned))
                    throw new InvalidOperationException("docFreq() called on unpositioned TermsEnum");
                int df = base.DocFreq;
                if (Asserts.Enabled && !(df > 0))
                    throw new InvalidOperationException("df>0");
                return df;
            }
        }

        public override long TotalTermFreq
        {
            get
            {
                AssertThread("Terms enums", creationThread);
                if (Asserts.Enabled && !(state == State.Positioned))
                    throw new InvalidOperationException("totalTermFreq() called on unpositioned TermsEnum");
                long ttf = base.TotalTermFreq;
                if (hasFreqs)
                {
                    if (Asserts.Enabled && !(ttf >= DocFreq))
                        throw new InvalidOperationException("ttf>=DocFreq()");
                }
                else
                {
                    if (Asserts.Enabled && !(ttf == DocFreq))
                        throw new InvalidOperationException("ttf==DocFreq()");
                }

                return ttf;
            }
        }

        public override BytesRef Term
        {
            get
            {
                AssertThread("Terms enums", creationThread);
                if (Asserts.Enabled && !(state == State.Positioned))
                    throw new InvalidOperationException("term() called on unpositioned TermsEnum");
                BytesRef ret = base.Term;
                if (Asserts.Enabled && !(ret == null || ret.IsValid()))
                    throw new InvalidOperationException("ret==null||ret.IsValid()");
                return ret;
            }
        }

        public override void SeekExact(long ord)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state != State.TwoPhaseSeeking))
                throw new InvalidOperationException("Unfinished two-phase seeking");
            base.SeekExact(ord);
            state = State.Positioned;
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef term)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state != State.TwoPhaseSeeking))
                throw new InvalidOperationException("Unfinished two-phase seeking");
            if (Asserts.Enabled && !term.IsValid())
                throw new InvalidOperationException("term.IsValid()");
            TermsEnum.SeekStatus result = base.SeekCeil(term);
            if (result == SeekStatus.End)
            {
                state = State.Unpositioned;
            }
            else
            {
                state = State.Positioned;
            }

            return result;
        }

        public override bool SeekExact(BytesRef text)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state != State.TwoPhaseSeeking))
                throw new InvalidOperationException("Unfinished two-phase seeking");
            if (Asserts.Enabled && !text.IsValid())
                throw new InvalidOperationException("text.IsValid()");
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
                state = State.Positioned;
            }
            else
            {
                state = State.Unpositioned;
            }

            return result;
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state != State.TwoPhaseSeeking))
                throw new InvalidOperationException("Unfinished two-phase seeking");
            if (Asserts.Enabled && !text.IsValid())
                throw new InvalidOperationException("text.IsValid()");
            IOBooleanSupplier @in = this.@in.PrepareSeekExact(text);
            if (@in == null)
            {
                return null;
            }

            state = State.TwoPhaseSeeking;
            return IOBooleanSupplier.ToSupplier(() =>
            {
                bool exists = @in.Get();
                if (exists)
                {
                    state = State.Positioned;
                }
                else
                {
                    state = State.Unpositioned;
                }

                return exists;
            });
        }

        public override TermState GetTermState()
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(state == State.Positioned))
                throw new InvalidOperationException("termState() called on unpositioned TermsEnum");
            return @in.GetTermState();
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            AssertThread("Terms enums", creationThread);
            if (Asserts.Enabled && !(this.state != State.TwoPhaseSeeking))
                throw new InvalidOperationException("Unfinished two-phase seeking");
            if (Asserts.Enabled && !term.IsValid())
                throw new InvalidOperationException("term.IsValid()");
            @in.SeekExact(term, state);
            this.state = State.Positioned;
        }

        public override string ToString()
        {
            return "AssertingTermsEnum(" + @in + ")";
        }

        internal virtual void Reset()
        {
            state = State.Initial;
        }
    }

    internal enum DocsEnumState
    {
        Start,
        Iterating,
        Finished
    }

    /// <summary>
    /// Wraps a docsenum with additional checks
    /// </summary>
    public class AssertingPostingsEnum : FilterPostingsEnum
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private DocsEnumState state = DocsEnumState.Start;
        internal int positionCount = 0;
        internal int positionMax = 0;
        private int doc;
        public AssertingPostingsEnum(PostingsEnum @in) : base(@in)
        {
            this.doc = @in.DocID;
        }

        public override int NextDoc()
        {
            AssertThread("Docs enums", creationThread);
            if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS");
            int nextDoc = base.NextDoc();
            if (Asserts.Enabled && !(nextDoc > doc))
                throw new InvalidOperationException("backwards nextDoc from " + doc + " to " + nextDoc + " " + @in);
            if (nextDoc == DocIdSetIterator.NoMoreDocs)
            {
                state = DocsEnumState.Finished;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.Iterating;
                positionMax = base.Freq;
            }

            positionCount = 0;
            if (Asserts.Enabled && !(base.DocID == nextDoc))
                throw new InvalidOperationException("base.DocID()==nextDoc");
            return doc = nextDoc;
        }

        public override int Advance(int target)
        {
            AssertThread("Docs enums", creationThread);
            if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(target > doc))
                throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + doc);
            int advanced = base.Advance(target);
            if (Asserts.Enabled && !(advanced >= target))
                throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced);
            if (advanced == DocIdSetIterator.NoMoreDocs)
            {
                state = DocsEnumState.Finished;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.Iterating;
                positionMax = base.Freq;
            }

            positionCount = 0;
            if (Asserts.Enabled && !(base.DocID == advanced))
                throw new InvalidOperationException("base.DocID()==advanced");
            return doc = advanced;
        }

        public override int DocID
        {
            get
            {
                AssertThread("Docs enums", creationThread);
                if (Asserts.Enabled && !(doc == base.DocID))
                    throw new InvalidOperationException(" invalid docID() in " + @in.GetType() + " " + base.DocID + " instead of " + doc);
                return doc;
            }
        }

        public override int Freq
        {
            get
            {
                AssertThread("Docs enums", creationThread);
                if (Asserts.Enabled && !(state != DocsEnumState.Start))
                    throw new InvalidOperationException("freq() called before nextDoc()/advance()");
                if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                    throw new InvalidOperationException("freq() called after NO_MORE_DOCS");
                int freq = base.Freq;
                if (Asserts.Enabled && !(freq > 0))
                    throw new InvalidOperationException("freq>0");
                return freq;
            }
        }

        public override int NextPosition()
        {
            if (Asserts.Enabled && !(state != DocsEnumState.Start))
                throw new InvalidOperationException("nextPosition() called before nextDoc()/advance()");
            if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                throw new InvalidOperationException("nextPosition() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(positionCount < positionMax))
                throw new InvalidOperationException("nextPosition() called more than freq() times!");
            int position = base.NextPosition();
            if (Asserts.Enabled && !(position >= 0 || position == -1))
                throw new InvalidOperationException("invalid position: " + position);
            positionCount++;
            return position;
        }

        public override int StartOffset
        {
            get
            {
                if (Asserts.Enabled && !(state != DocsEnumState.Start))
                    throw new InvalidOperationException("startOffset() called before nextDoc()/advance()");
                if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                    throw new InvalidOperationException("startOffset() called after NO_MORE_DOCS");
                if (Asserts.Enabled && !(positionCount > 0))
                    throw new InvalidOperationException("startOffset() called before nextPosition()!");
                return base.StartOffset;
            }
        }

        public override int EndOffset
        {
            get
            {
                if (Asserts.Enabled && !(state != DocsEnumState.Start))
                    throw new InvalidOperationException("endOffset() called before nextDoc()/advance()");
                if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                    throw new InvalidOperationException("endOffset() called after NO_MORE_DOCS");
                if (Asserts.Enabled && !(positionCount > 0))
                    throw new InvalidOperationException("endOffset() called before nextPosition()!");
                return base.EndOffset;
            }
        }

        public override BytesRef GetPayload()
        {
            if (Asserts.Enabled && !(state != DocsEnumState.Start))
                throw new InvalidOperationException("getPayload() called before nextDoc()/advance()");
            if (Asserts.Enabled && !(state != DocsEnumState.Finished))
                throw new InvalidOperationException("getPayload() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(positionCount > 0))
                throw new InvalidOperationException("getPayload() called before nextPosition()!");
            BytesRef payload = base.GetPayload();
            if (Asserts.Enabled && !(payload == null || payload.Length > 0))
                throw new InvalidOperationException("getPayload() returned payload with invalid length!");
            return payload;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Docs enums", creationThread);
            if (Asserts.Enabled && !(state != DocsEnumState.Start))
                throw new InvalidOperationException("intoBitSet() called before nextDoc()/advance()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(@in.DocID >= upTo))
                throw new InvalidOperationException("@in.DocID()>=upTo");
            if (Asserts.Enabled && !(@in.DocID >= doc))
                throw new InvalidOperationException("@in.DocID()>=doc");
            doc = @in.DocID;
            if (doc == DocIdSetIterator.NoMoreDocs)
            {
                state = DocsEnumState.Finished;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.Iterating;
                positionMax = base.Freq;
            }

            positionCount = 0;
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Docs enums", creationThread);
                if (Asserts.Enabled && !(state != DocsEnumState.Start))
                    throw new InvalidOperationException("intoBitSet() called before nextDoc()/advance()");
                int startDocID = @in.DocID;
                int endDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(@in.DocID == startDocID))
                    throw new InvalidOperationException("iterator changed docID while running docIDRunEnd()");
                if (Asserts.Enabled && !(endDocID > startDocID))
                    throw new InvalidOperationException("endDocID>startDocID");
                return endDocID;
            }
        }

        public override void NextPostings(int upTo, DocAndFloatFeatureBuffer buffer)
        {
            if (Asserts.Enabled && !(state != DocsEnumState.Start))
                throw new InvalidOperationException("nextPostings() called before nextDoc()/advance()");
            @in.NextPostings(upTo, buffer);
            doc = @in.DocID;
            if (doc == DocIdSetIterator.NoMoreDocs)
            {
                state = DocsEnumState.Finished;
                positionMax = 0;
            }
            else
            {
                state = DocsEnumState.Iterating;
                positionMax = base.Freq;
            }
        }

        internal virtual void Reset()
        {
            state = DocsEnumState.Start;
            doc = @in.DocID;
            positionCount = positionMax = 0;
        }
    }

    /// <summary>
    /// Wraps a {@link ImpactsEnum} with additional checks
    /// </summary>
    public class AssertingImpactsEnum : ImpactsEnum
    {
        private static readonly IIndexPackageAccess IndexPackageAccess = TestSecrets.IndexPackageAccess;
        private readonly AssertingPostingsEnum assertingPostings;
        private readonly ImpactsEnum @in;
        internal int lastShallowTarget = -1;
        internal AssertingImpactsEnum(ImpactsEnum impacts)
        {
            @in = impacts;
            // inherit checks from AssertingPostingsEnum
            assertingPostings = new AssertingPostingsEnum(impacts);
        }

        public override void AdvanceShallow(int target)
        {
            if (Asserts.Enabled && !(target >= lastShallowTarget))
                throw new InvalidOperationException("called on decreasing targets: target = " + target + " < last target = " + lastShallowTarget);
            if (Asserts.Enabled && !(target >= DocID))
                throw new InvalidOperationException("target = " + target + " < docID = " + DocID);
            lastShallowTarget = target;
            @in.AdvanceShallow(target);
        }

        public override Impacts GetImpacts()
        {
            if (Asserts.Enabled && !(DocID >= 0 || lastShallowTarget >= 0))
                throw new InvalidOperationException("Cannot get impacts until the iterator is positioned or advanceShallow has been called");
            Impacts impacts = @in.GetImpacts();
            IndexPackageAccess.CheckImpacts(impacts, Math.Max(DocID, lastShallowTarget));
            return new AssertingImpacts(impacts, this);
        }

        public override int Freq => assertingPostings.Freq;

        public override int NextPosition()
        {
            return assertingPostings.NextPosition();
        }

        public override int StartOffset => assertingPostings.StartOffset;

        public override int EndOffset => assertingPostings.EndOffset;

        public override BytesRef GetPayload()
        {
            return assertingPostings.GetPayload();
        }

        public override int DocID => assertingPostings.DocID;

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(DocID + 1 >= lastShallowTarget))
                throw new InvalidOperationException("target = " + (DocID + 1) + " < last shallow target = " + lastShallowTarget);
            return assertingPostings.NextDoc();
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(target >= lastShallowTarget))
                throw new InvalidOperationException("target = " + target + " < last shallow target = " + lastShallowTarget);
            return assertingPostings.Advance(target);
        }

        public override long Cost => assertingPostings.Cost;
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
            validFor = Math.Max(impactsEnum.DocID, impactsEnum.lastShallowTarget);
        }

        public override int NumLevels
        {
            get
            {
                if (Asserts.Enabled && !(validFor == Math.Max(impactsEnum.DocID, impactsEnum.lastShallowTarget)))
                    throw new InvalidOperationException("Cannot reuse impacts after advancing the iterator");
                return @in.NumLevels;
            }
        }

        public override int GetDocIdUpTo(int level)
        {
            if (Asserts.Enabled && !(validFor == Math.Max(impactsEnum.DocID, impactsEnum.lastShallowTarget)))
                throw new InvalidOperationException("Cannot reuse impacts after advancing the iterator");
            return @in.GetDocIdUpTo(level);
        }

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            if (Asserts.Enabled && !(validFor == Math.Max(impactsEnum.DocID, impactsEnum.lastShallowTarget)))
                throw new InvalidOperationException("Cannot reuse impacts after advancing the iterator");
            FreqAndNormBuffer impacts = @in.GetImpacts(level);
            if (Asserts.Enabled && !(impacts.Size > 0))
                throw new InvalidOperationException("impacts.size>0");
            return impacts;
        }
    }

    /// <summary>
    /// Wraps a NumericDocValues but with additional asserts
    /// </summary>
    public class AssertingNumericDocValues : NumericDocValues
    {
        private readonly ThreadWrapper creationThread = ThreadWrapper.Create(Thread.CurrentThread);
        private readonly NumericDocValues @in;
        private readonly int maxDoc;
        private int lastDocID = -1;
        private bool exists;
        public AssertingNumericDocValues(NumericDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            // should start unpositioned:
            if (Asserts.Enabled && !(@in.DocID == -1))
                throw new InvalidOperationException("@in.DocID()==-1");
        }

        public override int DocID
        {
            get
            {
                AssertThread("Numeric doc values", creationThread);
                return @in.DocID;
            }
        }

        public override int NextDoc()
        {
            AssertThread("Numeric doc values", creationThread);
            int docID = @in.NextDoc();
            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target > @in.DocID))
                throw new InvalidOperationException("target>@in.DocID()");
            int docID = @in.Advance(target);
            if (Asserts.Enabled && !(docID >= target))
                throw new InvalidOperationException("docID>=target");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Numeric doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target >= @in.DocID))
                throw new InvalidOperationException("target>=@in.DocID()");
            if (Asserts.Enabled && !(target < maxDoc))
                throw new InvalidOperationException("target<maxDoc");
            exists = @in.AdvanceExact(target);
            if (Asserts.Enabled && !(@in.DocID == target))
                throw new InvalidOperationException("@in.DocID()==target");
            lastDocID = target;
            return exists;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Numeric doc values", creationThread);
            if (Asserts.Enabled && !(exists || DocID == NoMoreDocs))
                throw new InvalidOperationException("exists||DocID()==NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
            lastDocID = DocID;
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            AssertThread("Numeric doc values", creationThread);
            if (Asserts.Enabled && !(fromDoc >= 0))
                throw new InvalidOperationException("fromDoc>=0");
            if (Asserts.Enabled && !(fromDoc <= toDoc))
                throw new InvalidOperationException("fromDoc<=toDoc");
            if (Asserts.Enabled && !(toDoc <= maxDoc))
                throw new InvalidOperationException("toDoc<=maxDoc");
            base.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Numeric doc values", creationThread);
                if (Asserts.Enabled && !(DocID != -1))
                    throw new InvalidOperationException("DocID()!=-1");
                if (Asserts.Enabled && !(DocID != DocIdSetIterator.NoMoreDocs))
                    throw new InvalidOperationException("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int nextNonMatchingDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(nextNonMatchingDocID > DocID))
                    throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
                return nextNonMatchingDocID;
            }
        }

        public override long Cost
        {
            get
            {
                AssertThread("Numeric doc values", creationThread);
                long cost = @in.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
        }

        public override long LongValue
        {
            get
            {
                AssertThread("Numeric doc values", creationThread);
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                return @in.LongValue;
            }
        }

        public override void LongValues(int size, int[] docs, long[] values, long defaultValue)
        {
            AssertThread("Numeric doc values", creationThread);
            if (Asserts.Enabled && !(size >= 0))
                throw new InvalidOperationException("size>=0");
            if (Asserts.Enabled && !(size == 0 || docs[0] >= DocID))
                throw new InvalidOperationException("size==0||docs[0]>=DocID()");
            if (Asserts.Enabled && !(size == 0 || docs[0] >= 0))
                throw new InvalidOperationException("size==0||docs[0]>=0");
            for (int i = 1; i < size; ++i)
            {
                if (Asserts.Enabled && !(docs[i] > docs[i - 1]))
                    throw new InvalidOperationException("docs[i]>docs[i-1]");
            }

            if (Asserts.Enabled && !(size == 0 || docs[size - 1] < maxDoc))
                throw new InvalidOperationException("size==0||docs[size-1]<maxDoc");
            int expectedDocIdOnReturn = size == 0 ? DocID : docs[size - 1];
            base.LongValues(size, docs, values, defaultValue);
            lastDocID = @in.DocID;
            if (Asserts.Enabled && !(lastDocID == expectedDocIdOnReturn))
                throw new InvalidOperationException("lastDocID==expectedDocIdOnReturn");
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
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private readonly BinaryDocValues @in;
        private readonly int maxDoc;
        private int lastDocID = -1;
        private bool exists;
        public AssertingBinaryDocValues(BinaryDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            // should start unpositioned:
            if (Asserts.Enabled && !(@in.DocID == -1))
                throw new InvalidOperationException("@in.DocID()==-1");
        }

        public override int DocID
        {
            get
            {
                AssertThread("Binary doc values", creationThread);
                return @in.DocID;
            }
        }

        public override int NextDoc()
        {
            AssertThread("Binary doc values", creationThread);
            int docID = @in.NextDoc();
            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Binary doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target > @in.DocID))
                throw new InvalidOperationException("target>@in.DocID()");
            int docID = @in.Advance(target);
            if (Asserts.Enabled && !(docID >= target))
                throw new InvalidOperationException("docID>=target");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Binary doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target >= @in.DocID))
                throw new InvalidOperationException("target>=@in.DocID()");
            if (Asserts.Enabled && !(target < maxDoc))
                throw new InvalidOperationException("target<maxDoc");
            exists = @in.AdvanceExact(target);
            if (Asserts.Enabled && !(@in.DocID == target))
                throw new InvalidOperationException("@in.DocID()==target");
            lastDocID = target;
            return exists;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Binary doc values", creationThread);
            if (Asserts.Enabled && !(exists || DocID == NoMoreDocs))
                throw new InvalidOperationException("exists||DocID()==NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
            lastDocID = DocID;
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Binary doc values", creationThread);
                if (Asserts.Enabled && !(DocID != -1))
                    throw new InvalidOperationException("DocID()!=-1");
                if (Asserts.Enabled && !(DocID != DocIdSetIterator.NoMoreDocs))
                    throw new InvalidOperationException("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int nextNonMatchingDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(nextNonMatchingDocID > DocID))
                    throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
                return nextNonMatchingDocID;
            }
        }

        public override long Cost
        {
            get
            {
                AssertThread("Binary doc values", creationThread);
                long cost = @in.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
        }

        public override BytesRef BinaryValue
        {
            get
            {
                AssertThread("Binary doc values", creationThread);
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                return @in.BinaryValue;
            }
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
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private readonly SortedDocValues @in;
        private readonly int maxDoc;
        private readonly int valueCount;
        private int lastDocID = -1;
        private bool exists;
        public AssertingSortedDocValues(SortedDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.valueCount = @in.ValueCount;
            if (Asserts.Enabled && !(valueCount >= 0 && valueCount <= maxDoc))
                throw new InvalidOperationException("valueCount>=0&&valueCount<=maxDoc");
        }

        public override int DocID
        {
            get
            {
                AssertThread("Sorted doc values", creationThread);
                return @in.DocID;
            }
        }

        public override int NextDoc()
        {
            AssertThread("Sorted doc values", creationThread);
            int docID = @in.NextDoc();
            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target > @in.DocID))
                throw new InvalidOperationException("target>@in.DocID()");
            int docID = @in.Advance(target);
            if (Asserts.Enabled && !(docID >= target))
                throw new InvalidOperationException("docID>=target");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Sorted doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target >= @in.DocID))
                throw new InvalidOperationException("target>=@in.DocID()");
            if (Asserts.Enabled && !(target < maxDoc))
                throw new InvalidOperationException("target<maxDoc");
            exists = @in.AdvanceExact(target);
            if (Asserts.Enabled && !(@in.DocID == target))
                throw new InvalidOperationException("@in.DocID()==target");
            lastDocID = target;
            return exists;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Sorted doc values", creationThread);
            if (Asserts.Enabled && !(exists || DocID == NoMoreDocs))
                throw new InvalidOperationException("exists||DocID()==NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
            lastDocID = DocID;
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Sorted doc values", creationThread);
                if (Asserts.Enabled && !(DocID != -1))
                    throw new InvalidOperationException("DocID()!=-1");
                if (Asserts.Enabled && !(DocID != DocIdSetIterator.NoMoreDocs))
                    throw new InvalidOperationException("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int nextNonMatchingDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(nextNonMatchingDocID > DocID))
                    throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
                return nextNonMatchingDocID;
            }
        }

        public override long Cost
        {
            get
            {
                AssertThread("Sorted doc values", creationThread);
                long cost = @in.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
        }

        public override int OrdValue
        {
            get
            {
                AssertThread("Sorted doc values", creationThread);
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int ord = @in.OrdValue;
                if (Asserts.Enabled && !(ord >= -1 && ord < valueCount))
                    throw new InvalidOperationException("ord>=-1&&ord<valueCount");
                return ord;
            }
        }

        public override BytesRef LookupOrd(int ord)
        {
            AssertThread("Sorted doc values", creationThread);
            if (Asserts.Enabled && !(ord >= 0 && ord < valueCount))
                throw new InvalidOperationException("ord>=0&&ord<valueCount");
            BytesRef result = @in.LookupOrd(ord);
            if (Asserts.Enabled && !result.IsValid())
                throw new InvalidOperationException("result.IsValid()");
            return result;
        }

        public override int ValueCount
        {
            get
            {
                AssertThread("Sorted doc values", creationThread);
                int valueCount = @in.ValueCount;
                // should not change
                if (Asserts.Enabled && !(valueCount == this.valueCount))
                    throw new InvalidOperationException("valueCount==this.valueCount");
                return valueCount;
            }
        }

        public override int LookupTerm(BytesRef key)
        {
            AssertThread("Sorted doc values", creationThread);
            if (Asserts.Enabled && !key.IsValid())
                throw new InvalidOperationException("key.IsValid()");
            int result = @in.LookupTerm(key);
            if (Asserts.Enabled && !(result < valueCount))
                throw new InvalidOperationException("result<valueCount");
            if (Asserts.Enabled && !key.IsValid())
                throw new InvalidOperationException("key.IsValid()");
            return result;
        }
    }

    /// <summary>
    /// Wraps a SortedNumericDocValues but with additional asserts
    /// </summary>
    public class AssertingSortedNumericDocValues : SortedNumericDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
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

        public override int DocID => @in.DocID;

        public override int NextDoc()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            int docID = @in.NextDoc();
            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            lastDocID = docID;
            valueUpto = 0;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target > @in.DocID))
                throw new InvalidOperationException("target>@in.DocID()");
            int docID = @in.Advance(target);
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            if (Asserts.Enabled && !(docID >= target))
                throw new InvalidOperationException("docID>=target");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            lastDocID = docID;
            valueUpto = 0;
            exists = docID != NoMoreDocs;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target >= @in.DocID))
                throw new InvalidOperationException("target>=@in.DocID()");
            if (Asserts.Enabled && !(target < maxDoc))
                throw new InvalidOperationException("target<maxDoc");
            exists = @in.AdvanceExact(target);
            if (Asserts.Enabled && !(@in.DocID == target))
                throw new InvalidOperationException("@in.DocID()==target");
            lastDocID = target;
            valueUpto = 0;
            return exists;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !(exists || DocID == NoMoreDocs))
                throw new InvalidOperationException("exists||DocID()==NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
            lastDocID = DocID;
            valueUpto = 0;
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !(fromDoc >= 0))
                throw new InvalidOperationException("fromDoc>=0");
            if (Asserts.Enabled && !(fromDoc <= toDoc))
                throw new InvalidOperationException("fromDoc<=toDoc");
            if (Asserts.Enabled && !(toDoc <= maxDoc))
                throw new InvalidOperationException("toDoc<=maxDoc");
            base.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Sorted numeric doc values", creationThread);
                if (Asserts.Enabled && !(DocID != -1))
                    throw new InvalidOperationException("DocID()!=-1");
                if (Asserts.Enabled && !(DocID != DocIdSetIterator.NoMoreDocs))
                    throw new InvalidOperationException("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int nextNonMatchingDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(nextNonMatchingDocID > DocID))
                    throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
                return nextNonMatchingDocID;
            }
        }

        public override long Cost
        {
            get
            {
                AssertThread("Sorted numeric doc values", creationThread);
                long cost = @in.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
        }

        public override long NextValue()
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !exists)
                throw new InvalidOperationException("exists");
            if (Asserts.Enabled && !(valueUpto < @in.DocValueCount))
                throw new InvalidOperationException("valueUpto=" + valueUpto + " in.docValueCount()=" + @in.DocValueCount);
            valueUpto++;
            return @in.NextValue();
        }

        public override int DocValueCount
        {
            get
            {
                AssertThread("Sorted numeric doc values", creationThread);
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                if (Asserts.Enabled && !(@in.DocValueCount > 0))
                    throw new InvalidOperationException("@in.DocValueCount()>0");
                return @in.DocValueCount;
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues but with additional asserts
    /// </summary>
    public class AssertingSortedSetDocValues : SortedSetDocValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private readonly SortedSetDocValues @in;
        private readonly int maxDoc;
        private readonly long valueCount;
        private int lastDocID = -1;
        private int ordsRetrieved;
        private bool exists;
        internal AssertingSortedSetDocValues(SortedSetDocValues @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.valueCount = @in.ValueCount;
            if (Asserts.Enabled && !(valueCount >= 0))
                throw new InvalidOperationException("valueCount>=0");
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

        public override int DocID
        {
            get
            {
                AssertThread("Sorted set doc values", creationThread);
                return @in.DocID;
            }
        }

        public override int NextDoc()
        {
            AssertThread("Sorted set doc values", creationThread);
            int docID = @in.NextDoc();
            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            ordsRetrieved = 0;
            return docID;
        }

        public override int Advance(int target)
        {
            AssertThread("Sorted set doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target > @in.DocID))
                throw new InvalidOperationException("target>@in.DocID()");
            int docID = @in.Advance(target);
            if (Asserts.Enabled && !(docID == @in.DocID))
                throw new InvalidOperationException("docID==@in.DocID()");
            if (Asserts.Enabled && !(docID >= target))
                throw new InvalidOperationException("docID>=target");
            if (Asserts.Enabled && !(docID == NoMoreDocs || docID < maxDoc))
                throw new InvalidOperationException("docID==NO_MORE_DOCS||docID<maxDoc");
            lastDocID = docID;
            exists = docID != NoMoreDocs;
            ordsRetrieved = 0;
            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            AssertThread("Sorted numeric doc values", creationThread);
            if (Asserts.Enabled && !(target >= 0))
                throw new InvalidOperationException("target>=0");
            if (Asserts.Enabled && !(target >= @in.DocID))
                throw new InvalidOperationException("target>=@in.DocID()");
            if (Asserts.Enabled && !(target < maxDoc))
                throw new InvalidOperationException("target<maxDoc");
            exists = @in.AdvanceExact(target);
            if (Asserts.Enabled && !(@in.DocID == target))
                throw new InvalidOperationException("@in.DocID()==target");
            lastDocID = target;
            ordsRetrieved = 0;
            return exists;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            AssertThread("Sorted set doc values", creationThread);
            if (Asserts.Enabled && !(exists || DocID == NoMoreDocs))
                throw new InvalidOperationException("exists||DocID()==NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
            lastDocID = DocID;
            ordsRetrieved = 0;
        }

        public override int DocIDRunEnd
        {
            get
            {
                AssertThread("Sorted set doc values", creationThread);
                if (Asserts.Enabled && !(DocID != -1))
                    throw new InvalidOperationException("DocID()!=-1");
                if (Asserts.Enabled && !(DocID != DocIdSetIterator.NoMoreDocs))
                    throw new InvalidOperationException("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
                if (Asserts.Enabled && !exists)
                    throw new InvalidOperationException("exists");
                int nextNonMatchingDocID = @in.DocIDRunEnd;
                if (Asserts.Enabled && !(nextNonMatchingDocID > DocID))
                    throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
                return nextNonMatchingDocID;
            }
        }

        public override long Cost
        {
            get
            {
                AssertThread("Sorted set doc values", creationThread);
                long cost = @in.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
        }

        public override long NextOrd()
        {
            AssertThread("Sorted set doc values", creationThread);
            if (Asserts.Enabled && !exists)
                throw new InvalidOperationException("exists");
            if (Asserts.Enabled && !(ordsRetrieved < DocValueCount))
                throw new InvalidOperationException("ordsRetrieved<DocValueCount()");
            ordsRetrieved++;
            long ord = @in.NextOrd();
            if (Asserts.Enabled && !(ord < valueCount))
                throw new InvalidOperationException("ord<valueCount");
            return ord;
        }

        public override int DocValueCount => @in.DocValueCount;

        public override BytesRef LookupOrd(long ord)
        {
            AssertThread("Sorted set doc values", creationThread);
            if (Asserts.Enabled && !(ord >= 0 && ord < valueCount))
                throw new InvalidOperationException("ord>=0&&ord<valueCount");
            BytesRef result = @in.LookupOrd(ord);
            if (Asserts.Enabled && !result.IsValid())
                throw new InvalidOperationException("result.IsValid()");
            return result;
        }

        public override long ValueCount
        {
            get
            {
                AssertThread("Sorted set doc values", creationThread);
                long valueCount = @in.ValueCount;
                // should not change
                if (Asserts.Enabled && !(valueCount == this.valueCount))
                    throw new InvalidOperationException("valueCount==this.valueCount");
                return valueCount;
            }
        }

        public override long LookupTerm(BytesRef key)
        {
            AssertThread("Sorted set doc values", creationThread);
            if (Asserts.Enabled && !key.IsValid())
                throw new InvalidOperationException("key.IsValid()");
            long result = @in.LookupTerm(key);
            if (Asserts.Enabled && !(result < valueCount))
                throw new InvalidOperationException("result<valueCount");
            if (Asserts.Enabled && !key.IsValid())
                throw new InvalidOperationException("key.IsValid()");
            return result;
        }
    }

    /// <summary>
    /// Wraps a DocValuesSkipper but with additional asserts
    /// </summary>
    public class AssertingDocValuesSkipper : DocValuesSkipper
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private readonly DocValuesSkipper @in;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public AssertingDocValuesSkipper(DocValuesSkipper @in)
        {
            this.@in = @in;
            if (Asserts.Enabled && !(GetMinDocID(0) == -1))
                throw new InvalidOperationException("MinDocID(0)==-1");
            if (Asserts.Enabled && !(GetMaxDocID(0) == -1))
                throw new InvalidOperationException("MaxDocID(0)==-1");
        }

        public override void Advance(int target)
        {
            AssertThread("Doc values skipper", creationThread);
            if (Asserts.Enabled && !(target > GetMaxDocID(0)))
                throw new InvalidOperationException("Illegal to call advance() on a target that is not beyond the current interval");
            @in.Advance(target);
            if (Asserts.Enabled && !(@in.GetMinDocID(0) <= @in.GetMaxDocID(0)))
                throw new InvalidOperationException("@in.MinDocID(0)<=@in.MaxDocID(0)");
        }

        private bool Iterating()
        {
            return GetMaxDocID(0) != -1 && GetMinDocID(0) != -1 && GetMaxDocID(0) != DocIdSetIterator.NoMoreDocs && GetMinDocID(0) != DocIdSetIterator.NoMoreDocs;
        }

        public override int NumLevels
        {
            get
            {
                AssertThread("Doc values skipper", creationThread);
                return @in.NumLevels;
            }
        }

        public override int GetMinDocID(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels);
            int minDocID = @in.GetMinDocID(level);
            if (Asserts.Enabled && !(minDocID <= @in.GetMaxDocID(level)))
                throw new InvalidOperationException("minDocID<=@in.MaxDocID(level)");
            if (level > 0)
            {
                if (Asserts.Enabled && !(minDocID <= @in.GetMinDocID(level - 1)))
                    throw new InvalidOperationException("minDocID<=@in.MinDocID(level-1)");
            }

            return minDocID;
        }

        public override int MaxValueCount
        {
            get
            {
                AssertThread("Doc values skipper", creationThread);
                return @in.MaxValueCount;
            }
        }

        public override int GetMaxDocID(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            Objects.CheckIndex(level, NumLevels);
            int maxDocID = @in.GetMaxDocID(level);
            if (Asserts.Enabled && !(maxDocID >= @in.GetMinDocID(level)))
                throw new InvalidOperationException("maxDocID>=@in.MinDocID(level)");
            if (level > 0)
            {
                if (Asserts.Enabled && !(maxDocID >= @in.GetMaxDocID(level - 1)))
                    throw new InvalidOperationException("maxDocID>=@in.MaxDocID(level-1)");
            }

            return maxDocID;
        }

        public override long GetMinValue(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            if (Asserts.Enabled && !Iterating())
                throw new InvalidOperationException("Unpositioned iterator");
            Objects.CheckIndex(level, NumLevels);
            return @in.GetMinValue(level);
        }

        public override long GetMaxValue(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            if (Asserts.Enabled && !Iterating())
                throw new InvalidOperationException("Unpositioned iterator");
            Objects.CheckIndex(level, NumLevels);
            return @in.GetMaxValue(level);
        }

        public override int GetDocCount(int level)
        {
            AssertThread("Doc values skipper", creationThread);
            if (Asserts.Enabled && !Iterating())
                throw new InvalidOperationException("Unpositioned iterator");
            Objects.CheckIndex(level, NumLevels);
            return @in.GetDocCount(level);
        }

        public override long MinValue
        {
            get
            {
                AssertThread("Doc values skipper", creationThread);
                return @in.MinValue;
            }
        }

        public override long MaxValue
        {
            get
            {
                AssertThread("Doc values skipper", creationThread);
                return @in.MaxValue;
            }
        }

        public override int DocCount
        {
            get
            {
                AssertThread("Doc values skipper", creationThread);
                return @in.DocCount;
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues but with additional asserts
    /// </summary>
    public class AssertingPointValues : PointValues
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        private readonly PointValues @in;
        private readonly bool merging;
        public AssertingPointValues(PointValues @in, int maxDoc, bool merging)
        {
            this.@in = @in;
            this.merging = merging;
            AssertStats(maxDoc);
        }

        public virtual PointValues GetWrapped()
        {
            return @in;
        }

        private void AssertStats(int maxDoc)
        {
            if (Asserts.Enabled && !(@in.Count > 0))
                throw new InvalidOperationException("@in.Count>0");
            if (Asserts.Enabled && !(@in.DocCount > 0))
                throw new InvalidOperationException("@in.GetDocCount()>0");
            if (Asserts.Enabled && !(@in.DocCount <= @in.Count))
                throw new InvalidOperationException("@in.GetDocCount()<=@in.Count");
            if (Asserts.Enabled && !(@in.DocCount <= maxDoc))
                throw new InvalidOperationException("@in.GetDocCount()<=maxDoc");
        }

        public override PointValues.IPointTree GetPointTree()
        {
            AssertThread("Points", creationThread);
            return new AssertingPointTree(@in, @in.GetPointTree(), merging);
        }

        public override byte[] MinPackedValue
        {
            get
            {
                AssertThread("Points", creationThread);
                return Objects.RequireNonNull(@in.MinPackedValue);
            }
        }

        public override byte[] MaxPackedValue
        {
            get
            {
                AssertThread("Points", creationThread);
                return Objects.RequireNonNull(@in.MaxPackedValue);
            }
        }

        public override int NumDimensions
        {
            get
            {
                AssertThread("Points", creationThread);
                return @in.NumDimensions;
            }
        }

        public override int NumIndexDimensions
        {
            get
            {
                AssertThread("Points", creationThread);
                return @in.NumIndexDimensions;
            }
        }

        public override int BytesPerDimension
        {
            get
            {
                AssertThread("Points", creationThread);
                return @in.BytesPerDimension;
            }
        }

        public override long Count
        {
            get
            {
                AssertThread("Points", creationThread);
                return @in.Count;
            }
        }

        public override int DocCount
        {
            get
            {
                AssertThread("Points", creationThread);
                return @in.DocCount;
            }
        }
    }

    internal class AssertingPointTree : PointValues.IPointTree
    {
        internal readonly PointValues pointValues;
        internal readonly PointValues.IPointTree @in;
        private readonly bool merging;

        internal AssertingPointTree(PointValues pointValues, PointValues.IPointTree @in, bool merging)
        {
            this.pointValues = pointValues;
            this.@in = @in;
            this.merging = merging;
        }

        public virtual PointValues.IPointTree Clone()
        {
            return new AssertingPointTree(pointValues, @in.Clone(), merging);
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

        public virtual byte[] MinPackedValue => @in.MinPackedValue;

        public virtual byte[] MaxPackedValue => @in.MaxPackedValue;

        public virtual long Count
        {
            get
            {
                long size = @in.Count;
                if (Asserts.Enabled && !(size > 0))
                    throw new InvalidOperationException("size>0");
                return size;
            }
        }

        public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
        {
            @in.VisitDocIDs(new AssertingIntersectVisitor(pointValues.NumDimensions, pointValues.NumIndexDimensions, pointValues.BytesPerDimension, merging, visitor));
        }

        public virtual void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            @in.VisitDocValues(new AssertingIntersectVisitor(pointValues.NumDimensions, pointValues.NumIndexDimensions, pointValues.BytesPerDimension, merging, visitor));
        }

        object ICloneable.Clone()
        {
            return Clone();
        }
    }

    /// <summary>
    /// Validates in the 1D case that all points are visited in order, and point values are in bounds
    /// of the last cell checked
    /// </summary>
    internal class AssertingIntersectVisitor : PointValues.IntersectVisitor
    {
        internal readonly PointValues.IntersectVisitor @in;
        internal readonly int numDataDims;
        internal readonly int numIndexDims;
        internal readonly int bytesPerDim;
        internal readonly byte[] lastDocValue;
        internal readonly byte[] lastMinPackedValue;
        internal readonly byte[] lastMaxPackedValue;
        private readonly bool merging;
        private PointValues.Relation? lastCompareResult;
        private int lastDocID = -1;
        private int docBudget;
        internal AssertingIntersectVisitor(int numDataDims, int numIndexDims, int bytesPerDim, bool merging, PointValues.IntersectVisitor @in)
        {
            this.@in = @in;
            this.merging = merging;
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

        public override void Visit(int docID)
        {
            if (Asserts.Enabled && !(--docBudget >= 0))
                throw new InvalidOperationException("called add() more times than the last call to grow() reserved");
            // This method, not filtering each hit, should only be invoked when the cell is inside the
            // query shape:
            if (Asserts.Enabled && !(lastCompareResult == null || lastCompareResult == Relation.CellInsideQuery))
                throw new InvalidOperationException("lastCompareResult==null||lastCompareResult==Relation.CELL_INSIDE_QUERY");
            @in.Visit(docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (Asserts.Enabled && !(--docBudget >= 0))
                throw new InvalidOperationException("called add() more times than the last call to grow() reserved");
            // This method, to filter each doc's value, should only be invoked when the cell crosses the
            // query shape:
            if (Asserts.Enabled && !(lastCompareResult == null || lastCompareResult == PointValues.Relation.CellCrossesQuery))
                throw new InvalidOperationException("lastCompareResult==null||lastCompareResult==PointValues.Relation.CELL_CROSSES_QUERY");
            if (lastCompareResult != null)
            {
                // This doc's packed value should be contained in the last cell passed to compare:
                for (int dim = 0; dim < numIndexDims; dim++)
                {
                    if (Asserts.Enabled && !(Arrays.CompareUnsigned(lastMinPackedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim, packedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim) <= 0))
                        throw new InvalidOperationException("dim=" + dim + " of " + numDataDims + " value=" + new BytesRef(packedValue));
                    if (Asserts.Enabled && !(Arrays.CompareUnsigned(lastMaxPackedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim, packedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim) >= 0))
                        throw new InvalidOperationException("dim=" + dim + " of " + numDataDims + " value=" + new BytesRef(packedValue));
                }

                lastCompareResult = null;
            }

            // TODO: we should assert that this "matches" whatever relation the last call to compare had
            // returned
            if (Asserts.Enabled && !(packedValue.Length == numDataDims * bytesPerDim))
                throw new InvalidOperationException("packedValue.length==numDataDims*bytesPerDim");
            // while merging, docs can be out of order
            if (numDataDims == 1 && !merging)
            {
                int cmp = Arrays.CompareUnsigned(lastDocValue, 0, bytesPerDim, packedValue, 0, bytesPerDim);
                if (cmp < 0)
                {
                }
                else if (cmp == 0)
                {
                    if (Asserts.Enabled && !(lastDocID <= docID))
                        throw new InvalidOperationException("doc ids are out of order when point values are the same!");
                }
                else
                {
                    // out of order!
                    if (Asserts.Enabled && !false)
                        throw new InvalidOperationException("point values are out of order");
                }

                Array.Copy(packedValue, 0, lastDocValue, 0, bytesPerDim);
                lastDocID = docID;
            }

            @in.Visit(docID, packedValue);
        }

        public override void Grow(int count)
        {
            @in.Grow(count);
            docBudget = count;
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                if (Asserts.Enabled && !(Arrays.CompareUnsigned(minPackedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim, maxPackedValue, dim * bytesPerDim, dim * bytesPerDim + bytesPerDim) <= 0))
                    throw new InvalidOperationException("Arrays.CompareUnsigned(minPackedValue,dim*bytesPerDim,dim*bytesPerDim+bytesPerDim,maxPackedValue,dim*bytesPerDim,dim*bytesPerDim+bytesPerDim)<=0");
            }

            Array.Copy(maxPackedValue, 0, lastMaxPackedValue, 0, numIndexDims * bytesPerDim);
            Array.Copy(minPackedValue, 0, lastMinPackedValue, 0, numIndexDims * bytesPerDim);
            lastCompareResult = @in.Compare(minPackedValue, maxPackedValue);
            return lastCompareResult.Value;
        }
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        NumericDocValues dv = base.GetNumericDocValues(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !(fi.DocValuesType == DocValuesType.Numeric))
                throw new InvalidOperationException("fi.GetDocValuesType()==DocValuesType.NUMERIC");
            return new AssertingNumericDocValues(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesType != DocValuesType.Numeric))
                throw new InvalidOperationException("fi==null||fi.GetDocValuesType()!=DocValuesType.NUMERIC");
            return null;
        }
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        BinaryDocValues dv = base.GetBinaryDocValues(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !(fi.DocValuesType == DocValuesType.Binary))
                throw new InvalidOperationException("fi.GetDocValuesType()==DocValuesType.BINARY");
            return new AssertingBinaryDocValues(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesType != DocValuesType.Binary))
                throw new InvalidOperationException("fi==null||fi.GetDocValuesType()!=DocValuesType.BINARY");
            return null;
        }
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        SortedDocValues dv = base.GetSortedDocValues(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !(fi.DocValuesType == DocValuesType.Sorted))
                throw new InvalidOperationException("fi.GetDocValuesType()==DocValuesType.SORTED");
            return new AssertingSortedDocValues(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesType != DocValuesType.Sorted))
                throw new InvalidOperationException("fi==null||fi.GetDocValuesType()!=DocValuesType.SORTED");
            return null;
        }
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        SortedNumericDocValues dv = base.GetSortedNumericDocValues(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !(fi.DocValuesType == DocValuesType.SortedNumeric))
                throw new InvalidOperationException("fi.GetDocValuesType()==DocValuesType.SORTED_NUMERIC");
            return AssertingSortedNumericDocValues.Create(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesType != DocValuesType.SortedNumeric))
                throw new InvalidOperationException("fi==null||fi.GetDocValuesType()!=DocValuesType.SORTED_NUMERIC");
            return null;
        }
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        SortedSetDocValues dv = base.GetSortedSetDocValues(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !(fi.DocValuesType == DocValuesType.SortedSet))
                throw new InvalidOperationException("fi.GetDocValuesType()==DocValuesType.SORTED_SET");
            return new AssertingSortedSetDocValues(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesType != DocValuesType.SortedSet))
                throw new InvalidOperationException("fi==null||fi.GetDocValuesType()!=DocValuesType.SORTED_SET");
            return null;
        }
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        DocValuesSkipper skipper = base.GetDocValuesSkipper(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (skipper != null)
        {
            if (Asserts.Enabled && !(fi.DocValuesSkipIndexType != DocValuesSkipIndexType.None))
                throw new InvalidOperationException("fi.DocValuesSkipIndexType()!=DocValuesSkipIndexType.NONE");
            return new AssertingDocValuesSkipper(skipper);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.DocValuesSkipIndexType == DocValuesSkipIndexType.None))
                throw new InvalidOperationException("fi==null||fi.DocValuesSkipIndexType()==DocValuesSkipIndexType.NONE");
            return null;
        }
    }

    public override NumericDocValues GetNormValues(string field)
    {
        NumericDocValues dv = base.GetNormValues(field);
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (dv != null)
        {
            if (Asserts.Enabled && !(fi != null))
                throw new InvalidOperationException("fi!=null");
            if (Asserts.Enabled && !fi.HasNorms)
                throw new InvalidOperationException("fi.HasNorms()");
            return new AssertingNumericDocValues(dv, MaxDoc);
        }
        else
        {
            if (Asserts.Enabled && !(fi == null || fi.HasNorms == false))
                throw new InvalidOperationException("fi==null||fi.HasNorms()==false");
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

        return new AssertingPointValues(values, MaxDoc, false);
    }

    /// <summary>
    /// Wraps a Bits but with additional asserts
    /// </summary>
    public class AssertingBits : IBits
    {
        private readonly ThreadWrapper creationThread = Thread.CurrentThread;
        internal readonly IBits @in;
        public AssertingBits(IBits @in)
        {
            this.@in = @in;
        }

        public virtual bool Get(int index)
        {
            AssertThread("Bits", creationThread);
            if (Asserts.Enabled && !(index >= 0 && index < Length))
                throw new InvalidOperationException("index>=0&&index<Length()");
            return @in[index];
        }

        public virtual int Length
        {
            get
            {
                AssertThread("Bits", creationThread);
                return @in.Length;
            }
        }

        public virtual void ApplyMask(FixedBitSet bitSet, int offset)
        {
            AssertThread("Bits", creationThread);
            if (Asserts.Enabled && !(offset >= 0))
                throw new InvalidOperationException("offset>=0");
            @in.ApplyMask(bitSet, offset);
        }
    }

    public override IBits LiveDocs
    {
        get
        {
            IBits liveDocs = base.LiveDocs;
            if (liveDocs != null)
            {
                if (Asserts.Enabled && !(MaxDoc == liveDocs.Length))
                    throw new InvalidOperationException("MaxDoc()==liveDocs.Length()");
                if (liveDocs is ILiveDocs)
                {
                    liveDocs = new AssertingLiveDocs((ILiveDocs)liveDocs);
                }
                else
                {
                    liveDocs = new AssertingBits(liveDocs);
                }
            }
            else
            {
                if (Asserts.Enabled && !(MaxDoc == NumDocs))
                    throw new InvalidOperationException("MaxDoc()==NumDocs()");
                if (Asserts.Enabled && !(!HasDeletions))
                    throw new InvalidOperationException("!HasDeletions()");
            }

            return liveDocs;
        }
    }

    public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
        base.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
        base.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
        base.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override ICacheHelper CoreCacheHelper => @in.CoreCacheHelper;

    public override ICacheHelper ReaderCacheHelper => @in.ReaderCacheHelper;

    internal class AssertingLiveDocs : AssertingBits, ILiveDocs
    {
        private readonly ILiveDocs liveDocs;
        internal AssertingLiveDocs(ILiveDocs liveDocs) : base(liveDocs)
        {
            this.liveDocs = liveDocs;
        }

        public virtual int DeletedCount
        {
            get
            {
                int count = liveDocs.DeletedCount;
                if (Asserts.Enabled && !(count >= 0))
                    throw new InvalidOperationException("count>=0");
                if (Asserts.Enabled && !(count <= Length))
                    throw new InvalidOperationException("count<=Length()");
                return count;
            }
        }

        public virtual DocIdSetIterator GetLiveDocsIterator()
        {
            return liveDocs.GetLiveDocsIterator();
        }

        public virtual DocIdSetIterator GetDeletedDocsIterator()
        {
            return liveDocs.GetDeletedDocsIterator();
        }
    }
}
