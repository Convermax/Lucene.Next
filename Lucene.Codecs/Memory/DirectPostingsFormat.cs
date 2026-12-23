using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Codecs.Memory;
public sealed class DirectPostingsFormat : PostingsFormat
{
    private readonly int minSkipCount;
    private readonly int lowFreqCutoff;
    private static readonly int DEFAULT_MIN_SKIP_COUNT = 8;
    private static readonly int DEFAULT_LOW_FREQ_CUTOFF = 32;
    public DirectPostingsFormat() : this(DEFAULT_MIN_SKIP_COUNT, DEFAULT_LOW_FREQ_CUTOFF)
    {
    }

    /// <summary>
    /// minSkipCount is how many terms in a row must have the same prefix before we put a skip pointer
    /// down. Terms with docFreq &lt;= lowFreqCutoff will use a single int[] to hold all docs, freqs,
    /// position and offsets; terms with higher docFreq will use separate arrays.
    /// </summary>
    public DirectPostingsFormat(int minSkipCount, int lowFreqCutoff) : base("Direct")
    {
        this.minSkipCount = minSkipCount;
        this.lowFreqCutoff = lowFreqCutoff;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return PostingsFormat.ForName("Lucene104").FieldsConsumer(state);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        FieldsProducer postings = PostingsFormat.ForName("Lucene104").FieldsProducer(state);
        if (state.context.DoContext() != IOContext.Context.MERGE)
        {
            FieldsProducer loadedPostings;
            try
            {
                postings.CheckIntegrity(null);
                loadedPostings = new DirectFields(state, postings, minSkipCount, lowFreqCutoff);
            }
            finally
            {
                postings.Dispose();
            }

            return loadedPostings;
        }
        else
        {
            // Don't load postings for merge:
            return postings;
        }
    }

    private sealed class DirectFields : FieldsProducer
    {
        private readonly IDictionary<string, DirectField> fields = new TreeMap<string, DirectField>();
        public DirectFields(SegmentReadState state, Fields fields, int minSkipCount, int lowFreqCutoff)
        {
            foreach (string field in fields)
            {
                this.fields.Put(field, new DirectField(state, field, fields.Terms(field), minSkipCount, lowFreqCutoff));
            }
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            return fields.GetValueOrDefaultNullable(field);
        }

        public override int Size()
        {
            return fields.Count;
        }

        public override void Dispose()
        {
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(fields=" + fields.Count + ")";
        }
    }

