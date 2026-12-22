using Lucene.Codecs;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using static Lucene.Tests.Util.Automaton.AutomatonTestUtil;
using Lucene.Util;
using Lucene.Util.Automaton;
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
using Version = Lucene.Util.Version;
using J2N.Collections.Generic.Extensions;

namespace Lucene.Tests.Index;
public class RandomPostingsTester : DummyAssert
{
    private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    private static readonly IntToLongFunction DOC_TO_NORM = ((doc) => 1 + (doc & 0x0f));
    /// <summary>
    /// Which features to test.
    /// </summary>
    public enum Option
    {
        // Sometimes use .advance():
        SKIPPING,
        // Sometimes reuse the PostingsEnum across terms:
        REUSE_ENUMS,
        // Sometimes pass non-null live docs:
        LIVE_DOCS,
        // Sometimes seek to term using previously saved TermState:
        TERM_STATE,
        // Sometimes don't fully consume docs from the enum
        PARTIAL_DOC_CONSUME,
        // Sometimes don't fully consume positions at each doc
        PARTIAL_POS_CONSUME,
        // Check DocIdSetIterator#intoBitSet
        INTO_BIT_SET,
        // Check PostingsEnum#nextDocsAndFreqs
        NEXT_DOCS_AND_FREQS,
        // Sometimes check payloads
        PAYLOADS,
        // Test w/ multiple threads
        THREADS
    }

    private long totalPostings;
    private long totalPayloadBytes;
    // Holds all postings:
    private readonly SortedDictionary<string, SortedDictionary<BytesRef, SeedAndOrd>> fields;
    private readonly FieldInfos fieldInfos;
    internal IList<FieldAndTerm> allTerms;
    private int maxDoc;
    internal readonly Random random;
    public RandomPostingsTester(Random random)
    {
        fields = new TreeMap<string, SortedDictionary<BytesRef, SeedAndOrd>>();
        this.random = random;
        int numFields = TestUtil.NextInt(random, 1, 5);
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: " + numFields + " fields");
        }

        maxDoc = 0;
        FieldInfo[] fieldInfoArray = new FieldInfo[numFields];
        int fieldUpto = 0;
        while (fieldUpto < numFields)
        {
            string field = TestUtil.RandomSimpleString(random);
            if (fields.ContainsKey(field))
            {
                continue;
            }

            fieldInfoArray[fieldUpto] = new FieldInfo(field, fieldUpto, false, false, true, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false);
            fieldUpto++;
            SortedDictionary<BytesRef, SeedAndOrd> postings = new TreeMap<BytesRef, SeedAndOrd>();
            fields.Put(field, postings);
            HashSet<string> seenTerms = new HashSet<string>();
            int numTerms;
            if (random.NextInt(10) == 7)
            {
                numTerms = LuceneTestCase.AtLeast(random, 50);
            }
            else
            {
                numTerms = TestUtil.NextInt(random, 2, 20);
            }

            while (postings.Count < numTerms)
            {
                int termUpto = postings.Count;
                // Cannot contain surrogates else default Java string sort order (by UTF16 code unit) is
                // different from Lucene:
                string term = TestUtil.RandomSimpleString(random);
                if (seenTerms.Contains(term))
                {
                    continue;
                }

                seenTerms.Add(term);
                if (LuceneTestCase.TEST_NIGHTLY && termUpto == 0 && fieldUpto == 1)
                {
                    // Make 1 big term:
                    term = "big_" + term;
                }
                else if (termUpto == 1 && fieldUpto == 1)
                {
                    // Make 1 medium term:
                    term = "medium_" + term;
                }
                else if (random.NextBoolean())
                {
                    // Low freq term:
                    term = "low_" + term;
                }
                else
                {
                    // Very low freq term (don't multiply by RANDOM_MULTIPLIER):
                    term = "verylow_" + term;
                }

                int termSeed = random.NextInt();
                postings.Put(new BytesRef(term), new SeedAndOrd(termSeed));
                // NOTE: sort of silly: we enum all the docs just to
                // get the maxDoc
                PostingsEnum postingsEnum = GetSeedPostings(term, termSeed, IndexOptions.DOCS, true);
                int doc;
                int lastDoc = 0;
                while ((doc = postingsEnum.NextDoc()) != PostingsEnum.NO_MORE_DOCS)
                {
                    lastDoc = doc;
                }

                maxDoc = Math.Max(lastDoc, maxDoc);
            }

            // assign ords
            long ord = 0;
            foreach (SeedAndOrd ent in postings.Values())
            {
                ent.ord = ord++;
            }
        }

