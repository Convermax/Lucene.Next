using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Tests.Codecs.Ramonly;
public sealed class RAMOnlyPostingsFormat : PostingsFormat
{
    public RAMOnlyPostingsFormat() : base("RAMOnly")
    {
    }

    // Postings state:
    internal class RAMPostings : FieldsProducer
    {
        internal readonly SortedDictionary<string, RAMField> fieldToTerms = new TreeMap<string, RAMField>();
        public override Terms Terms(string field)
        {
            return fieldToTerms[field];
        }

        public override int Size()
        {
            return fieldToTerms.Count;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fieldToTerms.KeySet()).GetEnumerator();
        }

        public override void Dispose()
        {
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }
    }

    internal class RAMField : Terms
    {
        internal readonly string field;
        internal readonly SortedDictionary<string, RAMTerm> termToDocs = new TreeMap<string, RAMTerm>();
        internal long sumTotalTermFreq;
        internal long sumDocFreq;
        internal int docCount;
        internal readonly FieldInfo info;
        internal RAMField(string field, FieldInfo info)
        {
            this.field = field;
            this.info = info;
        }

        public override long Size()
        {
            return termToDocs.Count;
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

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            return new RAMTermsEnum(this);
        }

        public override bool HasFreqs()
        {
            return info.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
        }

        public override bool HasOffsets()
        {
            return info.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        }

        public override bool HasPositions()
        {
            return info.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        }

        public override bool HasPayloads()
        {
            return info.HasPayloads();
        }
    }

    internal class RAMTerm
    {
        internal readonly string term;
        internal long totalTermFreq;
        internal readonly IList<RAMDoc> docs = new List<RAMDoc>();
        public RAMTerm(string term)
        {
            this.term = term;
        }
    }

    internal class RAMDoc : Accountable
    {
        internal readonly int docID;
        internal readonly int[] positions;
        internal byte[][] payloads;
        public RAMDoc(int docID, int freq)
        {
            this.docID = docID;
            positions = new int[freq];
        }

        public virtual long RamBytesUsed()
        {
            long sizeInBytes = 0;
            sizeInBytes += (positions != null) ? RamUsageEstimator.SizeOf(positions) : 0;
            if (payloads != null)
            {
                foreach (byte[] payload in payloads)
                {
                    sizeInBytes += (payload != null) ? RamUsageEstimator.SizeOf(payload) : 0;
                }
            }

            return sizeInBytes;
        }
    }

    // Classes for writing to the postings state
    private class RAMFieldsConsumer : FieldsConsumer
    {
        private readonly RAMPostings postings;
        private readonly RAMTermsConsumer termsConsumer = new RAMTermsConsumer();
        private readonly SegmentWriteState state;
        public RAMFieldsConsumer(SegmentWriteState writeState, RAMPostings postings)
        {
            this.postings = postings;
            this.state = writeState;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            foreach (string field in fields)
            {
                Terms terms = fields.Terms(field);
                if (terms == null)
                {
                    continue;
                }

                Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                if (fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS))
                {
                    throw new NotSupportedException("this codec cannot index offsets");
                }

                RAMField ramField = new RAMField(field, fieldInfo);
                postings.fieldToTerms.Put(field, ramField);
                termsConsumer.Reset(ramField);
                FixedBitSet docsSeen = new FixedBitSet(state.segmentInfo.MaxDoc());
                long sumTotalTermFreq = 0;
                long sumDocFreq = 0;
                PostingsEnum postingsEnum = null;
                int enumFlags;
                IndexOptions indexOptions = fieldInfo.GetIndexOptions();
                bool writeFreqs = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS);
                bool writePositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                bool writeOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
                bool writePayloads = fieldInfo.HasPayloads();
                if (writeFreqs == false)
                {
                    enumFlags = 0;
                }
                else if (writePositions == false)
                {
                    enumFlags = PostingsEnum.FREQS;
                }
                else if (writeOffsets == false)
                {
                    if (writePayloads)
                    {
                        enumFlags = PostingsEnum.PAYLOADS;
                    }
                    else
                    {
                        enumFlags = 0;
                    }
                }
                else
                {
                    if (writePayloads)
                    {
                        enumFlags = PostingsEnum.PAYLOADS | PostingsEnum.OFFSETS;
                    }
                    else
                    {
                        enumFlags = PostingsEnum.OFFSETS;
                    }
                }

                while (true)
                {
                    BytesRef term = termsEnum.Next();
                    if (term == null)
                    {
                        break;
                    }

                    RAMPostingsWriterImpl postingsWriter = termsConsumer.StartTerm(term);
                    postingsEnum = termsEnum.Postings(postingsEnum, enumFlags);
                    int docFreq = 0;
                    long totalTermFreq = 0;
                    while (true)
                    {
                        int docID = postingsEnum.NextDoc();
                        if (docID == PostingsEnum.NO_MORE_DOCS)
                        {
                            break;
                        }

                        docsSeen.Set(docID);
                        docFreq++;
                        int freq;
                        if (writeFreqs)
                        {
                            freq = postingsEnum.Freq();
                            totalTermFreq += freq;
                        }
                        else
                        {
                            freq = -1;
                        }

                        postingsWriter.StartDoc(docID, freq);
                        if (writePositions)
                        {
                            for (int i = 0; i < freq; i++)
                            {
                                int pos = postingsEnum.NextPosition();
                                BytesRef payload = writePayloads ? postingsEnum.GetPayload() : null;
                                int startOffset;
                                int endOffset;
                                if (writeOffsets)
                                {
                                    startOffset = postingsEnum.StartOffset();
                                    endOffset = postingsEnum.EndOffset();
                                }
                                else
                                {
                                    startOffset = -1;
                                    endOffset = -1;
                                }

                                postingsWriter.AddPosition(pos, payload, startOffset, endOffset);
                            }
                        }

                        postingsWriter.FinishDoc();
                    }

                    termsConsumer.FinishTerm(term, new TermStats(docFreq, totalTermFreq));
                    sumDocFreq += docFreq;
                    sumTotalTermFreq += totalTermFreq;
                }

                termsConsumer.Finish(sumTotalTermFreq, sumDocFreq, docsSeen.Cardinality());
            }
        }

        public override void Dispose()
        {
        }
    }

    private class RAMTermsConsumer
    {
        private RAMField field;
        private readonly RAMPostingsWriterImpl postingsWriter = new RAMPostingsWriterImpl();
        internal RAMTerm current;
        internal virtual void Reset(RAMField field)
        {
            this.field = field;
        }

        public virtual RAMPostingsWriterImpl StartTerm(BytesRef text)
        {
            string term = text.Utf8ToString();
            current = new RAMTerm(term);
            postingsWriter.Reset(current);
            return postingsWriter;
        }

        public virtual void FinishTerm(BytesRef text, TermStats stats)
        {
            if (Asserts.Enabled && !(stats.docFreq > 0))
                throw new InvalidOperationException("stats.DocFreq()>0");
            if (Asserts.Enabled && !(stats.docFreq == current.docs.Count))
                throw new InvalidOperationException("stats.DocFreq()==current.docs.Count");
            current.totalTermFreq = stats.totalTermFreq;
            field.termToDocs.Put(current.term, current);
        }

        public virtual void Finish(long sumTotalTermFreq, long sumDocFreq, int docCount)
        {
            field.sumTotalTermFreq = sumTotalTermFreq;
            field.sumDocFreq = sumDocFreq;
            field.docCount = docCount;
        }
    }

    internal class RAMPostingsWriterImpl
    {
        private RAMTerm term;
        private RAMDoc current;
        private int posUpto = 0;
        public virtual void Reset(RAMTerm term)
        {
            this.term = term;
        }

        public virtual void StartDoc(int docID, int freq)
        {
            current = new RAMDoc(docID, freq);
            term.docs.Add(current);
            posUpto = 0;
        }

        public virtual void AddPosition(int position, BytesRef payload, int startOffset, int endOffset)
        {
            if (Asserts.Enabled && !(startOffset == -1))
                throw new InvalidOperationException("startOffset==-1");
            if (Asserts.Enabled && !(endOffset == -1))
                throw new InvalidOperationException("endOffset==-1");
            current.positions[posUpto] = position;
            if (payload != null && payload.length > 0)
            {
                if (current.payloads == null)
                {
                    current.payloads = new byte[current.positions.Length][];
                }

                byte[] bytes = current.payloads[posUpto] = new byte[payload.length];
                Array.Copy(payload.bytes, payload.offset, bytes, 0, payload.length);
            }

            posUpto++;
        }

        public virtual void FinishDoc()
        {
            if (Asserts.Enabled && !(posUpto == current.positions.Length))
                throw new InvalidOperationException("posUpto==current.positions.length");
        }
    }

    internal class RAMTermsEnum : BaseTermsEnum
    {
        internal IEnumerator<string> it;
        internal string current;
        private readonly RAMField ramField;
        public RAMTermsEnum(RAMField field)
        {
            this.ramField = field;
        }

        public override BytesRef Next()
        {
            if (it == null)
            {
                if (current == null)
                {
                    it = ramField.termToDocs.KeySet().GetEnumerator();
                }
                else
                {
                    it = ramField.termToDocs.TailMap(current).KeySet().GetEnumerator();
                }
            }

            if (it.MoveNext())
            {
                current = it.Current;
                return new BytesRef(current);
            }
            else
            {
                return null;
            }
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
        {
            current = term.Utf8ToString();
            it = null;
            if (ramField.termToDocs.ContainsKey(current))
            {
                return SeekStatus.FOUND;
            }
            else
            {
                if (string.CompareOrdinal(current, ramField.termToDocs.LastKey()) > 0)
                {
                    return SeekStatus.END;
                }
                else
                {
                    return SeekStatus.NOT_FOUND;
                }
            }
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override BytesRef Term()
        {
            // TODO: reuse BytesRef
            return new BytesRef(current);
        }

        public override int DocFreq()
        {
            return ramField.termToDocs[current].docs.Count;
        }

        public override long TotalTermFreq()
        {
            return ramField.termToDocs[current].totalTermFreq;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            return new RAMDocsEnum(ramField.termToDocs[current]);
        }

        public override ImpactsEnum Impacts(int flags)
        {
            return new SlowImpactsEnum(Postings(null, PostingsEnum.FREQS));
        }
    }

    private class RAMDocsEnum : PostingsEnum
    {
        private readonly RAMTerm ramTerm;
        private RAMDoc current;
        internal int upto = -1;
        internal int posUpto = 0;
        public RAMDocsEnum(RAMTerm ramTerm)
        {
            this.ramTerm = ramTerm;
        }

        public override int Advance(int targetDocID)
        {
            return SlowAdvance(targetDocID);
        }

        // TODO: override bulk read, for better perf
        public override int NextDoc()
        {
            upto++;
            if (upto < ramTerm.docs.Count)
            {
                current = ramTerm.docs[upto];
                posUpto = 0;
                return current.docID;
            }
            else
            {
                return NO_MORE_DOCS;
            }
        }

        public override int Freq()
        {
            return current.positions.Length;
        }

        public override int DocID()
        {
            return current.docID;
        }

        public override int NextPosition()
        {
            if (Asserts.Enabled && !(posUpto < current.positions.Length))
                throw new InvalidOperationException("posUpto<current.positions.length");
            return current.positions[posUpto++];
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
            if (current.payloads != null && current.payloads[posUpto - 1] != null)
            {
                return new BytesRef(current.payloads[posUpto - 1]);
            }
            else
            {
                return null;
            }
        }

        public override long Cost()
        {
            return ramTerm.docs.Count;
        }
    }

    // Holds all indexes created, keyed by the ID assigned in fieldsConsumer
    private readonly Dictionary<int, RAMPostings> state = new Dictionary<int, RAMPostings>();
    private readonly AtomicInt32 nextID = new AtomicInt32();
    private readonly string RAM_ONLY_NAME = "RAMOnly";
    private static readonly int VERSION_START = 0;
    private static readonly int VERSION_LATEST = VERSION_START;
    private static readonly string ID_EXTENSION = "id";
    public override FieldsConsumer FieldsConsumer(SegmentWriteState writeState)
    {
        int id = nextID.GetAndIncrement();
        // TODO -- ok to do this up front instead of
        // on close....?  should be ok?
        // Write our ID:
        string idFileName = IndexFileNames.SegmentFileName(writeState.segmentInfo.name, writeState.segmentSuffix, ID_EXTENSION);
        Lucene.Store.IndexOutput @out = writeState.directory.CreateOutput(idFileName, writeState.context);
        bool success = false;
        try
        {
            CodecUtil.WriteHeader(@out, RAM_ONLY_NAME, VERSION_LATEST);
            @out.WriteVInt(id);
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(@out);
            }
            else
            {
                IOUtils.Dispose(@out);
            }
        }

        RAMPostings postings = new RAMPostings();
        RAMFieldsConsumer consumer = new RAMFieldsConsumer(writeState, postings);
        lock (state)
        {
            state.Put(id, postings);
        }

        return consumer;
    }

    public override FieldsProducer FieldsProducer(SegmentReadState readState)
    {
        // Load our ID:
        string idFileName = IndexFileNames.SegmentFileName(readState.segmentInfo.name, readState.segmentSuffix, ID_EXTENSION);
        IndexInput @in = readState.directory.OpenInput(idFileName, readState.context);
        bool success = false;
        int id;
        try
        {
            CodecUtil.CheckHeader(@in, RAM_ONLY_NAME, VERSION_START, VERSION_LATEST);
            id = @in.ReadVInt();
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(@in);
            }
            else
            {
                IOUtils.Dispose(@in);
            }
        }

        lock (state)
        {
            return state[id];
        }
    }
}