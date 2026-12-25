using Lucene.Codecs;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Asserting;

public class AssertingPostingsFormat : PostingsFormat
{
    private readonly PostingsFormat @delegate;
    public AssertingPostingsFormat() : this(TestUtil.GetDefaultPostingsFormat())
    {
    }

    public AssertingPostingsFormat(PostingsFormat @delegate) : base("Asserting")
    {
        this.@delegate = @delegate;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new AssertingFieldsConsumer(state, @delegate.FieldsConsumer(state));
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new AssertingFieldsProducer(@delegate.FieldsProducer(state));
    }

    public override string ToString()
    {
        return "AssertingPostingsFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingFieldsProducer : FieldsProducer
    {
        private readonly FieldsProducer @in;
        internal AssertingFieldsProducer(FieldsProducer @in)
        {
            this.@in = @in;
            // do a few simple checks on init
            if (Asserts.Enabled && !(ToString() != null))
                throw new InvalidOperationException("ToString()!=null");
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override IEnumerator<string> GetEnumerator()
        {
            IEnumerator<string> iterator = @in.GetEnumerator();
            if (Asserts.Enabled && !(iterator != null))
                throw new InvalidOperationException("iterator!=null");
            return iterator;
        }

        public override Terms Terms(string field)
        {
            Terms terms = @in.Terms(field);
            return terms == null ? null : new AssertingLeafReader.AssertingTerms(terms);
        }

        public override int Size()
        {
            return @in.Count();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override FieldsProducer GetMergeInstance()
        {
            return new AssertingFieldsProducer(@in.GetMergeInstance());
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }

    internal class AssertingFieldsConsumer : FieldsConsumer
    {
        private readonly FieldsConsumer @in;
        private readonly SegmentWriteState writeState;
        internal AssertingFieldsConsumer(SegmentWriteState writeState, FieldsConsumer @in)
        {
            this.writeState = writeState;
            this.@in = @in;
        }

        public override void Write(Fields fields, NormsProducer norms)
        {
            @in.Write(fields, norms);
            string lastField = null;
            foreach (string field in fields)
            {
                FieldInfo fieldInfo = writeState.fieldInfos.FieldInfo(field);
                if (Asserts.Enabled && !(fieldInfo != null))
                    throw new InvalidOperationException("fieldInfo!=null");
                if (Asserts.Enabled && !(lastField == null || string.CompareOrdinal(lastField, field) < 0))
                    throw new InvalidOperationException("lastField==null||lastField.CompareTo(field)<0");
                lastField = field;
                Terms terms = fields.Terms(field);
                if (terms == null)
                {
                    continue;
                }

                if (Asserts.Enabled && !(terms != null))
                    throw new InvalidOperationException("terms!=null");
                TermsEnum termsEnum = terms.GetEnumerator();
                BytesRefBuilder lastTerm = null;
                PostingsEnum postingsEnum = null;
                bool hasFreqs = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DocsAndFreqs);
                bool hasPositions = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DocsAndFreqsAndPositions);
                bool hasOffsets = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
                bool hasPayloads = terms.HasPayloads();
                if (Asserts.Enabled && !(hasPositions == terms.HasPositions()))
                    throw new InvalidOperationException("hasPositions==terms.HasPositions()");
                if (Asserts.Enabled && !(hasOffsets == terms.HasOffsets()))
                    throw new InvalidOperationException("hasOffsets==terms.HasOffsets()");
                while (true)
                {
                    BytesRef term = termsEnum.Next();
                    if (term == null)
                    {
                        break;
                    }

                    if (Asserts.Enabled && !(lastTerm == null || lastTerm.Get().CompareTo(term) < 0))
                        throw new InvalidOperationException("lastTerm==null||lastTerm.Get().CompareTo(term)<0");
                    if (lastTerm == null)
                    {
                        lastTerm = new BytesRefBuilder();
                        lastTerm.Append(term);
                    }
                    else
                    {
                        lastTerm.CopyBytes(term);
                    }

                    int flags = 0;
                    if (hasPositions == false)
                    {
                        if (hasFreqs)
                        {
                            flags = flags | PostingsEnum.Freqs;
                        }

                        postingsEnum = termsEnum.Postings(postingsEnum, flags);
                    }
                    else
                    {
                        flags = PostingsEnum.Positions;
                        if (hasPayloads)
                        {
                            flags |= PostingsEnum.Payloads;
                        }

                        if (hasOffsets)
                        {
                            flags = flags | PostingsEnum.Offsets;
                        }

                        postingsEnum = termsEnum.Postings(postingsEnum, flags);
                    }

                    if (Asserts.Enabled && !(postingsEnum != null))
                        throw new InvalidOperationException("termsEnum=" + termsEnum + " hasPositions=" + hasPositions);
                    int lastDocID = -1;
                    while (true)
                    {
                        int docID = postingsEnum.NextDoc();
                        if (docID == PostingsEnum.NoMoreDocs)
                        {
                            break;
                        }

                        if (Asserts.Enabled && !(docID > lastDocID))
                            throw new InvalidOperationException("docID>lastDocID");
                        lastDocID = docID;
                        if (hasFreqs)
                        {
                            int freq = postingsEnum.Freq();
                            if (Asserts.Enabled && !(freq > 0))
                                throw new InvalidOperationException("freq>0");
                            if (hasPositions)
                            {
                                int lastPos = -1;
                                int lastStartOffset = -1;
                                for (int i = 0; i < freq; i++)
                                {
                                    int pos = postingsEnum.NextPosition();
                                    if (Asserts.Enabled && !(pos >= lastPos))
                                        throw new InvalidOperationException("pos=" + pos + " vs lastPos=" + lastPos + " i=" + i + " freq=" + freq);
                                    if (Asserts.Enabled && !(pos <= IndexWriter.MaxPosition))
                                        throw new InvalidOperationException("pos=" + pos + " is > IndexWriter.MAX_POSITION=" + IndexWriter.MaxPosition);
                                    lastPos = pos;
                                    if (hasOffsets)
                                    {
                                        int startOffset = postingsEnum.StartOffset();
                                        int endOffset = postingsEnum.EndOffset();
                                        if (Asserts.Enabled && !(endOffset >= startOffset))
                                            throw new InvalidOperationException("endOffset>=startOffset");
                                        if (Asserts.Enabled && !(startOffset >= lastStartOffset))
                                            throw new InvalidOperationException("startOffset>=lastStartOffset");
                                        lastStartOffset = startOffset;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public override void Merge(MergeState mergeState, NormsProducer norms)
        {
            // postings is per-field, so we need to take a copy so the PerFieldMergeState is maintained
            FieldsProducer[] assertingProducers = (FieldsProducer[])mergeState.fieldsProducers.Clone();
            for (int i = 0; i < assertingProducers.Length; i++)
            {
                if (assertingProducers[i] != null && assertingProducers[i] is AssertingFieldsProducer == false)
                {
                    assertingProducers[i] = new AssertingFieldsProducer(assertingProducers[i]);
                }
            }

            @in.Merge(new MergeState(mergeState.docMaps, mergeState.segmentInfo, mergeState.mergeFieldInfos, mergeState.storedFieldsReaders, mergeState.termVectorsReaders, mergeState.normsProducers, mergeState.docValuesProducers, mergeState.fieldInfos, mergeState.liveDocs, assertingProducers, mergeState.pointsReaders, mergeState.knnVectorsReaders, mergeState.maxDocs, mergeState.infoStream, mergeState.intraMergeTaskExecutor, mergeState.needsIndexSort, mergeState.oneMerge), norms);
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }
}