    private sealed class DirectField : Terms, Accountable
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DirectField));
        private abstract class TermAndSkip : Accountable
        {
            public int[] skips;
            public abstract long RamBytesUsed();
        }

        private sealed class LowFreqTerm : TermAndSkip
        {
            private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(HighFreqTerm));
            public readonly int[] postings;
            public readonly byte[] payloads;
            public readonly int docFreq;
            public readonly int totalTermFreq;
            public LowFreqTerm(int[] postings, byte[] payloads, int docFreq, int totalTermFreq)
            {
                this.postings = postings;
                this.payloads = payloads;
                this.docFreq = docFreq;
                this.totalTermFreq = totalTermFreq;
            }

            public override long RamBytesUsed()
            {
                return BASE_RAM_BYTES_USED + ((postings != null) ? RamUsageEstimator.SizeOf(postings) : 0) + ((payloads != null) ? RamUsageEstimator.SizeOf(payloads) : 0);
            }
        }

        // TODO: maybe specialize into prx/no-prx/no-frq cases?
        private sealed class HighFreqTerm : TermAndSkip
        {
            private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(HighFreqTerm));
            public readonly long totalTermFreq;
            public readonly int[] docIDs;
            public readonly int[] freqs;
            public readonly int[][] positions;
            public readonly byte[][][] payloads;
            public HighFreqTerm(int[] docIDs, int[] freqs, int[][] positions, byte[][][] payloads, long totalTermFreq)
            {
                this.docIDs = docIDs;
                this.freqs = freqs;
                this.positions = positions;
                this.payloads = payloads;
                this.totalTermFreq = totalTermFreq;
            }

            public override long RamBytesUsed()
            {
                long sizeInBytes = BASE_RAM_BYTES_USED;
                sizeInBytes += (docIDs != null) ? RamUsageEstimator.SizeOf(docIDs) : 0;
                sizeInBytes += (freqs != null) ? RamUsageEstimator.SizeOf(freqs) : 0;
                if (positions != null)
                {
                    sizeInBytes += RamUsageEstimator.ShallowSizeOf(positions);
                    foreach (int[] position in positions)
                    {
                        sizeInBytes += (position != null) ? RamUsageEstimator.SizeOf(position) : 0;
                    }
                }

                if (payloads != null)
                {
                    sizeInBytes += RamUsageEstimator.ShallowSizeOf(payloads);
                    foreach (byte[][] payload in payloads)
                    {
                        if (payload != null)
                        {
                            sizeInBytes += RamUsageEstimator.ShallowSizeOf(payload);
                            foreach (byte[] pload in payload)
                            {
                                sizeInBytes += (pload != null) ? RamUsageEstimator.SizeOf(pload) : 0;
                            }
                        }
                    }
                }

                return sizeInBytes;
            }
        }

        private readonly byte[] termBytes;
        private readonly int[] termOffsets;
        private readonly int[] skips;
        private readonly int[] skipOffsets;
        private readonly TermAndSkip[] terms;
        private readonly bool hasFreq;
        private readonly bool hasPos;
        private readonly bool hasOffsets;
        private readonly bool hasPayloads;
        private readonly long sumTotalTermFreq;
        private readonly int docCount;
        private readonly long sumDocFreq;
        private int skipCount;
        // TODO: maybe make a separate builder?  These are only
        // used during load:
        private int count;
        private int[] sameCounts = new int[10];
        private readonly int minSkipCount;
        private sealed class IntArrayWriter
        {
            private int[] ints = new int[10];
            private int upto;
            public void Add(int value)
            {
                if (ints.Length == upto)
                {
                    ints = ArrayUtil.Grow(ints);
                }

                ints[upto++] = value;
            }

            public int[] Get()
            {
                int[] arr = ArrayUtil.CopyOfSubArray(ints, 0, upto);
                upto = 0;
                return arr;
            }
        }

        public DirectField(SegmentReadState state, string field, Terms termsIn, int minSkipCount, int lowFreqCutoff)
        {
            FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
            sumTotalTermFreq = termsIn.GetSumTotalTermFreq();
            sumDocFreq = termsIn.GetSumDocFreq();
            docCount = termsIn.GetDocCount();
            int numTerms = (int)(termsIn.Size());
            if (numTerms == -1)
            {
                throw new ArgumentException("codec does not provide Terms.size()");
            }

            terms = new TermAndSkip[numTerms];
            termOffsets = new int[1 + numTerms];
            byte[] termBytes = new byte[1024];
            this.minSkipCount = minSkipCount;
            hasFreq = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
            hasPos = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            hasOffsets = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            hasPayloads = fieldInfo.HasPayloads();
            BytesRef term;
            PostingsEnum postingsEnum = null;
            PostingsEnum docsAndPositionsEnum = null;
            Lucene.Index.TermsEnum termsEnum = termsIn.GetEnumerator();
            int termOffset = 0;
            IntArrayWriter scratch = new IntArrayWriter();
            // Used for payloads, if any:
            ByteBuffersDataOutput ros = ByteBuffersDataOutput.NewResettableInstance();
            while ((term = termsEnum.Next()) != null)
            {
                int docFreq = termsEnum.DocFreq();
                long totalTermFreq = termsEnum.TotalTermFreq();
                termOffsets[count] = termOffset;
                if (termBytes.Length < (termOffset + term.length))
                {
                    termBytes = ArrayUtil.Grow(termBytes, termOffset + term.length);
                }

                Array.Copy(term.bytes, term.offset, termBytes, termOffset, term.length);
                termOffset += term.length;
                termOffsets[count + 1] = termOffset;
                if (hasPos)
                {
                    docsAndPositionsEnum = termsEnum.Postings(docsAndPositionsEnum, PostingsEnum.ALL);
                }
                else
                {
                    postingsEnum = termsEnum.Postings(postingsEnum);
                }

                TermAndSkip ent;
                PostingsEnum postingsEnum2;
                if (hasPos)
                {
                    postingsEnum2 = docsAndPositionsEnum;
                }
                else
                {
                    postingsEnum2 = postingsEnum;
                }

                int docID;
                if (docFreq <= lowFreqCutoff)
                {
                    ros.Reset();
                    // Pack postings for low-freq terms into a single int[]:
                    while ((docID = postingsEnum2.NextDoc()) != PostingsEnum.NO_MORE_DOCS)
                    {
                        scratch.Add(docID);
                        if (hasFreq)
                        {
                            int freq = postingsEnum2.Freq();
                            scratch.Add(freq);
                            if (hasPos)
                            {
                                for (int pos = 0; pos < freq; pos++)
                                {
                                    scratch.Add(docsAndPositionsEnum.NextPosition());
                                    if (hasOffsets)
                                    {
                                        scratch.Add(docsAndPositionsEnum.StartOffset());
                                        scratch.Add(docsAndPositionsEnum.EndOffset());
                                    }

                                    if (hasPayloads)
                                    {
                                        BytesRef payload = docsAndPositionsEnum.GetPayload();
                                        if (payload != null)
                                        {
                                            scratch.Add(payload.length);
                                            ros.WriteBytes(payload.bytes, payload.offset, payload.length);
                                        }
                                        else
                                        {
                                            scratch.Add(0);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    byte[] payloads = hasPayloads ? ros.ToArrayCopy() : null;
                    int[] postings = scratch.Get();
                    ent = new LowFreqTerm(postings, payloads, docFreq, (int)(totalTermFreq));
                }
                else
                {
                    int[] docs = new int[docFreq];
                    int[] freqs;
                    int[][] positions;
                    byte[][][] payloads;
                    if (hasFreq)
                    {
                        freqs = new int[docFreq];
                        if (hasPos)
                        {
                            positions = new int[docFreq][];
                            if (hasPayloads)
                            {
                                payloads = new byte[docFreq][][];
                            }
                            else
                            {
                                payloads = null;
                            }
                        }
                        else
                        {
                            positions = null;
                            payloads = null;
                        }
                    }
                    else
                    {
                        freqs = null;
                        positions = null;
                        payloads = null;
                    }

                    // Use separate int[] for the postings for high-freq
                    // terms:
                    int upto = 0;
                    while ((docID = postingsEnum2.NextDoc()) != PostingsEnum.NO_MORE_DOCS)
                    {
                        docs[upto] = docID;
                        if (hasFreq)
                        {
                            int freq = postingsEnum2.Freq();
                            freqs[upto] = freq;
                            if (hasPos)
                            {
                                int mult;
                                if (hasOffsets)
                                {
                                    mult = 3;
                                }
                                else
                                {
                                    mult = 1;
                                }

                                if (hasPayloads)
                                {
                                    payloads[upto] = new byte[freq][];
                                }

                                positions[upto] = new int[mult * freq];
                                int posUpto = 0;
                                for (int pos = 0; pos < freq; pos++)
                                {
                                    positions[upto][posUpto] = docsAndPositionsEnum.NextPosition();
                                    if (hasPayloads)
                                    {
                                        BytesRef payload = docsAndPositionsEnum.GetPayload();
                                        if (payload != null)
                                        {
                                            payloads[upto][pos] = ArrayUtil.CopyOfSubArray(payload.bytes, payload.offset, payload.offset + payload.length);
                                        }
                                    }

                                    posUpto++;
                                    if (hasOffsets)
                                    {
                                        positions[upto][posUpto++] = docsAndPositionsEnum.StartOffset();
                                        positions[upto][posUpto++] = docsAndPositionsEnum.EndOffset();
                                    }
                                }
                            }
                        }

                        upto++;
                    }

                    if (Asserts.Enabled && !(upto == docFreq))
                        throw new InvalidOperationException("upto==docFreq");
                    ent = new HighFreqTerm(docs, freqs, positions, payloads, totalTermFreq);
                }

                terms[count] = ent;
                SetSkips(count, termBytes);
                count++;
            }

            // End sentinel:
            termOffsets[count] = termOffset;
            FinishSkips();
            this.termBytes = ArrayUtil.CopyOfSubArray(termBytes, 0, termOffset);
            // Pack skips:
            this.skips = new int[skipCount];
            this.skipOffsets = new int[1 + numTerms];
            int skipOffset = 0;
            for (int i = 0; i < numTerms; i++)
            {
                int[] termSkips = terms[i].skips;
                skipOffsets[i] = skipOffset;
                if (termSkips != null)
                {
                    Array.Copy(termSkips, 0, skips, skipOffset, termSkips.Length);
                    skipOffset += termSkips.Length;
                    terms[i].skips = null;
                }
            }

            this.skipOffsets[numTerms] = skipOffset;
            if (Asserts.Enabled && !(skipOffset == skipCount))
                throw new InvalidOperationException("skipOffset==skipCount");
        }

        public long RamBytesUsed()
        {
            long sizeInBytes = BASE_RAM_BYTES_USED;
            sizeInBytes += ((termBytes != null) ? RamUsageEstimator.SizeOf(termBytes) : 0);
            sizeInBytes += ((termOffsets != null) ? RamUsageEstimator.SizeOf(termOffsets) : 0);
            sizeInBytes += ((skips != null) ? RamUsageEstimator.SizeOf(skips) : 0);
            sizeInBytes += ((skipOffsets != null) ? RamUsageEstimator.SizeOf(skipOffsets) : 0);
            sizeInBytes += ((sameCounts != null) ? RamUsageEstimator.SizeOf(sameCounts) : 0);
            if (terms != null)
            {
                sizeInBytes += RamUsageEstimator.ShallowSizeOf(terms);
                foreach (TermAndSkip termAndSkip in terms)
                {
                    sizeInBytes += (termAndSkip != null) ? termAndSkip.RamBytesUsed() : 0;
                }
            }

            return sizeInBytes;
        }

        public override string ToString()
        {
            return "DirectTerms(terms=" + terms.Length + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
        }

        // Compares in unicode (UTF8) order:
        internal int Compare(int ord, BytesRef other)
        {
            byte[] otherBytes = other.bytes;
            int upto = termOffsets[ord];
            int termLen = termOffsets[1 + ord] - upto;
            int otherUpto = other.offset;
            int stop = upto + Math.Min(termLen, other.length);
            while (upto < stop)
            {
                int diff = (termBytes[upto++] & 0xFF) - (otherBytes[otherUpto++] & 0xFF);
                if (diff != 0)
                {
                    return diff;
                }
            }

            // One is a prefix of the other, or, they are equal:
            return termLen - other.length;
        }

        private void SetSkips(int termOrd, byte[] termBytes)
        {
            int termLength = termOffsets[termOrd + 1] - termOffsets[termOrd];
            if (sameCounts.Length < termLength)
            {
                sameCounts = ArrayUtil.Grow(sameCounts, termLength);
            }

            // Update skip pointers:
            if (termOrd > 0)
            {
                int lastTermLength = termOffsets[termOrd] - termOffsets[termOrd - 1];
                int limit = Math.Min(termLength, lastTermLength);
                int lastTermOffset = termOffsets[termOrd - 1];
                int termOffset = termOffsets[termOrd];
                int i = 0;
                for (; i < limit; i++)
                {
                    if (termBytes[lastTermOffset++] == termBytes[termOffset++])
                    {
                        sameCounts[i]++;
                    }
                    else
                    {
                        for (; i < limit; i++)
                        {
                            if (sameCounts[i] >= minSkipCount)
                            {
                                // Go back and add a skip pointer:
                                SaveSkip(termOrd, sameCounts[i]);
                            }

                            sameCounts[i] = 1;
                        }

                        break;
                    }
                }

                for (; i < lastTermLength; i++)
                {
                    if (sameCounts[i] >= minSkipCount)
                    {
                        // Go back and add a skip pointer:
                        SaveSkip(termOrd, sameCounts[i]);
                    }

                    sameCounts[i] = 0;
                }

                for (int j = limit; j < termLength; j++)
                {
                    sameCounts[j] = 1;
                }
            }
            else
            {
                for (int i = 0; i < termLength; i++)
                {
                    sameCounts[i]++;
                }
            }
        }

        private void FinishSkips()
        {
            if (Asserts.Enabled && !(count == terms.Length))
                throw new InvalidOperationException("count==terms.length");
            int lastTermOffset = termOffsets[count - 1];
            int lastTermLength = termOffsets[count] - lastTermOffset;
            for (int i = 0; i < lastTermLength; i++)
            {
                if (sameCounts[i] >= minSkipCount)
                {
                    // Go back and add a skip pointer:
                    SaveSkip(count, sameCounts[i]);
                }
            }

            // Reverse the skip pointers so they are "nested":
            for (int termID = 0; termID < terms.Length; termID++)
            {
                TermAndSkip term = terms[termID];
                if (term.skips != null && term.skips.Length > 1)
                {
                    for (int pos = 0; pos < term.skips.Length / 2; pos++)
                    {
                        int otherPos = term.skips.Length - pos - 1;
                        int temp = term.skips[pos];
                        term.skips[pos] = term.skips[otherPos];
                        term.skips[otherPos] = temp;
                    }
                }
            }
        }

        private void SaveSkip(int ord, int backCount)
        {
            TermAndSkip term = terms[ord - backCount];
            skipCount++;
            if (term.skips == null)
            {
                term.skips = new int[]
                {
                    ord
                };
            }
            else
            {
                // Normally we'd grow at a slight exponential... but
                // given that the skips themselves are already log(N)
                // we can grow by only 1 and still have amortized
                // linear time:
                int[] newSkips = new int[term.skips.Length + 1];
                Array.Copy(term.skips, 0, newSkips, 0, term.skips.Length);
                term.skips = newSkips;
                term.skips[term.skips.Length - 1] = ord;
            }
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            return new DirectTermsEnum(this);
        }

        public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            if (compiled.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
            {
                throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
            }

            return new DirectIntersectTermsEnum(compiled, startTerm, this);
        }

        public override long Size()
        {
            return terms.Length;
        }

        public override long GetSumTotalTermFreq()
        {
            return sumTotalTermFreq;
        }

        public override long GetSumDocFreq()
        {
            return sumDocFreq;
        }

        public override int GetDocCount()
        {
            return docCount;
        }

        public override bool HasFreqs()
        {
            return hasFreq;
        }

        public override bool HasOffsets()
        {
            return hasOffsets;
        }

        public override bool HasPositions()
        {
            return hasPos;
        }

        public override bool HasPayloads()
        {
            return hasPayloads;
        }

        private sealed class DirectTermsEnum : BaseTermsEnum
        {
            private readonly BytesRef scratch = new BytesRef();
            private int termOrd;
            internal DirectTermsEnum(DirectField pclass)
            {
                this.pclass = pclass;
                termOrd = -1;
            }

            private BytesRef SetTerm()
            {
                scratch.bytes = this.pclass.termBytes;
                scratch.offset = this.pclass.termOffsets[termOrd];
                scratch.length = this.pclass.termOffsets[termOrd + 1] - this.pclass.termOffsets[termOrd];
                return scratch;
            }

            public override BytesRef Next()
            {
                termOrd++;
                if (termOrd < this.pclass.terms.Length)
                {
                    return SetTerm();
                }
                else
                {
                    return null;
                }
            }

            public override TermState TermState()
            {
                OrdTermState state = new OrdTermState();
                state.ord = termOrd;
                return state;
            }

            // If non-negative, exact match; else, -ord-1, where ord
            // is where you would insert the term.
            private int FindTerm(BytesRef term)
            {
                // Just do binary search: should be (constant factor)
                // faster than using the skip list:
                int low = 0;
                int high = this.pclass.terms.Length - 1;
                while (low <= high)
                {
                    int mid = (low + high) >>> 1;
                    int cmp = this.pclass.Compare(mid, term);
                    if (cmp < 0)
                    {
                        low = mid + 1;
                    }
                    else if (cmp > 0)
                    {
                        high = mid - 1;
                    }
                    else
                    {
                        // key found
                        return mid;
                    }
                }

                // key not found.
                return -(low + 1);
            }

            public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
            {
                // TODO: we should use the skip pointers; should be
                // faster than bin search; we should also hold
                // & reuse current state so seeking forwards is
                // faster
                int ord = FindTerm(term);
                // if (DEBUG) {
                //   System.out.println("  find term=" + term.utf8ToString() + " ord=" + ord);
                // }
                if (ord >= 0)
                {
                    termOrd = ord;
                    SetTerm();
                    return SeekStatus.FOUND;
                }
                else if (ord == -this.pclass.terms.Length - 1)
                {
                    return SeekStatus.END;
                }
                else
                {
                    termOrd = -ord - 1;
                    SetTerm();
                    return SeekStatus.NOT_FOUND;
                }
            }

            public override bool SeekExact(BytesRef term)
            {
                // TODO: we should use the skip pointers; should be
                // faster than bin search; we should also hold
                // & reuse current state so seeking forwards is
                // faster
                int ord = FindTerm(term);
                if (ord >= 0)
                {
                    termOrd = ord;
                    SetTerm();
                    return true;
                }
                else
                {
                    return false;
                }
            }

            public override void SeekExact(long ord)
            {
                termOrd = (int)(ord);
                SetTerm();
            }

            public override void SeekExact(BytesRef term, TermState state)
            {
                termOrd = (int)(((OrdTermState)(state)).ord);
                SetTerm();
                if (Asserts.Enabled && !(term.Equals(scratch)))
                    throw new InvalidOperationException("term.Equals(scratch)");
            }

            public override BytesRef Term()
            {
                return scratch;
            }

            public override long Ord()
            {
                return termOrd;
            }

            public override int DocFreq()
            {
                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    return lowFreqTerm.docFreq;
                }
                else
                {
                    return ((HighFreqTerm)(this.pclass.terms[termOrd])).docIDs.Length;
                }
            }

            public override long TotalTermFreq()
            {
                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    return lowFreqTerm.totalTermFreq;
                }
                else
                {
                    return ((HighFreqTerm)(this.pclass.terms[termOrd])).totalTermFreq;
                }
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                // TODO: implement reuse
                // it's hairy!
                // TODO: the logic of which enum impl to choose should be refactored to be simpler...
                if (PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
                {
                    if (this.pclass.terms[termOrd] is LowFreqTerm)
                    {
                        LowFreqTerm term = ((LowFreqTerm)(this.pclass.terms[termOrd]));
                        int[] postings = term.postings;
                        if (this.pclass.hasFreq == false)
                        {
                            LowFreqDocsEnumNoTF docsEnum;
                            if (reuse is LowFreqDocsEnumNoTF reuseEnum)
                            {
                                docsEnum = reuseEnum;
                            }
                            else
                            {
                                docsEnum = new LowFreqDocsEnumNoTF();
                            }

                            return docsEnum.Reset(postings);
                        }
                        else if (this.pclass.hasPos == false)
                        {
                            LowFreqDocsEnumNoPos docsEnum;
                            if (reuse is LowFreqDocsEnumNoPos reuseEnum)
                            {
                                docsEnum = reuseEnum;
                            }
                            else
                            {
                                docsEnum = new LowFreqDocsEnumNoPos();
                            }

                            return docsEnum.Reset(postings);
                        }

                        byte[] payloads = term.payloads;
                        return new LowFreqPostingsEnum(this.pclass.hasOffsets, this.pclass.hasPayloads).Reset(postings, payloads);
                    }
                    else
                    {
                        HighFreqTerm term = (HighFreqTerm)(this.pclass.terms[termOrd]);
                        if (this.pclass.hasPos == false)
                        {
                            return new HighFreqDocsEnum().Reset(term.docIDs, term.freqs);
                        }
                        else
                        {
                            return new HighFreqPostingsEnum(this.pclass.hasOffsets).Reset(term.docIDs, term.freqs, term.positions, term.payloads);
                        }
                    }
                }

                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    int[] postings = lowFreqTerm.postings;
                    if (this.pclass.hasFreq)
                    {
                        if (this.pclass.hasPos)
                        {
                            int posLen;
                            if (this.pclass.hasOffsets)
                            {
                                posLen = 3;
                            }
                            else
                            {
                                posLen = 1;
                            }

                            if (this.pclass.hasPayloads)
                            {
                                posLen++;
                            }

                            LowFreqDocsEnum docsEnum;
                            if (reuse is LowFreqDocsEnum reuseEnum)
                            {
                                docsEnum = reuseEnum;
                                if (!docsEnum.CanReuse(posLen))
                                {
                                    docsEnum = new LowFreqDocsEnum(posLen);
                                }
                            }
                            else
                            {
                                docsEnum = new LowFreqDocsEnum(posLen);
                            }

                            return docsEnum.Reset(postings);
                        }
                        else
                        {
                            LowFreqDocsEnumNoPos docsEnum;
                            if (reuse is LowFreqDocsEnumNoPos reuseEnum)
                            {
                                docsEnum = reuseEnum;
                            }
                            else
                            {
                                docsEnum = new LowFreqDocsEnumNoPos();
                            }

                            return docsEnum.Reset(postings);
                        }
                    }
                    else
                    {
                        LowFreqDocsEnumNoTF docsEnum;
                        if (reuse is LowFreqDocsEnumNoTF reuseEnum)
                        {
                            docsEnum = reuseEnum;
                        }
                        else
                        {
                            docsEnum = new LowFreqDocsEnumNoTF();
                        }

                        return docsEnum.Reset(postings);
                    }
                }
                else
                {
                    HighFreqTerm term = (HighFreqTerm)(this.pclass.terms[termOrd]);
                    HighFreqDocsEnum docsEnum;
                    if (reuse is HighFreqDocsEnum reuseEnum)
                    {
                        docsEnum = reuseEnum;
                    }
                    else
                    {
                        docsEnum = new HighFreqDocsEnum();
                    }

                    // System.out.println("  DE for term=" + new BytesRef(terms[termOrd].term).utf8ToString()
                    // + ": " + term.docIDs.length + " docs");
                    return docsEnum.Reset(term.docIDs, term.freqs);
                }
            }

            public override ImpactsEnum Impacts(int flags)
            {
                return new SlowImpactsEnum(Postings(null, flags));
            }

            private readonly DirectField pclass;
        }

        private sealed class DirectIntersectTermsEnum : BaseTermsEnum
        {
            private readonly ByteRunnable byteRunnable;
            protected readonly TransitionAccessor transitionAccessor;
            private readonly BytesRef commonSuffixRef;
            private int termOrd;
            private readonly BytesRef scratch = new BytesRef();
            private sealed class State
            {
                internal int changeOrd;
                internal int state;
                internal int transitionUpto;
                internal int transitionCount;
                internal int transitionMax;
                internal int transitionMin;
                internal readonly Transition transition = new Transition();
            }

            private State[] states;
            private int stateUpto;
            public DirectIntersectTermsEnum(CompiledAutomaton compiled, BytesRef startTerm, DirectField pclass)
            {
                this.pclass = pclass;
                this.byteRunnable = compiled.GetByteRunnable();
                this.transitionAccessor = compiled.GetTransitionAccessor();
                commonSuffixRef = compiled.commonSuffixRef;
                termOrd = -1;
                states = new State[1];
                states[0] = new State();
                states[0].changeOrd = this.pclass.terms.Length;
                states[0].state = 0;
                states[0].transitionCount = transitionAccessor.GetNumTransitions(states[0].state);
                transitionAccessor.InitTransition(states[0].state, states[0].transition);
                states[0].transitionUpto = -1;
                states[0].transitionMax = -1;
                if (startTerm != null)
                {
                    int skipUpto = 0;
                    if (startTerm.length == 0)
                    {
                        if (this.pclass.terms.Length > 0 && this.pclass.termOffsets[1] == 0)
                        {
                            termOrd = 0;
                        }
                    }
                    else
                    {
                        termOrd++;
                            for (int i = 0; i < startTerm.length; i++)
                            {
                                int label = startTerm.bytes[startTerm.offset + i] & 0xFF;
                                while (label > states[i].transitionMax)
                                {
                                    states[i].transitionUpto++;
                                    if (states[i].transitionUpto >= states[i].transitionCount)
                                    {
                                        // All transitions compare less than the required label
                                        break;
                                    }

                                    transitionAccessor.GetNextTransition(states[i].transition);
                                    states[i].transitionMin = states[i].transition.min;
                                    states[i].transitionMax = states[i].transition.max;
                                    if (Asserts.Enabled && !(states[i].transitionMin >= 0))
                                        throw new InvalidOperationException("states[i].transitionMin>=0");
                                    if (Asserts.Enabled && !(states[i].transitionMin <= 255))
                                        throw new InvalidOperationException("states[i].transitionMin<=255");
                                    if (Asserts.Enabled && !(states[i].transitionMax >= 0))
                                        throw new InvalidOperationException("states[i].transitionMax>=0");
                                    if (Asserts.Enabled && !(states[i].transitionMax <= 255))
                                        throw new InvalidOperationException("states[i].transitionMax<=255");
                                }

                                // Skip forwards until we find a term matching
                                // the label at this position:
                                while (termOrd < this.pclass.terms.Length)
                                {
                                    int skipOffset = this.pclass.skipOffsets[termOrd];
                                    int numSkips = this.pclass.skipOffsets[termOrd + 1] - skipOffset;
                                    int termOffset = this.pclass.termOffsets[termOrd];
                                    int termLength = this.pclass.termOffsets[1 + termOrd] - termOffset;
                                    if (termOrd == states[stateUpto].changeOrd)
                                    {
                                        // if (DEBUG) {
                                        //   System.out.println("  end push return");
                                        // }
                                        stateUpto--;
                                        termOrd--;
                                        return;
                                    }

                                    if (termLength == i)
                                    {
                                        termOrd++;
                                        skipUpto = 0; // if (DEBUG) {
                                    //   System.out.println("    term too short; next term");
                                    // }
                                    }
                                    else if (label < (this.pclass.termBytes[termOffset + i] & 0xFF))
                                    {
                                        termOrd--;
                                        // if (DEBUG) {
                                        //   System.out.println("  no match; already beyond; return termOrd=" + termOrd);
                                        // }
                                        stateUpto -= skipUpto;
                                        if (Asserts.Enabled && !(stateUpto >= 0))
                                            throw new InvalidOperationException("stateUpto>=0");
                                        return;
                                    }
                                    else if (label == (this.pclass.termBytes[termOffset + i] & 0xFF))
                                    {
                                        // if (DEBUG) {
                                        //   System.out.println("    label[" + i + "] matches");
                                        // }
                                        if (skipUpto < numSkips)
                                        {
                                            Grow();
                                            int nextState = byteRunnable.Step(states[stateUpto].state, label);
                                            // Automaton is required to accept startTerm:
                                            if (Asserts.Enabled && !(nextState != -1))
                                                throw new InvalidOperationException("nextState!=-1");
                                            stateUpto++;
                                            states[stateUpto].changeOrd = this.pclass.skips[skipOffset + skipUpto++];
                                            states[stateUpto].state = nextState;
                                            states[stateUpto].transitionCount = transitionAccessor.GetNumTransitions(nextState);
                                            transitionAccessor.InitTransition(states[stateUpto].state, states[stateUpto].transition);
                                            states[stateUpto].transitionUpto = -1;
                                            states[stateUpto].transitionMax = -1;
                                            // System.out.println("  push " + states[stateUpto].transitions.length + "
                                            // trans");
                                            // if (DEBUG) {
                                            //   System.out.println("    push skip; changeOrd=" +
                                            // states[stateUpto].changeOrd);
                                            // }
                                            // Match next label at this same term:
                                            goto continueNextLabel;
                                        }
                                        else
                                        {
                                            // if (DEBUG) {
                                            //   System.out.println("    linear scan");
                                            // }
                                            // Index exhausted: just scan now (the
                                            // number of scans required will be less
                                            // than the minSkipCount):
                                            int startTermOrd = termOrd;
                                            while (termOrd < this.pclass.terms.Length && this.pclass.Compare(termOrd, startTerm) <= 0)
                                            {
                                                if (Asserts.Enabled && !(termOrd == startTermOrd || this.pclass.skipOffsets[termOrd] == this.pclass.skipOffsets[termOrd + 1]))
                                                    throw new InvalidOperationException("termOrd==startTermOrd||skipOffsets[termOrd]==skipOffsets[termOrd+1]");
                                                termOrd++;
                                            }

                                            if (Asserts.Enabled && !(termOrd - startTermOrd < this.pclass.minSkipCount))
                                                throw new InvalidOperationException("termOrd-startTermOrd<minSkipCount");
                                            termOrd--;
                                            stateUpto -= skipUpto;
                                            // if (DEBUG) {
                                            //   System.out.println("  end termOrd=" + termOrd);
                                            // }
                                            return;
                                        }
                                    }
                                    else
                                    {
                                        if (skipUpto < numSkips)
                                        {
                                            termOrd = this.pclass.skips[skipOffset + skipUpto]; // if (DEBUG) {
                                        //   System.out.println("  no match; skip to termOrd=" + termOrd);
                                        // }
                                        }
                                        else
                                        {
                                            // if (DEBUG) {
                                            //   System.out.println("  no match; next term");
                                            // }
                                            termOrd++;
                                        }

                                        skipUpto = 0;
                                    }
                                }

                                // startTerm is >= last term so enum will not
                                // return any terms:
                                termOrd--;
                                // if (DEBUG) {
                                //   System.out.println("  beyond end; no terms will match");
                                // }
                                return;
                            continueNextLabel:;
                            }
                    }

                    if (termOrd >= 0)
                    {
                        int termOffset = this.pclass.termOffsets[termOrd];
                        int termLen = this.pclass.termOffsets[1 + termOrd] - termOffset;
                        if (!startTerm.Equals(new BytesRef(this.pclass.termBytes, termOffset, termLen)))
                        {
                            stateUpto -= skipUpto;
                            termOrd--;
                        }
                    } // if (DEBUG) {
                //   System.out.println("  loop end; return termOrd=" + termOrd + " stateUpto=" +
                // stateUpto);
                // }
                }
            }

            private void Grow()
            {
                if (states.Length == 1 + stateUpto)
                {
                    State[] newStates = new State[states.Length + 1];
                    Array.Copy(states, 0, newStates, 0, states.Length);
                    newStates[states.Length] = new State();
                    states = newStates;
                }
            }

            public override BytesRef Next()
            {
                termOrd++;
                int skipUpto = 0;
                if (termOrd == 0 && this.pclass.termOffsets[1] == 0)
                {
                    // Special-case empty string:
                    if (Asserts.Enabled && !(stateUpto == 0))
                        throw new InvalidOperationException("stateUpto==0");
                    // if (DEBUG) {
                    //   System.out.println("  visit empty string");
                    // }
                    if (byteRunnable.IsAccept(states[0].state))
                    {
                        scratch.bytes = this.pclass.termBytes;
                        scratch.offset = 0;
                        scratch.length = 0;
                        return scratch;
                    }

                    termOrd++;
                }

                    while (true)
                    {
                        nextTerm:
                        // if (DEBUG) {
                        //   System.out.println("  cycle termOrd=" + termOrd + " stateUpto=" + stateUpto + "
                        // skipUpto=" + skipUpto);
                        // }
                        if (termOrd == this.pclass.terms.Length)
                        {
                            // if (DEBUG) {
                            //   System.out.println("  return END");
                            // }
                            return null;
                        }

                        State state = states[stateUpto];
                        if (termOrd == state.changeOrd)
                        {
                            // Pop:
                            // if (DEBUG) {
                            //   System.out.println("  pop stateUpto=" + stateUpto);
                            // }
                            stateUpto--;
                            continue;
                        }

                        int termOffset = this.pclass.termOffsets[termOrd];
                        int termLength = this.pclass.termOffsets[termOrd + 1] - termOffset;
                        int skipOffset = this.pclass.skipOffsets[termOrd];
                        int numSkips = this.pclass.skipOffsets[termOrd + 1] - skipOffset;
                        if (Asserts.Enabled && !(termOrd < state.changeOrd))
                            throw new InvalidOperationException("termOrd<state.changeOrd");
                        if (Asserts.Enabled && !(stateUpto <= termLength))
                            throw new InvalidOperationException("term.length=" + termLength + "; stateUpto=" + stateUpto);
                        int label = this.pclass.termBytes[termOffset + stateUpto] & 0xFF;
                        while (label > state.transitionMax)
                        {
                            // System.out.println("  label=" + label + " vs max=" + state.transitionMax + "
                            // transUpto=" + state.transitionUpto + " vs " + state.transitions.length);
                            state.transitionUpto++;
                            if (state.transitionUpto == state.transitionCount)
                            {
                                // We've exhausted transitions leaving this
                                // state; force pop+next/skip now:
                                // System.out.println("forcepop: stateUpto=" + stateUpto);
                                if (stateUpto == 0)
                                {
                                    termOrd = this.pclass.terms.Length;
                                    return null;
                                }
                                else
                                {
                                    if (Asserts.Enabled && !(state.changeOrd > termOrd))
                                        throw new InvalidOperationException("state.changeOrd>termOrd");
                                    // if (DEBUG) {
                                    //   System.out.println("  jumpend " + (state.changeOrd - termOrd));
                                    // }
                                    // System.out.println("  jump to termOrd=" + states[stateUpto].changeOrd + " vs " +
                                    // termOrd);
                                    termOrd = states[stateUpto].changeOrd;
                                    skipUpto = 0;
                                    stateUpto--;
                                }

                                goto nextTerm;
                            }

                            transitionAccessor.GetNextTransition(state.transition);
                            if (Asserts.Enabled && !(state.transitionUpto < state.transitionCount))
                                throw new InvalidOperationException(" state.transitionUpto=" + state.transitionUpto + " vs " + state.transitionCount);
                            state.transitionMin = state.transition.min;
                            state.transitionMax = state.transition.max;
                            if (Asserts.Enabled && !(state.transitionMin >= 0))
                                throw new InvalidOperationException("state.transitionMin>=0");
                            if (Asserts.Enabled && !(state.transitionMin <= 255))
                                throw new InvalidOperationException("state.transitionMin<=255");
                            if (Asserts.Enabled && !(state.transitionMax >= 0))
                                throw new InvalidOperationException("state.transitionMax>=0");
                            if (Asserts.Enabled && !(state.transitionMax <= 255))
                                throw new InvalidOperationException("state.transitionMax<=255");
                        }

                        int targetLabel = state.transitionMin;
                        if ((this.pclass.termBytes[termOffset + stateUpto] & 0xFF) < targetLabel)
                        {
                            // if (DEBUG) {
                            //   System.out.println("    do bin search");
                            // }
                            // int startTermOrd = termOrd;
                            int low = termOrd + 1;
                            int high = state.changeOrd - 1;
                            while (true)
                            {
                                if (low > high)
                                {
                                    // Label not found
                                    termOrd = low;
                                    // if (DEBUG) {
                                    //   System.out.println("      advanced by " + (termOrd - startTermOrd));
                                    // }
                                    // System.out.println("  jump " + (termOrd - startTermOrd));
                                    skipUpto = 0;
                                    goto nextTerm;
                                }

                                int mid = (low + high) >>> 1;
                                int cmp = (this.pclass.termBytes[this.pclass.termOffsets[mid] + stateUpto] & 0xFF) - targetLabel;
                                // if (DEBUG) {
                                //   System.out.println("      bin: check label=" + (char) (termBytes[termOffsets[low]
                                // + stateUpto] & 0xFF) + " ord=" + mid);
                                // }
                                if (cmp < 0)
                                {
                                    low = mid + 1;
                                }
                                else if (cmp > 0)
                                {
                                    high = mid - 1;
                                }
                                else
                                {
                                    // Label found; walk backwards to first
                                    // occurrence:
                                    while (mid > termOrd && (this.pclass.termBytes[this.pclass.termOffsets[mid - 1] + stateUpto] & 0xFF) == targetLabel)
                                    {
                                        mid--;
                                    }

                                    termOrd = mid;
                                    // if (DEBUG) {
                                    //   System.out.println("      advanced by " + (termOrd - startTermOrd));
                                    // }
                                    // System.out.println("  jump " + (termOrd - startTermOrd));
                                    skipUpto = 0;
                                    goto nextTerm;
                                }
                            }
                        }

                        int nextState = byteRunnable.Step(states[stateUpto].state, label);
                        if (nextState == -1)
                        {
                            // Skip
                            // if (DEBUG) {
                            //   System.out.println("  automaton doesn't accept; skip");
                            // }
                            if (skipUpto < numSkips)
                            {
                                // if (DEBUG) {
                                //   System.out.println("  jump " + (skips[skipOffset+skipUpto]-1 - termOrd));
                                // }
                                termOrd = this.pclass.skips[skipOffset + skipUpto];
                            }
                            else
                            {
                                termOrd++;
                            }

                            skipUpto = 0;
                        }
                        else if (skipUpto < numSkips)
                        {
                            Grow();
                            stateUpto++;
                            states[stateUpto].state = nextState;
                            states[stateUpto].changeOrd = this.pclass.skips[skipOffset + skipUpto++];
                            states[stateUpto].transitionCount = transitionAccessor.GetNumTransitions(nextState);
                            transitionAccessor.InitTransition(nextState, states[stateUpto].transition);
                            states[stateUpto].transitionUpto = -1;
                            states[stateUpto].transitionMax = -1;
                            if (stateUpto == termLength)
                            {
                                // if (DEBUG) {
                                //   System.out.println("  term ends after push");
                                // }
                                if (byteRunnable.IsAccept(nextState))
                                {
                                    // if (DEBUG) {
                                    //   System.out.println("  automaton accepts: return");
                                    // }
                                    scratch.bytes = this.pclass.termBytes;
                                    scratch.offset = this.pclass.termOffsets[termOrd];
                                    scratch.length = this.pclass.termOffsets[1 + termOrd] - scratch.offset;
                                    // if (DEBUG) {
                                    //   System.out.println("  ret " + scratch.utf8ToString());
                                    // }
                                    return scratch;
                                }
                                else
                                {
                                    // if (DEBUG) {
                                    //   System.out.println("  automaton rejects: nextTerm");
                                    // }
                                    termOrd++;
                                    skipUpto = 0;
                                }
                            }
                        }
                        else
                        {
                            if (commonSuffixRef != null)
                            {
                                // System.out.println("suffix " + commonSuffixRef.utf8ToString());
                                if (Asserts.Enabled && !(commonSuffixRef.offset == 0))
                                    throw new InvalidOperationException("commonSuffixRef.offset==0");
                                if (termLength < commonSuffixRef.length)
                                {
                                    termOrd++;
                                    skipUpto = 0;
                                    goto nextTerm;
                                }

                                int offset = termOffset + termLength - commonSuffixRef.length;
                                for (int suffix = 0; suffix < commonSuffixRef.length; suffix++)
                                {
                                    if (this.pclass.termBytes[offset + suffix] != commonSuffixRef.bytes[suffix])
                                    {
                                        termOrd++;
                                        skipUpto = 0;
                                        goto nextTerm;
                                    }
                                }
                            }

                            int upto = stateUpto + 1;
                            while (upto < termLength)
                            {
                                nextState = byteRunnable.Step(nextState, this.pclass.termBytes[termOffset + upto] & 0xFF);
                                if (nextState == -1)
                                {
                                    termOrd++;
                                    skipUpto = 0;
                                    // if (DEBUG) {
                                    //   System.out.println("  nomatch tail; next term");
                                    // }
                                    goto nextTerm;
                                }

                                upto++;
                            }

                            if (byteRunnable.IsAccept(nextState))
                            {
                                scratch.bytes = this.pclass.termBytes;
                                scratch.offset = this.pclass.termOffsets[termOrd];
                                scratch.length = this.pclass.termOffsets[1 + termOrd] - scratch.offset;
                                // if (DEBUG) {
                                //   System.out.println("  match tail; return " + scratch.utf8ToString());
                                //   System.out.println("  ret2 " + scratch.utf8ToString());
                                // }
                                return scratch;
                            }
                            else
                            {
                                termOrd++;
                                skipUpto = 0; // if (DEBUG) {
                            //   System.out.println("  nomatch tail; next term");
                            // }
                            }
                        }
                    }
            }

            public override TermState TermState()
            {
                OrdTermState state = new OrdTermState();
                state.ord = termOrd;
                return state;
            }

            public override BytesRef Term()
            {
                return scratch;
            }

            public override long Ord()
            {
                return termOrd;
            }

            public override int DocFreq()
            {
                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    return lowFreqTerm.docFreq;
                }
                else
                {
                    return ((HighFreqTerm)(this.pclass.terms[termOrd])).docIDs.Length;
                }
            }

            public override long TotalTermFreq()
            {
                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    return lowFreqTerm.totalTermFreq;
                }
                else
                {
                    return ((HighFreqTerm)(this.pclass.terms[termOrd])).totalTermFreq;
                }
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                // TODO: implement reuse
                // it's hairy!
                // TODO: the logic of which enum impl to choose should be refactored to be simpler...
                if (this.pclass.hasPos && PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
                {
                    if (this.pclass.terms[termOrd] is LowFreqTerm)
                    {
                        LowFreqTerm term = ((LowFreqTerm)(this.pclass.terms[termOrd]));
                        int[] postings = term.postings;
                        byte[] payloads = term.payloads;
                        return new LowFreqPostingsEnum(this.pclass.hasOffsets, this.pclass.hasPayloads).Reset(postings, payloads);
                    }
                    else
                    {
                        HighFreqTerm term = (HighFreqTerm)(this.pclass.terms[termOrd]);
                        return new HighFreqPostingsEnum(this.pclass.hasOffsets).Reset(term.docIDs, term.freqs, term.positions, term.payloads);
                    }
                }

                if (this.pclass.terms[termOrd] is LowFreqTerm lowFreqTerm)
                {
                    int[] postings = lowFreqTerm.postings;
                    if (this.pclass.hasFreq)
                    {
                        if (this.pclass.hasPos)
                        {
                            int posLen;
                            if (this.pclass.hasOffsets)
                            {
                                posLen = 3;
                            }
                            else
                            {
                                posLen = 1;
                            }

                            if (this.pclass.hasPayloads)
                            {
                                posLen++;
                            }

                            return new LowFreqDocsEnum(posLen).Reset(postings);
                        }
                        else
                        {
                            return new LowFreqDocsEnumNoPos().Reset(postings);
                        }
                    }
                    else
                    {
                        return new LowFreqDocsEnumNoTF().Reset(postings);
                    }
                }
                else
                {
                    HighFreqTerm term = (HighFreqTerm)(this.pclass.terms[termOrd]);
                    //  System.out.println("DE for term=" + new BytesRef(terms[termOrd].term).utf8ToString() +
                    // ": " + term.docIDs.length + " docs");
                    return new HighFreqDocsEnum().Reset(term.docIDs, term.freqs);
                }
            }

            public override ImpactsEnum Impacts(int flags)
            {
                return new SlowImpactsEnum(Postings(null, flags));
            }

            public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
            {
                throw new NotSupportedException();
            }

            public override void SeekExact(long ord)
            {
                throw new NotSupportedException();
            }

            private readonly DirectField pclass;
        }
    }

    // Docs only:
    private sealed class LowFreqDocsEnumNoTF : PostingsEnum
    {
        private int[] postings;
        private int upto;
        public PostingsEnum Reset(int[] postings)
        {
            this.postings = postings;
            upto = -1;
            return this;
        }

        public override int NextDoc()
        {
            upto++;
            if (upto < postings.Length)
            {
                return postings[upto];
            }

            return NO_MORE_DOCS;
        }

        public override int DocID()
        {
            if (upto < 0)
            {
                return -1;
            }
            else if (upto < postings.Length)
            {
                return postings[upto];
            }
            else
            {
                return NO_MORE_DOCS;
            }
        }

        public override int Freq()
        {
            return 1;
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int Advance(int target)
        {
            // Linear scan, but this is low-freq term so it won't
            // be costly:
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return postings.Length;
        }
    }

    // Docs + freqs:
    private sealed class LowFreqDocsEnumNoPos : PostingsEnum
    {
        private int[] postings;
        private int upto;
        public LowFreqDocsEnumNoPos()
        {
        }

        public PostingsEnum Reset(int[] postings)
        {
            this.postings = postings;
            upto = -2;
            return this;
        }

        // TODO: can do this w/o setting members?
        public override int NextDoc()
        {
            upto += 2;
            if (upto < postings.Length)
            {
                return postings[upto];
            }

            return NO_MORE_DOCS;
        }

        public override int DocID()
        {
            if (upto < 0)
            {
                return -1;
            }
            else if (upto < postings.Length)
            {
                return postings[upto];
            }
            else
            {
                return NO_MORE_DOCS;
            }
        }

        public override int Freq()
        {
            return postings[upto + 1];
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int Advance(int target)
        {
            // Linear scan, but this is low-freq term so it won't
            // be costly:
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            return postings.Length / 2;
        }
    }

    // Docs + freqs + positions/offsets:
    private sealed class LowFreqDocsEnum : PostingsEnum
    {
        private int[] postings;
        private readonly int posMult;
        private int upto;
        private int freq;
        public LowFreqDocsEnum(int posMult)
        {
            this.posMult = posMult; // if (DEBUG) {
        //   System.out.println("LowFreqDE: posMult=" + posMult);
        // }
        }

        public bool CanReuse(int posMult)
        {
            return this.posMult == posMult;
        }

        public PostingsEnum Reset(int[] postings)
        {
            this.postings = postings;
            upto = -2;
            freq = 0;
            return this;
        }

        // TODO: can do this w/o setting members?
        public override int NextDoc()
        {
            upto += 2 + freq * posMult;
            // if (DEBUG) {
            //   System.out.println("  nextDoc freq=" + freq + " upto=" + upto + " vs " +
            // postings.length);
            // }
            if (upto < postings.Length)
            {
                freq = postings[upto + 1];
                if (Asserts.Enabled && !(freq > 0))
                    throw new InvalidOperationException("freq>0");
                return postings[upto];
            }

            return NO_MORE_DOCS;
        }

        public override int DocID()
        {
            // TODO: store docID member?
            if (upto < 0)
            {
                return -1;
            }
            else if (upto < postings.Length)
            {
                return postings[upto];
            }
            else
            {
                return NO_MORE_DOCS;
            }
        }

        public override int Freq()
        {
            // TODO: can I do postings[upto+1]?
            return freq;
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int Advance(int target)
        {
            // Linear scan, but this is low-freq term so it won't
            // be costly:
            return SlowAdvance(target);
        }

        public override long Cost()
        {
            // TODO: could do a better estimate
            return postings.Length / 2;
        }
    }

    private sealed class LowFreqPostingsEnum : PostingsEnum
    {
        private int[] postings;
        private readonly int posMult;
        private readonly bool hasOffsets;
        private readonly bool hasPayloads;
        private readonly BytesRef payload = new BytesRef();
        private int upto;
        private int docID;
        private int freq;
        private int skipPositions;
        private int pos;
        private int startOffset;
        private int endOffset;
        private int lastPayloadOffset;
        private int payloadOffset;
        private int payloadLength;
        private byte[] payloadBytes;
        public LowFreqPostingsEnum(bool hasOffsets, bool hasPayloads)
        {
            this.hasOffsets = hasOffsets;
            this.hasPayloads = hasPayloads;
            if (hasOffsets)
            {
                if (hasPayloads)
                {
                    posMult = 4;
                }
                else
                {
                    posMult = 3;
                }
            }
            else if (hasPayloads)
            {
                posMult = 2;
            }
            else
            {
                posMult = 1;
            }
        }

        public PostingsEnum Reset(int[] postings, byte[] payloadBytes)
        {
            this.postings = postings;
            upto = 0;
            skipPositions = 0;
            pos = -1;
            startOffset = -1;
            endOffset = -1;
            docID = -1;
            payloadLength = 0;
            this.payloadBytes = payloadBytes;
            return this;
        }

        public override int NextDoc()
        {
            pos = -1;
            if (hasPayloads)
            {
                for (int i = 0; i < skipPositions; i++)
                {
                    upto++;
                    if (hasOffsets)
                    {
                        upto += 2;
                    }

                    payloadOffset += postings[upto++];
                }
            }
            else
            {
                upto += posMult * skipPositions;
            }

            if (upto < postings.Length)
            {
                docID = postings[upto++];
                freq = postings[upto++];
                skipPositions = freq;
                return docID;
            }

            return docID = NO_MORE_DOCS;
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
            if (Asserts.Enabled && !(skipPositions > 0))
                throw new InvalidOperationException("skipPositions>0");
            skipPositions--;
            pos = postings[upto++];
            if (hasOffsets)
            {
                startOffset = postings[upto++];
                endOffset = postings[upto++];
            }

            if (hasPayloads)
            {
                payloadLength = postings[upto++];
                lastPayloadOffset = payloadOffset;
                payloadOffset += payloadLength;
            }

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

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public override BytesRef GetPayload()
        {
            if (payloadLength > 0)
            {
                payload.bytes = payloadBytes;
                payload.offset = lastPayloadOffset;
                payload.length = payloadLength;
                return payload;
            }
            else
            {
                return null;
            }
        }

        public override long Cost()
        {
            // TODO: could do a better estimate
            return postings.Length / 2;
        }
    }

    // Docs + freqs:
    private sealed class HighFreqDocsEnum : PostingsEnum
    {
        private int[] docIDs;
        private int[] freqs;
        private int upto;
        private int docID = -1;
        public HighFreqDocsEnum()
        {
        }

        public PostingsEnum Reset(int[] docIDs, int[] freqs)
        {
            this.docIDs = docIDs;
            this.freqs = freqs;
            docID = upto = -1;
            return this;
        }

        public override int NextDoc()
        {
            upto++;
            try
            {
                return docID = docIDs[upto];
            }
            catch (IndexOutOfRangeException)
            {
            }

            return docID = NO_MORE_DOCS;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            if (freqs == null)
            {
                return 1;
            }
            else
            {
                return freqs[upto];
            }
        }

        public override int Advance(int target)
        {
            /*
             upto++;
             if (upto == docIDs.length) {
             return docID = NO_MORE_DOCS;
             }
             final int index = DummyArrays.binarySearch(docIDs, upto, docIDs.length, target);
             if (index < 0) {
             upto = -index - 1;
             } else {
             upto = index;
             }
             if (liveDocs != null) {
             while (upto < docIDs.length) {
             if (liveDocs.get(docIDs[upto])) {
             break;
             }
             upto++;
             }
             }
             if (upto == docIDs.length) {
             return NO_MORE_DOCS;
             } else {
             return docID = docIDs[upto];
             }
             */
            // System.out.println("  advance target=" + target + " cur=" + docID() + " upto=" + upto + "
            // of " + docIDs.length);
            // if (DEBUG) {
            //   System.out.println("advance target=" + target + " len=" + docIDs.length);
            // }
            upto++;
            if (upto == docIDs.Length)
            {
                return docID = NO_MORE_DOCS;
            }

            // First "grow" outwards, since most advances are to
            // nearby docs:
            int inc = 10;
            int nextUpto = upto + 10;
            int low;
            int high;
            while (true)
            {
                // System.out.println("  grow nextUpto=" + nextUpto + " inc=" + inc);
                if (nextUpto >= docIDs.Length)
                {
                    low = nextUpto - inc;
                    high = docIDs.Length - 1;
                    break;
                }

                if (target <= docIDs[nextUpto])
                {
                    low = nextUpto - inc;
                    high = nextUpto;
                    break;
                }

                inc *= 2;
                nextUpto += inc;
            }

            while (true)
            {
                if (low > high)
                {
                    // Not exactly found
                    // System.out.println("    break: no match");
                    upto = low;
                    break;
                }

                int mid = (low + high) >>> 1;
                int cmp = docIDs[mid] - target;
                if (cmp < 0)
                {
                    low = mid + 1;
                }
                else if (cmp > 0)
                {
                    high = mid - 1;
                }
                else
                {
                    // Found target
                    upto = mid;
                    // System.out.println("    break: match");
                    break;
                }
            }

            if (upto == docIDs.Length)
            {
                // System.out.println("    return END");
                return docID = NO_MORE_DOCS;
            }
            else
            {
                // System.out.println("    return docID=" + docIDs[upto] + " upto=" + upto);
                return docID = docIDs[upto];
            }
        }

        public override long Cost()
        {
            return docIDs.Length;
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }
    }

    // TODO: specialize offsets and not
    private sealed class HighFreqPostingsEnum : PostingsEnum
    {
        private int[] docIDs;
        private int[] freqs;
        private int[][] positions;
        private byte[][][] payloads;
        private readonly bool hasOffsets;
        private readonly int posJump;
        private int upto;
        private int docID = -1;
        private int posUpto;
        private int[] curPositions;
        public HighFreqPostingsEnum(bool hasOffsets)
        {
            this.hasOffsets = hasOffsets;
            posJump = hasOffsets ? 3 : 1;
        }

        public PostingsEnum Reset(int[] docIDs, int[] freqs, int[][] positions, byte[][][] payloads)
        {
            this.docIDs = docIDs;
            this.freqs = freqs;
            this.positions = positions;
            this.payloads = payloads;
            upto = -1;
            return this;
        }

        public override int NextDoc()
        {
            upto++;
            if (upto < docIDs.Length)
            {
                posUpto = -posJump;
                curPositions = positions[upto];
                return docID = docIDs[upto];
            }

            return docID = NO_MORE_DOCS;
        }

        public override int Freq()
        {
            return freqs[upto];
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextPosition()
        {
            posUpto += posJump;
            if (Asserts.Enabled && !(posUpto < curPositions.Length))
                throw new InvalidOperationException("posUpto<curPositions.length");
            return curPositions[posUpto];
        }

        public override int StartOffset()
        {
            if (hasOffsets)
            {
                return curPositions[posUpto + 1];
            }
            else
            {
                return -1;
            }
        }

        public override int EndOffset()
        {
            if (hasOffsets)
            {
                return curPositions[posUpto + 2];
            }
            else
            {
                return -1;
            }
        }

        public override int Advance(int target)
        {
            /*
             upto++;
             if (upto == docIDs.length) {
             return NO_MORE_DOCS;
             }
             final int index = DummyArrays.binarySearch(docIDs, upto, docIDs.length, target);
             if (index < 0) {
             upto = -index - 1;
             } else {
             upto = index;
             }
             if (liveDocs != null) {
             while (upto < docIDs.length) {
             if (liveDocs.get(docIDs[upto])) {
             break;
             }
             upto++;
             }
             }
             posUpto = hasOffsets ? -3 : -1;
             if (upto == docIDs.length) {
             return NO_MORE_DOCS;
             } else {
             return docID();
             }
             */
            // System.out.println("  advance target=" + target + " cur=" + docID() + " upto=" + upto + "
            // of " + docIDs.length);
            // if (DEBUG) {
            //   System.out.println("advance target=" + target + " len=" + docIDs.length);
            // }
            upto++;
            if (upto == docIDs.Length)
            {
                return docID = NO_MORE_DOCS;
            }

            // First "grow" outwards, since most advances are to
            // nearby docs:
            int inc = 10;
            int nextUpto = upto + 10;
            int low;
            int high;
            while (true)
            {
                // System.out.println("  grow nextUpto=" + nextUpto + " inc=" + inc);
                if (nextUpto >= docIDs.Length)
                {
                    low = nextUpto - inc;
                    high = docIDs.Length - 1;
                    break;
                }

                if (target <= docIDs[nextUpto])
                {
                    low = nextUpto - inc;
                    high = nextUpto;
                    break;
                }

                inc *= 2;
                nextUpto += inc;
            }

            while (true)
            {
                if (low > high)
                {
                    // Not exactly found
                    // System.out.println("    break: no match");
                    upto = low;
                    break;
                }

                int mid = (low + high) >>> 1;
                int cmp = docIDs[mid] - target;
                if (cmp < 0)
                {
                    low = mid + 1;
                }
                else if (cmp > 0)
                {
                    high = mid - 1;
                }
                else
                {
                    // Found target
                    upto = mid;
                    // System.out.println("    break: match");
                    break;
                }
            }

            if (upto == docIDs.Length)
            {
                // System.out.println("    return END");
                return docID = NO_MORE_DOCS;
            }
            else
            {
                // System.out.println("    return docID=" + docIDs[upto] + " upto=" + upto);
                posUpto = -posJump;
                curPositions = positions[upto];
                return docID = docIDs[upto];
            }
        }

        private readonly BytesRef payload = new BytesRef();
        public override BytesRef GetPayload()
        {
            if (payloads == null)
            {
                return null;
            }
            else
            {
                byte[] payloadBytes = payloads[upto][posUpto / (hasOffsets ? 3 : 1)];
                if (payloadBytes == null)
                {
                    return null;
                }

                payload.bytes = payloadBytes;
                payload.length = payloadBytes.Length;
                payload.offset = 0;
                return payload;
            }
        }

        public override long Cost()
        {
            return docIDs.Length;
        }
    }
}