        fieldInfos = new FieldInfos(fieldInfoArray);
        // It's the count, not the last docID:
        maxDoc++;
        allTerms = new List<FieldAndTerm>();
        foreach (KeyValuePair<string, SortedDictionary<BytesRef, SeedAndOrd>> fieldEnt in fields.EntrySet())
        {
            string field = fieldEnt.GetKey();
            long ord = 0;
            foreach (KeyValuePair<BytesRef, SeedAndOrd> termEnt in fieldEnt.GetValue().EntrySet())
            {
                allTerms.Add(new FieldAndTerm(field, termEnt.GetKey(), ord++));
            }
        }

        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: done init postings; " + allTerms.Count() + " total terms, across " + fieldInfos.Count() + " fields");
        }
    }

    public static SeedPostings GetSeedPostings(string term, int seed, IndexOptions options, bool allowPayloads)
    {
        int minDocFreq, maxDocFreq;
        if (term.StartsWith("big_", StringComparison.Ordinal))
        {
            minDocFreq = LuceneTestCase.RANDOM_MULTIPLIER * 50000;
            maxDocFreq = LuceneTestCase.RANDOM_MULTIPLIER * 70000;
        }
        else if (term.StartsWith("medium_", StringComparison.Ordinal))
        {
            minDocFreq = LuceneTestCase.RANDOM_MULTIPLIER * 3000;
            maxDocFreq = LuceneTestCase.RANDOM_MULTIPLIER * 6000;
        }
        else if (term.StartsWith("low_", StringComparison.Ordinal))
        {
            minDocFreq = LuceneTestCase.RANDOM_MULTIPLIER;
            maxDocFreq = LuceneTestCase.RANDOM_MULTIPLIER * 40;
        }
        else
        {
            minDocFreq = 1;
            maxDocFreq = 3;
        }

        return new SeedPostings(seed, minDocFreq, maxDocFreq, options, allowPayloads);
    }

    /// <summary>
    /// Given the same random seed this always enumerates the same random postings
    /// </summary>
    public class SeedPostings : PostingsEnum
    {
        // Used only to generate docIDs; this way if you pull w/
        // or w/o positions you get the same docID sequence:
        private readonly Random docRandom;
        private readonly Random random;
        public int docFreq;
        private readonly int maxDocSpacing;
        private readonly int payloadSize;
        private readonly bool fixedPayloads;
        private readonly BytesRef payload;
        private readonly bool doPositions;
        private readonly bool allowPayloads;
        private int docID = -1;
        private int freq;
        public int upto;
        private int pos;
        private int offset;
        private int startOffset;
        private int endOffset;
        private int posSpacing;
        private int posUpto;
        public SeedPostings(int seed, int minDocFreq, int maxDocFreq, IndexOptions options, bool allowPayloads)
        {
            random = new Random(seed);
            docRandom = new Random(random.NextInt());
            docFreq = TestUtil.NextInt(random, minDocFreq, maxDocFreq);
            this.allowPayloads = allowPayloads;
            // TODO: more realistic to inversely tie this to numDocs:
            maxDocSpacing = TestUtil.NextInt(random, 1, 100);
            if (random.NextInt(10) == 7)
            {
                // 10% of the time create big payloads:
                payloadSize = 1 + random.NextInt(3);
            }
            else
            {
                payloadSize = 1 + random.NextInt(1);
            }

            fixedPayloads = random.NextBoolean();
            byte[] payloadBytes = new byte[payloadSize];
            payload = new BytesRef(payloadBytes);
            doPositions = options.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        }

        public override int NextDoc()
        {
            while (true)
            {
                _nextDoc();
                return docID;
            }
        }

        private int _nextDoc()
        {
            if (docID == -1)
            {
                docID = 0;
            }

            // Must consume random:
            while (posUpto < freq)
            {
                NextPosition();
            }

            if (upto < docFreq)
            {
                if (upto == 0 && docRandom.NextBoolean())
                {
                }
                else if (maxDocSpacing == 1)
                {
                    docID++;
                }
                else
                {
                    // TODO: sometimes have a biggish gap here!
                    docID += TestUtil.NextInt(docRandom, 1, maxDocSpacing);
                }

                if (random.NextInt(200) == 17)
                {
                    freq = TestUtil.NextInt(random, 1, 1000);
                }
                else if (random.NextInt(10) == 17)
                {
                    freq = TestUtil.NextInt(random, 1, 20);
                }
                else
                {
                    freq = TestUtil.NextInt(random, 1, 4);
                }

                pos = 0;
                offset = 0;
                posUpto = 0;
                posSpacing = TestUtil.NextInt(random, 1, 100);
                upto++;
                return docID;
            }
            else
            {
                return docID = NO_MORE_DOCS;
            }
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            return freq;
        }

        public override int NextPosition()
        {
            if (!doPositions)
            {
                posUpto = freq;
                return -1;
            }

            if (!(posUpto < freq))
                throw new InvalidOperationException("posUpto<freq");
            if (posUpto == 0 && random.NextBoolean())
            {
            }
            else if (posSpacing == 1)
            {
                pos++;
            }
            else
            {
                pos += TestUtil.NextInt(random, 1, posSpacing);
            }

            if (payloadSize != 0)
            {
                if (fixedPayloads)
                {
                    payload.length = payloadSize;
                    random.NextBytes(payload.bytes);
                }
                else
                {
                    int thisPayloadSize = random.NextInt(payloadSize);
                    if (thisPayloadSize != 0)
                    {
                        payload.length = payloadSize;
                        random.NextBytes(payload.bytes);
                    }
                    else
                    {
                        payload.length = 0;
                    }
                }
            }
            else
            {
                payload.length = 0;
            }

            if (!allowPayloads)
            {
                payload.length = 0;
            }

            startOffset = offset + random.NextInt(5);
            endOffset = startOffset + random.NextInt(10);
            offset = endOffset;
            posUpto++;
            return pos;
        }

        public override int StartOffset()
        {
            return startOffset;
        }

        public override int EndOffset()
        {
            return endOffset;
        }

        public override BytesRef GetPayload()
        {
            return payload.length == 0 ? null : payload;
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return docFreq;
        }
    }

    /// <summary>
    /// Holds one field, term and ord.
    /// </summary>
    public class FieldAndTerm
    {
        internal readonly string field;
        internal readonly BytesRef term;
        internal readonly long ord;
        public FieldAndTerm(string field, BytesRef term, long ord)
        {
            this.field = field;
            this.term = BytesRef.DeepCopyOf(term);
            this.ord = ord;
        }
    }

    private class SeedAndOrd
    {
        internal readonly int seed;
        internal long ord;
        public SeedAndOrd(int seed)
        {
            this.seed = seed;
        }
    }

    private class SeedFields : Fields
    {
        internal readonly IDictionary<string, SortedDictionary<BytesRef, SeedAndOrd>> fields;
        internal readonly FieldInfos fieldInfos;
        internal readonly IndexOptions maxAllowed;
        internal readonly bool allowPayloads;
        public SeedFields(IDictionary<string, SortedDictionary<BytesRef, SeedAndOrd>> fields, FieldInfos fieldInfos, IndexOptions maxAllowed, bool allowPayloads)
        {
            this.fields = fields;
            this.fieldInfos = fieldInfos;
            this.maxAllowed = maxAllowed;
            this.allowPayloads = allowPayloads;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return fields.KeySet().GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            SortedDictionary<BytesRef, SeedAndOrd> terms = fields[field];
            if (terms == null)
            {
                return null;
            }
            else
            {
                return new SeedTerms(terms, fieldInfos.FieldInfo(field), maxAllowed, allowPayloads);
            }
        }

        public override int Size()
        {
            return fields.Count;
        }
    }

    private class SeedTerms : Terms
    {
        internal readonly SortedDictionary<BytesRef, SeedAndOrd> terms;
        internal readonly FieldInfo fieldInfo;
        internal readonly IndexOptions maxAllowed;
        internal readonly bool allowPayloads;
        public SeedTerms(SortedDictionary<BytesRef, SeedAndOrd> terms, FieldInfo fieldInfo, IndexOptions maxAllowed, bool allowPayloads)
        {
            this.terms = terms;
            this.fieldInfo = fieldInfo;
            this.maxAllowed = maxAllowed;
            this.allowPayloads = allowPayloads;
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            SeedTermsEnum termsEnum = new SeedTermsEnum(terms, maxAllowed, allowPayloads);
            termsEnum.Reset();
            return termsEnum;
        }

        public override long Size()
        {
            return terms.Count;
        }

        public override long GetSumTotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override long GetSumDocFreq()
        {
            throw new NotSupportedException();
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }

        public override bool HasFreqs()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
        }

        public override bool HasOffsets()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        }

        public override bool HasPositions()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        }

        public override bool HasPayloads()
        {
            return allowPayloads && fieldInfo.HasPayloads();
        }
    }

    private class SeedTermsEnum : BaseTermsEnum
    {
        internal readonly SortedDictionary<BytesRef, SeedAndOrd> terms;
        internal readonly IndexOptions maxAllowed;
        internal readonly bool allowPayloads;
        private IEnumerator<KeyValuePair<BytesRef, SeedAndOrd>> iterator;
        private KeyValuePair<BytesRef, SeedAndOrd> current;
        public SeedTermsEnum(SortedDictionary<BytesRef, SeedAndOrd> terms, IndexOptions maxAllowed, bool allowPayloads)
        {
            this.terms = terms;
            this.maxAllowed = maxAllowed;
            this.allowPayloads = allowPayloads;
        }

        internal virtual void Reset()
        {
            iterator = terms.EntrySet().GetEnumerator();
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            SortedDictionary<BytesRef, SeedAndOrd> tailMap = terms.TailMap(text);
            if (tailMap.IsEmpty())
            {
                return SeekStatus.END;
            }
            else
            {
                iterator = tailMap.EntrySet().GetEnumerator();
                current = iterator.Next();
                if (tailMap.FirstKey().Equals(text))
                {
                    return SeekStatus.FOUND;
                }
                else
                {
                    return SeekStatus.NOT_FOUND;
                }
            }
        }

        public override BytesRef Next()
        {
            if (iterator.MoveNext())
            {
                current = iterator.Current;
                return Term();
            }
            else
            {
                return null;
            }
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override BytesRef Term()
        {
            return current.GetKey();
        }

        public override long Ord()
        {
            return current.GetValue().ord;
        }

        public override int DocFreq()
        {
            throw new NotSupportedException();
        }

        public override long TotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            if (PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
            {
                if (!maxAllowed.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS))
                {
                    return null;
                }

                if (PostingsEnum.FeatureRequested(flags, PostingsEnum.OFFSETS) && !maxAllowed.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS))
                {
                    return null;
                }

                if (PostingsEnum.FeatureRequested(flags, PostingsEnum.PAYLOADS) && allowPayloads == false)
                {
                    return null;
                }
            }

            if (PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS) && !maxAllowed.Subsumes(IndexOptions.DOCS_AND_FREQS))
            {
                return null;
            }

            return GetSeedPostings(current.GetKey().Utf8ToString(), current.GetValue().seed, maxAllowed, allowPayloads);
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }
    }

    private class ThreadState
    {
        // Only used with REUSE option:
        public PostingsEnum reusePostingsEnum;
    }

    private FieldInfos currentFieldInfos;
    // maxAllowed = the "highest" we can index, but we will still
    // randomly index at lower IndexOption
    public virtual FieldsProducer BuildIndex(Codec codec, Lucene.Store.Directory dir, IndexOptions maxAllowed, bool allowPayloads, bool alwaysTestMax)
    {
        Lucene.Index.SegmentInfo segmentInfo = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "_0", maxDoc, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        int maxIndexOption = DummyArrays.AsList(Enum.GetValues<IndexOptions>()).IndexOf(maxAllowed);
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: now build index");
        }

        FieldInfo[] newFieldInfoArray = new FieldInfo[fields.Count];
        for (int fieldUpto = 0; fieldUpto < fields.Count; fieldUpto++)
        {
            FieldInfo oldFieldInfo = fieldInfos.FieldInfo(fieldUpto);
            // Randomly picked the IndexOptions to index this
            // field with:
            IndexOptions indexOptions = Enum.GetValues<IndexOptions>()[alwaysTestMax ? maxIndexOption : TestUtil.NextInt(random, 1, maxIndexOption)];
            bool doPayloads = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) && allowPayloads;
            newFieldInfoArray[fieldUpto] = new FieldInfo(oldFieldInfo.name, fieldUpto, false, false, doPayloads, indexOptions, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false);
        }

        FieldInfos newFieldInfos = new FieldInfos(newFieldInfoArray);
        // Estimate that flushed segment size will be 25% of
        // what we use in RAM:
        long bytes = totalPostings * 8 + totalPayloadBytes;
        SegmentWriteState writeState = new SegmentWriteState(null, dir, segmentInfo, newFieldInfos, null, IOContext.Flush(new FlushInfo(maxDoc, bytes)));
        Fields seedFields = new SeedFields(fields, newFieldInfos, maxAllowed, allowPayloads);
        NormsProducer fakeNorms = new AnonymousNormsProducer(newFieldInfos, segmentInfo);
        FieldsConsumer consumer = codec.PostingsFormat().FieldsConsumer(writeState);
        bool success = false;
        try
        {
            consumer.Write(seedFields, fakeNorms);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(consumer);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(consumer);
            }
        }

        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: after indexing: files=");
            foreach (string file in dir.ListAll())
            {
                DummySystem.@out.Println("  " + file + ": " + dir.FileLength(file) + " bytes");
            }
        }

        currentFieldInfos = newFieldInfos;
        SegmentReadState readState = new SegmentReadState(dir, segmentInfo, newFieldInfos, IOContext.DEFAULT);
        return codec.PostingsFormat().FieldsProducer(readState);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal int doc = -1;
        private SegmentInfo segmentInfo;

        public AnonymousNumericDocValues(SegmentInfo segmentInfo)
        {
            this.segmentInfo = segmentInfo;
        }

        public override int NextDoc()
        {
            if (++doc == segmentInfo.MaxDoc())
            {
                return doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return segmentInfo.MaxDoc();
        }

        public override int Advance(int target)
        {
            return doc = target >= segmentInfo.MaxDoc() ? DocIdSetIterator.NO_MORE_DOCS : target;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override long LongValue()
        {
            return DOC_TO_NORM(doc);
        }
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override void Dispose()
        {
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            if (newFieldInfos.FieldInfo(field.number).HasNorms())
            {
                return new AnonymousNumericDocValues(segmentInfo);
            }
            else
            {
                return null;
            }
        }

        public override void CheckIntegrity()
        {
        }

        private readonly FieldInfos newFieldInfos;
        private readonly SegmentInfo segmentInfo;

        public AnonymousNormsProducer(FieldInfos newFieldInfos, SegmentInfo segmentInfo)
        {
            this.newFieldInfos = newFieldInfos;
            this.segmentInfo = segmentInfo;
        }
    }

    private void VerifyEnum(Random random, ThreadState threadState, string field, BytesRef term, Lucene.Index.TermsEnum termsEnum, IndexOptions maxTestOptions, IndexOptions maxIndexOptions, EnumSet<Option> options, bool alwaysTestMax)
    {
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("  verifyEnum: options=" + options + " maxTestOptions=" + maxTestOptions);
        }

        // Make sure TermsEnum really is positioned on the
        // expected term:
        AssertEquals(term, termsEnum.Term());
        FieldInfo fieldInfo = currentFieldInfos.FieldInfo(field);
        // NOTE: can be empty list if we are using liveDocs:
        SeedPostings expected = GetSeedPostings(term.Utf8ToString(), fields[field][term].seed, maxIndexOptions, true);
        AssertEquals(expected.docFreq, termsEnum.DocFreq());
        bool allowFreqs = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS) && maxTestOptions.Subsumes(IndexOptions.DOCS_AND_FREQS);
        bool doCheckFreqs = allowFreqs && (alwaysTestMax || random.NextInt(3) <= 2);
        bool allowPositions = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) && maxTestOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        bool doCheckPositions = allowPositions && (alwaysTestMax || random.NextInt(3) <= 2);
        bool allowOffsets = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) && maxTestOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        bool doCheckOffsets = allowOffsets && (alwaysTestMax || random.NextInt(3) <= 2);
        bool doCheckPayloads = options.Contains(Option.PAYLOADS) && allowPositions && fieldInfo.HasPayloads() && (alwaysTestMax || random.NextInt(3) <= 2);
        PostingsEnum prevPostingsEnum = null;
        PostingsEnum postingsEnum;
        if (!doCheckPositions)
        {
            if (allowPositions && random.NextInt(10) == 7)
            {
                if (options.Contains(Option.REUSE_ENUMS) && random.NextInt(10) < 9)
                {
                    prevPostingsEnum = threadState.reusePostingsEnum;
                }

                int flags = PostingsEnum.POSITIONS;
                if (alwaysTestMax || random.NextBoolean())
                {
                    flags |= PostingsEnum.OFFSETS;
                }

                if (alwaysTestMax || random.NextBoolean())
                {
                    flags |= PostingsEnum.PAYLOADS;
                }

                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("  get DocsEnum (but we won't check positions) flags=" + flags);
                }

                threadState.reusePostingsEnum = termsEnum.Postings(prevPostingsEnum, flags);
                postingsEnum = threadState.reusePostingsEnum;
            }
            else
            {
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("  get DocsEnum");
                }

                if (options.Contains(Option.REUSE_ENUMS) && random.NextInt(10) < 9)
                {
                    prevPostingsEnum = threadState.reusePostingsEnum;
                }

                threadState.reusePostingsEnum = termsEnum.Postings(prevPostingsEnum, doCheckFreqs ? PostingsEnum.FREQS : PostingsEnum.NONE);
                postingsEnum = threadState.reusePostingsEnum;
            }
        }
        else
        {
            if (options.Contains(Option.REUSE_ENUMS) && random.NextInt(10) < 9)
            {
                prevPostingsEnum = threadState.reusePostingsEnum;
            }

            int flags = PostingsEnum.POSITIONS;
            if (alwaysTestMax || doCheckOffsets || random.NextInt(3) == 1)
            {
                flags |= PostingsEnum.OFFSETS;
            }

            if (alwaysTestMax || doCheckPayloads || random.NextInt(3) == 1)
            {
                flags |= PostingsEnum.PAYLOADS;
            }

            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("  get DocsEnum flags=" + flags);
            }

            threadState.reusePostingsEnum = termsEnum.Postings(prevPostingsEnum, flags);
            postingsEnum = threadState.reusePostingsEnum;
        }

        AssertNotNull("null DocsEnum", postingsEnum);
        int initialDocID = postingsEnum.DocID();
        AssertEquals("initial docID should be -1: " + postingsEnum, -1, initialDocID);
        if (LuceneTestCase.VERBOSE)
        {
            if (prevPostingsEnum == null)
            {
                DummySystem.@out.Println("  got enum=" + postingsEnum);
            }
            else if (prevPostingsEnum == postingsEnum)
            {
                DummySystem.@out.Println("  got reuse enum=" + postingsEnum);
            }
            else
            {
                DummySystem.@out.Println("  got enum=" + postingsEnum + " (reuse of " + prevPostingsEnum + " failed)");
            }
        }

        // 10% of the time don't consume all docs:
        int stopAt;
        if (!alwaysTestMax && options.Contains(Option.PARTIAL_DOC_CONSUME) && expected.docFreq > 1 && random.NextInt(10) == 7)
        {
            stopAt = random.NextInt(expected.docFreq - 1);
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("  will not consume all docs (" + stopAt + " vs " + expected.docFreq + ")");
            }
        }
        else
        {
            stopAt = expected.docFreq;
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("  consume all docs");
            }
        }

        double skipChance = alwaysTestMax ? 0.5 : random.NextDouble();
        int numSkips = expected.docFreq < 3 ? 1 : TestUtil.NextInt(random, 1, Math.Min(20, expected.docFreq / 3));
        int skipInc = expected.docFreq / numSkips;
        int skipDocInc = maxDoc / numSkips;
        // Sometimes do 100% skipping:
        bool doAllSkipping = options.Contains(Option.SKIPPING) && random.NextInt(7) == 1;
        double freqAskChance = alwaysTestMax ? 1.0 : random.NextDouble();
        double payloadCheckChance = alwaysTestMax ? 1.0 : random.NextDouble();
        double offsetCheckChance = alwaysTestMax ? 1.0 : random.NextDouble();
        if (LuceneTestCase.VERBOSE)
        {
            if (options.Contains(Option.SKIPPING))
            {
                DummySystem.@out.Println("  skipChance=" + skipChance + " numSkips=" + numSkips);
            }
            else
            {
                DummySystem.@out.Println("  no skipping");
            }

            if (doCheckFreqs)
            {
                DummySystem.@out.Println("  freqAskChance=" + freqAskChance);
            }

            if (doCheckPayloads)
            {
                DummySystem.@out.Println("  payloadCheckChance=" + payloadCheckChance);
            }

            if (doCheckOffsets)
            {
                DummySystem.@out.Println("  offsetCheckChance=" + offsetCheckChance);
            }
        }

        while (expected.upto <= stopAt)
        {
            if (expected.upto == stopAt)
            {
                if (stopAt == expected.docFreq)
                {
                    AssertEquals("DocsEnum should have ended but didn't", PostingsEnum.NO_MORE_DOCS, postingsEnum.NextDoc());
                    // Common bug is to forget to set this.doc=NO_MORE_DOCS in the enum!:
                    AssertEquals("DocsEnum should have ended but didn't", PostingsEnum.NO_MORE_DOCS, postingsEnum.DocID());
                }

                break;
            }

            if (options.Contains(Option.SKIPPING) && (doAllSkipping || random.NextDouble() <= skipChance))
            {
                int targetDocID = -1;
                if (expected.upto < stopAt && random.NextBoolean())
                {
                    // Pick target we know exists:
                    int skipCount = TestUtil.NextInt(random, 1, skipInc);
                    for (int skip = 0; skip < skipCount; skip++)
                    {
                        if (expected.NextDoc() == PostingsEnum.NO_MORE_DOCS)
                        {
                            break;
                        }
                    }
                }
                else
                {
                    // Pick random target (might not exist):
                    int skipDocIDs = TestUtil.NextInt(random, 1, skipDocInc);
                    if (skipDocIDs > 0)
                    {
                        targetDocID = expected.DocID() + skipDocIDs;
                        expected.Advance(targetDocID);
                    }
                }

                if (expected.upto >= stopAt)
                {
                    int target = random.NextBoolean() ? maxDoc : PostingsEnum.NO_MORE_DOCS;
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("  now advance to end (target=" + target + ")");
                    }

                    AssertEquals("DocsEnum should have ended but didn't", PostingsEnum.NO_MORE_DOCS, postingsEnum.Advance(target));
                    break;
                }
                else
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        if (targetDocID != -1)
                        {
                            DummySystem.@out.Println("  now advance to random target=" + targetDocID + " (" + expected.upto + " of " + stopAt + ") current=" + postingsEnum.DocID());
                        }
                        else
                        {
                            DummySystem.@out.Println("  now advance to known-exists target=" + expected.DocID() + " (" + expected.upto + " of " + stopAt + ") current=" + postingsEnum.DocID());
                        }
                    }

                    int docID = postingsEnum.Advance(targetDocID != -1 ? targetDocID : expected.DocID());
                    AssertEquals("docID is wrong", expected.DocID(), docID);
                }
            }
            else
            {
                expected.NextDoc();
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("  now nextDoc to " + expected.DocID() + " (" + expected.upto + " of " + stopAt + ")");
                }

                int docID = postingsEnum.NextDoc();
                AssertEquals("docID is wrong", expected.DocID(), docID);
                if (docID == PostingsEnum.NO_MORE_DOCS)
                {
                    break;
                }
            }

            if (doCheckFreqs && random.NextDouble() <= freqAskChance)
            {
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("    now freq()=" + expected.Freq());
                }

                int freq = postingsEnum.Freq();
                AssertEquals("freq is wrong", expected.Freq(), freq);
            }

            if (doCheckPositions)
            {
                int freq = postingsEnum.Freq();
                int numPosToConsume;
                if (!alwaysTestMax && options.Contains(Option.PARTIAL_POS_CONSUME) && random.NextInt(5) == 1)
                {
                    numPosToConsume = random.NextInt(freq);
                }
                else
                {
                    numPosToConsume = freq;
                }

                for (int i = 0; i < numPosToConsume; i++)
                {
                    int pos = expected.NextPosition();
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("    now nextPosition to " + pos);
                    }

                    AssertEquals("position is wrong", pos, postingsEnum.NextPosition());
                    if (doCheckPayloads)
                    {
                        BytesRef expectedPayload = expected.GetPayload();
                        if (random.NextDouble() <= payloadCheckChance)
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("      now check expectedPayload length=" + (expectedPayload == null ? 0 : expectedPayload.length));
                            }

                            if (expectedPayload == null || expectedPayload.length == 0)
                            {
                                AssertNull("should not have payload", postingsEnum.GetPayload());
                            }
                            else
                            {
                                BytesRef payload = postingsEnum.GetPayload();
                                AssertNotNull("should have payload but doesn't", payload);
                                AssertEquals("payload length is wrong", expectedPayload.length, payload.length);
                                for (int byteUpto = 0; byteUpto < expectedPayload.length; byteUpto++)
                                {
                                    AssertEquals("payload bytes are wrong", expectedPayload.bytes[expectedPayload.offset + byteUpto], payload.bytes[payload.offset + byteUpto]);
                                }

                                // make a deep copy
                                payload = BytesRef.DeepCopyOf(payload);
                                AssertEquals("2nd call to getPayload returns something different!", payload, postingsEnum.GetPayload());
                            }
                        }
                        else
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("      skip check payload length=" + (expectedPayload == null ? 0 : expectedPayload.length));
                            }
                        }
                    }

                    if (doCheckOffsets)
                    {
                        if (random.NextDouble() <= offsetCheckChance)
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("      now check offsets: startOff=" + expected.StartOffset() + " endOffset=" + expected.EndOffset());
                            }

                            AssertEquals("startOffset is wrong", expected.StartOffset(), postingsEnum.StartOffset());
                            AssertEquals("endOffset is wrong", expected.EndOffset(), postingsEnum.EndOffset());
                        }
                        else
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("      skip check offsets");
                            }
                        }
                    }
                    else if (!fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS))
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("      now check offsets are -1");
                        }

                        AssertEquals("startOffset isn't -1", -1, postingsEnum.StartOffset());
                        AssertEquals("endOffset isn't -1", -1, postingsEnum.EndOffset());
                    }
                }
            }
        }

        if (options.Contains(Option.SKIPPING))
        {
            IntToLongFunction docToNorm;
            if (fieldInfo.HasNorms())
            {
                docToNorm = DOC_TO_NORM;
            }
            else
            {
                docToNorm = ((_) => 1L);
            }

            // First check impacts and block uptos
            int max = -1;
            IList<Lucene.Codecs.Impact> impactsCopy = null;
            int flags = PostingsEnum.FREQS;
            if (doCheckPositions)
            {
                flags |= (ushort)PostingsEnum.POSITIONS;
                if (doCheckOffsets)
                {
                    flags |= (ushort)PostingsEnum.OFFSETS;
                }

                if (doCheckPayloads)
                {
                    flags |= (ushort)PostingsEnum.PAYLOADS;
                }
            }

            ImpactsEnum impactsEnum = termsEnum.Impacts(flags);
            PostingsEnum postings = termsEnum.Postings(null, flags);
            for (int doc = impactsEnum.NextDoc();; doc = impactsEnum.NextDoc())
            {
                AssertEquals(postings.NextDoc(), doc);
                if (doc == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                int freq = postings.Freq();
                AssertEquals("freq is wrong", freq, impactsEnum.Freq());
                for (int i = 0; i < freq; ++i)
                {
                    int pos = postings.NextPosition();
                    AssertEquals("position is wrong", pos, impactsEnum.NextPosition());
                    if (doCheckOffsets)
                    {
                        AssertEquals("startOffset is wrong", postings.StartOffset(), impactsEnum.StartOffset());
                        AssertEquals("endOffset is wrong", postings.EndOffset(), impactsEnum.EndOffset());
                    }

                    if (doCheckPayloads)
                    {
                        AssertEquals("payload is wrong", postings.GetPayload(), impactsEnum.GetPayload());
                    }
                }

                if (doc > max)
                {
                    impactsEnum.AdvanceShallow(doc);
                    Impacts impacts = impactsEnum.GetImpacts();
                    INDEX_PACKAGE_ACCESS.CheckImpacts(impacts, doc);
                    impactsCopy = CopyOf(impacts.GetImpacts(0));
                }

                freq = impactsEnum.Freq();
                long norm = docToNorm(doc);
                int idx = impactsCopy.BinarySearch(new Lucene.Codecs.Impact(freq, norm), Comparator.Comparing<Lucene.Codecs.Impact, int>(((i) => i.freq)));
                if (idx < 0)
                {
                    idx = -1 - idx;
                }

                AssertTrue("Got " + new Lucene.Codecs.Impact(freq, norm) + " in postings, but no impact triggers equal or better scores in " + impactsCopy, idx <= impactsCopy.Count && impactsCopy[idx].norm <= norm);
            }

            // Now check advancing
            impactsEnum = termsEnum.Impacts(flags);
            postings = termsEnum.Postings(postings, flags);
            max = -1;
            while (true)
            {
                int doc = impactsEnum.DocID();
                bool advance;
                int target;
                if (random.NextBoolean())
                {
                    advance = false;
                    target = doc + 1;
                }
                else
                {
                    advance = true;
                    int delta = Math.Min(1 + random.NextInt(512), DocIdSetIterator.NO_MORE_DOCS - doc);
                    target = impactsEnum.DocID() + delta;
                }

                if (target > max && random.NextBoolean())
                {
                    int delta = Math.Min(random.NextInt(512), DocIdSetIterator.NO_MORE_DOCS - target);
                    max = target + delta;
                    impactsEnum.AdvanceShallow(target);
                    Impacts impacts = impactsEnum.GetImpacts();
                    INDEX_PACKAGE_ACCESS.CheckImpacts(impacts, target);
                    impactsCopy = Collections.SingletonList(new Lucene.Codecs.Impact(int.MaxValue, 1L));
                    for (int level = 0; level < impacts.NumLevels(); ++level)
                    {
                        if (impacts.GetDocIdUpTo(level) >= max)
                        {
                            impactsCopy = CopyOf(impacts.GetImpacts(level));
                            break;
                        }
                    }
                }

                if (advance)
                {
                    doc = impactsEnum.Advance(target);
                }
                else
                {
                    doc = impactsEnum.NextDoc();
                }

                AssertEquals(postings.Advance(target), doc);
                if (doc == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                int freq = postings.Freq();
                AssertEquals("freq is wrong", freq, impactsEnum.Freq());
                for (int i = 0; i < postings.Freq(); ++i)
                {
                    int pos = postings.NextPosition();
                    AssertEquals("position is wrong", pos, impactsEnum.NextPosition());
                    if (doCheckOffsets)
                    {
                        AssertEquals("startOffset is wrong", postings.StartOffset(), impactsEnum.StartOffset());
                        AssertEquals("endOffset is wrong", postings.EndOffset(), impactsEnum.EndOffset());
                    }

                    if (doCheckPayloads)
                    {
                        AssertEquals("payload is wrong", postings.GetPayload(), impactsEnum.GetPayload());
                    }
                }

                if (doc > max)
                {
                    int delta = Math.Min(1 + random.NextInt(512), DocIdSetIterator.NO_MORE_DOCS - doc);
                    max = doc + delta;
                    Impacts impacts = impactsEnum.GetImpacts();
                    INDEX_PACKAGE_ACCESS.CheckImpacts(impacts, doc);
                    impactsCopy = Collections.SingletonList(new Lucene.Codecs.Impact(int.MaxValue, 1L));
                    for (int level = 0; level < impacts.NumLevels(); ++level)
                    {
                        if (impacts.GetDocIdUpTo(level) >= max)
                        {
                            impactsCopy = CopyOf(impacts.GetImpacts(level));
                            break;
                        }
                    }
                }

                freq = impactsEnum.Freq();
                long norm = docToNorm(doc);
                int idx = impactsCopy.BinarySearch(new Lucene.Codecs.Impact(freq, norm), Comparator.Comparing<Lucene.Codecs.Impact, int>(((i) => i.freq)));
                if (idx < 0)
                {
                    idx = -1 - idx;
                }

                AssertTrue("Got " + new Lucene.Codecs.Impact(freq, norm) + " in postings, but no impact triggers equal or better scores in " + impactsCopy, idx <= impactsCopy.Count && impactsCopy[idx].norm <= norm);
            }
        }

        if (options.Contains(Option.INTO_BIT_SET))
        {
            int flags = PostingsEnum.FREQS;
            if (doCheckPositions)
            {
                flags |= PostingsEnum.POSITIONS;
                if (doCheckOffsets)
                {
                    flags |= PostingsEnum.OFFSETS;
                }

                if (doCheckPayloads)
                {
                    flags |= PostingsEnum.PAYLOADS;
                }
            }

            PostingsEnum pe1 = termsEnum.Postings(null, flags);
            if (random.NextBoolean())
            {
                pe1.Advance(maxDoc / 2);
                pe1 = termsEnum.Postings(pe1, flags);
            }

            PostingsEnum pe2 = termsEnum.Postings(null, flags);
            FixedBitSet set1 = new FixedBitSet(1024);
            FixedBitSet set2 = new FixedBitSet(1024);
            while (true)
            {
                pe1.NextDoc();
                pe2.NextDoc();
                int offset = TestUtil.NextInt(random, Math.Max(0, pe1.DocID() - set1.Length()), pe1.DocID());
                int upTo = offset + random.NextInt(set1.Length());
                pe1.IntoBitSet(upTo, set1, offset);
                for (int d = pe2.DocID(); d < upTo; d = pe2.NextDoc())
                {
                    set2.Set(d - offset);
                }

                AssertEquals(set1, set2);
                AssertEquals(pe1.DocID(), pe2.DocID());
                if (pe1.DocID() == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                set1.Clear();
                set2.Clear();
            }
        }

        if (options.Contains(Option.NEXT_DOCS_AND_FREQS))
        {
            int flags = PostingsEnum.FREQS;
            if (doCheckPositions)
            {
                flags |= PostingsEnum.POSITIONS;
                if (doCheckOffsets)
                {
                    flags |= PostingsEnum.OFFSETS;
                }

                if (doCheckPayloads)
                {
                    flags |= PostingsEnum.PAYLOADS;
                }
            }

            foreach (bool impacts in new bool[]
            {
                false,
                true
            }

            )
            {
                PostingsEnum pe1;
                if (impacts)
                {
                    pe1 = termsEnum.Impacts(flags);
                }
                else
                {
                    pe1 = termsEnum.Postings(null, flags);
                    if (random.NextBoolean())
                    {
                        // test reuse
                        pe1.Advance(maxDoc / 2);
                        pe1 = termsEnum.Postings(pe1, flags);
                    }
                }

                PostingsEnum pe2 = termsEnum.Postings(null, flags);
                pe1.NextDoc();
                pe2.NextDoc();
                DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
                while (true)
                {
                    int curDoc = pe1.DocID();
                    int upTo = TestUtil.NextInt(random, curDoc, (int)(Math.Min(int.MaxValue, curDoc + 512L)));
                    pe1.NextPostings(upTo, buffer);
                    AssertEquals(buffer.size == 0, curDoc >= upTo);
                    for (int i = 0; i < buffer.size; ++i)
                    {
                        AssertTrue(buffer.docs[i] < upTo);
                        AssertEquals(pe2.DocID(), buffer.docs[i]);
                        AssertEquals(0F, pe2.Freq(), buffer.features[i]);
                        pe2.NextDoc();
                    }

                    AssertEquals(pe1.DocID(), pe2.DocID());
                    if (pe1.DocID() == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }
                }
            }
        }
    }

    private static IList<Lucene.Codecs.Impact> CopyOf(FreqAndNormBuffer buffer)
    {
        IList<Lucene.Codecs.Impact> impacts = new List<Lucene.Codecs.Impact>();
        for (int i = 0; i < buffer.size; ++i)
        {
            impacts.Add(new Lucene.Codecs.Impact(buffer.freqs[i], buffer.norms[i]));
        }

        return impacts;
    }

    private class TestThread : ThreadWrapper
    {
        private Fields fieldsSource;
        private readonly EnumSet<Option> options;
        private readonly IndexOptions maxIndexOptions;
        private readonly IndexOptions maxTestOptions;
        private readonly bool alwaysTestMax;
        private RandomPostingsTester postingsTester;
        private readonly Random random;
        public TestThread(Random random, RandomPostingsTester postingsTester, Fields fieldsSource, EnumSet<Option> options, IndexOptions maxTestOptions, IndexOptions maxIndexOptions, bool alwaysTestMax)
        {
            this.random = random;
            this.fieldsSource = fieldsSource;
            this.options = options;
            this.maxTestOptions = maxTestOptions;
            this.maxIndexOptions = maxIndexOptions;
            this.alwaysTestMax = alwaysTestMax;
            this.postingsTester = postingsTester;
        }

        public override void Run()
        {
            try
            {
                try
                {
                    postingsTester.TestTermsOneThread(random, fieldsSource, options, maxTestOptions, maxIndexOptions, alwaysTestMax);
                }
                catch (Exception t)
                {
                    throw;
                }
            }
            finally
            {
                fieldsSource = null;
                postingsTester = null;
            }
        }
    }

    public virtual void TestTerms(Fields fieldsSource, EnumSet<Option> options, IndexOptions maxTestOptions, IndexOptions maxIndexOptions, bool alwaysTestMax)
    {
        if (false && options.Contains(Option.THREADS))
        {
            int numThreads = LuceneTestCase.TEST_NIGHTLY ? TestUtil.NextInt(random, 2, 5) : 2;
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            for (int threadUpto = 0; threadUpto < numThreads; threadUpto++)
            {
                threads[threadUpto] = new TestThread(new Random(random.NextInt()), this, fieldsSource, options, maxTestOptions, maxIndexOptions, alwaysTestMax);
                threads[threadUpto].Start();
            }

            for (int threadUpto = 0; threadUpto < numThreads; threadUpto++)
            {
                threads[threadUpto].Join();
            }
        }
        else
        {
            TestTermsOneThread(random, fieldsSource, options, maxTestOptions, maxIndexOptions, alwaysTestMax);
        }
    }

    private void TestTermsOneThread(Random random, Fields fieldsSource, EnumSet<Option> options, IndexOptions maxTestOptions, IndexOptions maxIndexOptions, bool alwaysTestMax)
    {
        ThreadState threadState = new ThreadState();
        // Test random terms/fields:
        IList<TermState> termStates = new List<TermState>();
        IList<FieldAndTerm> termStateTerms = new List<FieldAndTerm>();
        bool supportsOrds = true;
        Collections.Shuffle(allTerms, random);
        int upto = 0;
        while (upto < allTerms.Count)
        {
            bool useTermState = termStates.Count != 0 && random.NextInt(5) == 1;
            bool useTermOrd = supportsOrds && useTermState == false && random.NextInt(5) == 1;
            FieldAndTerm fieldAndTerm;
            Lucene.Index.TermsEnum termsEnum;
            TermState termState = null;
            if (!useTermState)
            {
                // Seek by random field+term:
                fieldAndTerm = allTerms[upto++];
                if (LuceneTestCase.VERBOSE)
                {
                    if (useTermOrd)
                    {
                        DummySystem.@out.Println("\nTEST: seek to term=" + fieldAndTerm.field + ":" + fieldAndTerm.term.Utf8ToString() + " using ord=" + fieldAndTerm.ord);
                    }
                    else
                    {
                        DummySystem.@out.Println("\nTEST: seek to term=" + fieldAndTerm.field + ":" + fieldAndTerm.term.Utf8ToString());
                    }
                }
            }
            else
            {
                // Seek by previous saved TermState
                int idx = random.NextInt(termStates.Count);
                fieldAndTerm = termStateTerms[idx];
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: seek using TermState to term=" + fieldAndTerm.field + ":" + fieldAndTerm.term.Utf8ToString());
                }

                termState = termStates[idx];
            }

            Terms terms = fieldsSource.Terms(fieldAndTerm.field);
            AssertNotNull(terms);
            termsEnum = terms.GetEnumerator();
            if (!useTermState)
            {
                if (useTermOrd)
                {
                    // Try seek by ord sometimes:
                    try
                    {
                        termsEnum.SeekExact(fieldAndTerm.ord);
                    }
                    catch (NotSupportedException _)
                    {
                        supportsOrds = false;
                        AssertTrue(termsEnum.SeekExact(fieldAndTerm.term));
                    }
                }
                else
                {
                    AssertTrue(termsEnum.SeekExact(fieldAndTerm.term));
                }
            }
            else
            {
                termsEnum.SeekExact(fieldAndTerm.term, termState);
            }

            // check we really seek()ed to the right place
            AssertEquals(fieldAndTerm.term, termsEnum.Term());
            long termOrd;
            if (supportsOrds)
            {
                try
                {
                    termOrd = termsEnum.Ord();
                }
                catch (NotSupportedException _)
                {
                    supportsOrds = false;
                    termOrd = -1;
                }
            }
            else
            {
                termOrd = -1;
            }

            if (termOrd != -1)
            {
                // PostingsFormat supports ords
                AssertEquals(fieldAndTerm.ord, termsEnum.Ord());
            }

            bool savedTermState = false;
            if (options.Contains(Option.TERM_STATE) && !useTermState && random.NextInt(5) == 1)
            {
                // Save away this TermState:
                termStates.Add(termsEnum.TermState());
                termStateTerms.Add(fieldAndTerm);
                savedTermState = true;
            }

            VerifyEnum(random, threadState, fieldAndTerm.field, fieldAndTerm.term, termsEnum, maxTestOptions, maxIndexOptions, options, alwaysTestMax);
            // Sometimes save term state after pulling the enum:
            if (options.Contains(Option.TERM_STATE) && !useTermState && !savedTermState && random.NextInt(5) == 1)
            {
                // Save away this TermState:
                termStates.Add(termsEnum.TermState());
                termStateTerms.Add(fieldAndTerm);
                useTermState = true;
            }

            // 10% of the time make sure you can pull another enum
            // from the same term:
            if (alwaysTestMax || random.NextInt(10) == 7)
            {
                // Try same term again
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("TEST: try enum again on same term");
                }

                VerifyEnum(random, threadState, fieldAndTerm.field, fieldAndTerm.term, termsEnum, maxTestOptions, maxIndexOptions, options, alwaysTestMax);
            }
        }

        // Test Terms.intersect:
        foreach (string field in fields.KeySet())
        {
            while (true)
            {
                Lucene.Util.Automaton.Automaton a = AutomatonTestUtil.RandomAutomaton(random);
                a = Operations.Determinize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
                CompiledAutomaton ca = new CompiledAutomaton(a, false, true, false);
                if (ca.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
                {
                    // Keep retrying until we get an A that will really "use" the PF's intersect code:
                    continue;
                }

                BytesRef startTerm = null;
                if (random.NextBoolean())
                {
                    RandomAcceptedStrings ras = new RandomAcceptedStrings(a);
                    for (int iter = 0; iter < 100; iter++)
                    {
                        int[] codePoints = ras.GetRandomAcceptedString(random);
                        if (codePoints.Length == 0)
                        {
                            continue;
                        }

                        startTerm = new BytesRef(UnicodeUtil.NewString(codePoints, 0, codePoints.Length));
                        break;
                    }

                    // Don't allow empty string startTerm:
                    if (startTerm == null)
                    {
                        continue;
                    }
                }

                Lucene.Index.TermsEnum intersected = fieldsSource.Terms(field).Intersect(ca, startTerm);
                HashSet<BytesRef> intersectedTerms = new HashSet<BytesRef>();
                BytesRef term;
                while ((term = intersected.Next()) != null)
                {
                    if (startTerm != null)
                    {
                        // NOTE: not <=
                        AssertTrue(startTerm.CompareTo(term) < 0);
                    }

                    intersectedTerms.Add(BytesRef.DeepCopyOf(term));
                    VerifyEnum(random, threadState, field, term, intersected, maxTestOptions, maxIndexOptions, options, alwaysTestMax);
                }

                if (ca.runAutomaton == null)
                {
                    AssertTrue(intersectedTerms.IsEmpty());
                }
                else
                {
                    foreach (BytesRef term2 in fields[field].KeySet())
                    {
                        bool expected;
                        if (startTerm != null && startTerm.CompareTo(term2) >= 0)
                        {
                            expected = false;
                        }
                        else
                        {
                            expected = ((ByteRunnable)ca.runAutomaton).Run(term2.bytes, term2.offset, term2.length);
                        }

                        AssertEquals("term=" + term2, expected, intersectedTerms.Contains(term2));
                    }
                }

                break;
            }
        }
    }

    public virtual void TestFields(Fields fields)
    {
        IEnumerator<string> iterator = fields.GetEnumerator();
        while (iterator.MoveNext())
        {
            string? dummy = iterator.Current;
            try
            {
                throw new NotImplementedException("Do something with remove check");
                //iterator.Remove();
                throw new InvalidOperationException("Fields.iterator() allows for removal");
            }
            catch (NotSupportedException _)
            {
            }
        }
        AssertFalse(iterator.MoveNext());
        LuceneTestCase.ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), () => iterator.Next());
    }

    /// <summary>
    /// Indexes all fields/terms at the specified IndexOptions, and fully tests at that IndexOptions.
    /// </summary>
    public virtual void TestFull(Codec codec, System.IO.FileSystemInfo path, IndexOptions options, bool withPayloads)
    {
        Lucene.Store.Directory dir = LuceneTestCase.NewFSDirectory(path);
        // TODO test thread safety of buildIndex too
        FieldsProducer fieldsProducer = BuildIndex(codec, dir, options, withPayloads, true);
        TestFields(fieldsProducer);
        IndexOptions[] allOptions = Enum.GetValues<IndexOptions>();
        int maxIndexOption = DummyArrays.AsList(allOptions).IndexOf(options);
        for (int i = 0; i <= maxIndexOption; i++)
        {
            TestTerms(fieldsProducer, EnumSet<Option>.AllOf(typeof(Option)), allOptions[i], options, true);
            if (withPayloads)
            {
                // If we indexed w/ payloads, also test enums w/o accessing payloads:
                TestTerms(fieldsProducer, EnumSet<Option>.ComplementOf(EnumSet<Option>.Of(Option.PAYLOADS)), allOptions[i], options, true);
            }
        }

        fieldsProducer.Dispose();
        dir.Dispose();
    }
}
