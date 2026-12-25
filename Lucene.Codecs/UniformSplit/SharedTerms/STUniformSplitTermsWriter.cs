using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.UniformSplit.SharedTerms.STUniformSplitPostingsFormat;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// <para>
/// Extends <see cref="Lucene.Codecs.UniformSplit.UniformSplitTermsWriter"/> by sharing all the fields terms in the same dictionary
/// and by writing all the fields of a term in the same block line.
/// </para>
/// <para>
/// The <see cref="STUniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see> contains all the
/// term blocks for all fields. Each block line, for a single term, may have multiple fields <c>Lucene.Index.TermState</c>. The block file also contains the fields metadata at the end
/// of the file.
/// </para>
/// <para>
/// The <see cref="STUniformSplitPostingsFormat.TERMS_DICTIONARY_EXTENSION">dictionary file</see> contains a
/// single trie (<c>Lucene.Util.Fst.FST</c> bytes) for all fields.
/// </para>
/// <para>
/// This structure is adapted when there are lots of fields. In this case the shared-terms
/// dictionary trie is much smaller.
/// </para>
/// <para>
/// This <c>Lucene.Codecs.FieldsConsumer</c> requires a custom <c>Merge(MergeState, NormsProducer)</c> method for efficiency. The regular merge would scan all the
/// fields sequentially, which internally would scan the whole shared-terms dictionary as many times
/// as there are fields. Whereas the custom merge directly scans the internal shared-terms dictionary
/// of all segments to merge, thus scanning once whatever the number of fields is.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STUniformSplitTermsWriter : UniformSplitTermsWriter
{
    public STUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, BlockEncoder blockEncoder) : this(postingsWriter, state, DEFAULT_TARGET_NUM_BLOCK_LINES, DEFAULT_DELTA_NUM_LINES, blockEncoder)
    {
    }

    public STUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder) : this(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder, FieldMetadata.Serializer.INSTANCE, NAME, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    protected STUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, FieldMetadata.Serializer fieldMetadataWriter, string codecName, int versionCurrent, string termsBlocksExtension, string dictionaryExtension) : base(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder, fieldMetadataWriter, codecName, versionCurrent, termsBlocksExtension, dictionaryExtension)
    {
    }

    public override void Write(Fields fields, NormsProducer normsProducer)
    {
        WriteSegment((blockWriter, dictionaryBuilder) => WriteSingleSegment(fields, normsProducer, blockWriter, dictionaryBuilder));
    }

    /// <summary>
    /// Writes the new segment with the provided <see cref="SharedTermsWriter"/>, which can be either a
    /// single segment writer, or a multiple segment merging writer.
    /// </summary>
    private void WriteSegment(SharedTermsWriter termsWriter)
    {
        STBlockWriter blockWriter = new STBlockWriter(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder);
        IIndexDictionary.IBuilder dictionaryBuilder = new FSTDictionary.Builder();
        ICollection<FieldMetadata> fieldMetadataList = termsWriter(blockWriter, dictionaryBuilder);
        blockWriter.FinishLastBlock(dictionaryBuilder);
        int fieldsNumber = WriteFieldMetadataList(fieldMetadataList);
        WriteDictionary(fieldsNumber, dictionaryBuilder);
    }

    private ICollection<FieldMetadata> WriteSingleSegment(Fields fields, NormsProducer normsProducer, STBlockWriter blockWriter, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        IList<FieldMetadata> fieldMetadataList = CreateFieldMetadataList(new FieldsIterator(fields, fieldInfos), maxDoc);
        PriorityQueue<TermIterator<FieldTerms>> fieldTermsQueue = CreateFieldTermsQueue(fields, fieldMetadataList);
        IList<TermIterator<FieldTerms>> groupedFieldTerms = new List<TermIterator<FieldTerms>>(fieldTermsQueue.Count());
        IList<FieldMetadataTermState> termStates = new List<FieldMetadataTermState>(fieldTermsQueue.Count());
        while (fieldTermsQueue.Count() != 0)
        {
            TermIterator<FieldTerms> topFieldTerms = fieldTermsQueue.Pop();
            if (Asserts.Enabled && !(topFieldTerms != null && topFieldTerms.term != null))
                throw new InvalidOperationException("topFieldTerms!=null&&topFieldTerms.term!=null");
            BytesRef term = BytesRef.DeepCopyOf(topFieldTerms.term);
            GroupByTerm(fieldTermsQueue, topFieldTerms, groupedFieldTerms);
            WritePostingLines(term, groupedFieldTerms, normsProducer, termStates);
            blockWriter.AddLine(term, termStates, dictionaryBuilder);
            NextTermForIterators(groupedFieldTerms, fieldTermsQueue);
        }

        return fieldMetadataList;
    }

    private IList<FieldMetadata> CreateFieldMetadataList(IEnumerator<FieldInfo> fieldInfos, int maxDoc)
    {
        IList<FieldMetadata> fieldMetadataList = new List<FieldMetadata>();
        while (fieldInfos.MoveNext())
        {
            FieldMetadata fieldMetadata = new FieldMetadata(fieldInfos.Current, maxDoc);
            fieldMetadata.SetDictionaryStartFP(dictionaryOutput.GetFilePointer());
            fieldMetadataList.Add(fieldMetadata);
        }

        return fieldMetadataList;
    }

    private PriorityQueue<TermIterator<FieldTerms>> CreateFieldTermsQueue(Fields fields, IList<FieldMetadata> fieldMetadataList)
    {
        PriorityQueue<TermIterator<FieldTerms>> fieldQueue = PriorityQueue.UsingComparator(fieldMetadataList.Count, Comparator.NaturalOrder<TermIterator<FieldTerms>>());
        foreach (FieldMetadata fieldMetadata in fieldMetadataList)
        {
            Terms terms = fields.Terms(fieldMetadata.GetFieldInfo().name);
            if (terms != null)
            {
                FieldTerms fieldTerms = new FieldTerms(fieldMetadata, terms.GetEnumerator());
                if (fieldTerms.NextTerm())
                {
                    // There is at least one term for the field.
                    fieldQueue.Add(fieldTerms);
                }
            }
        }

        return fieldQueue;
    }

    private void GroupByTerm<T>(PriorityQueue<TermIterator<T>> termIteratorQueue, TermIterator<T> topTermIterator, IList<TermIterator<T>> groupedTermIterators)
    {
        groupedTermIterators.Clear();
        groupedTermIterators.Add(topTermIterator);
        while (termIteratorQueue.Count() != 0)
        {
            TermIterator<T> termIterator = termIteratorQueue.Top();
            if (topTermIterator.term.CompareTo(termIterator.term) != 0)
            {
                return;
            }

            // Same term for another iterator. Combine the iterators.
            groupedTermIterators.Add(termIterator);
            termIteratorQueue.Pop();
        }
    }

    private void WritePostingLines(BytesRef term, IEnumerable<TermIterator<FieldTerms>> groupedFieldTerms, NormsProducer normsProducer, IList<FieldMetadataTermState> termStates)
    {
        termStates.Clear();
        foreach (TermIterator<FieldTerms> fieldTermIterator in groupedFieldTerms)
        {
            FieldTerms fieldTerms = (FieldTerms)fieldTermIterator;
            postingsWriter.SetField(fieldTerms.fieldMetadata.GetFieldInfo());
            BlockTermState blockTermState = WritePostingLine(fieldTerms.termsEnum, fieldTerms.fieldMetadata, normsProducer);
            if (blockTermState != null)
            {
                fieldTerms.fieldMetadata.SetLastTerm(term);
                termStates.Add(new FieldMetadataTermState(fieldTerms.fieldMetadata, blockTermState));
            }
        }
    }

    private void NextTermForIterators<T>(IList<TermIterator<T>> termIterators, PriorityQueue<TermIterator<T>> termIteratorQueue)
    {
        foreach (TermIterator<T> termIterator in termIterators)
        {
            if (termIterator.NextTerm())
            {
                // There is a next term for the iterator. Add it to the priority queue.
                termIteratorQueue.Add(termIterator);
            }
        }
    }

    private int WriteFieldMetadataList(ICollection<FieldMetadata> fieldMetadataList)
    {
        ByteBuffersDataOutput fieldsOutput = new ByteBuffersDataOutput();
        int fieldsNumber = 0;
        foreach (FieldMetadata fieldMetadata in fieldMetadataList)
        {
            if (fieldMetadata.GetNumTerms() > 0)
            {
                fieldMetadataWriter.Write(fieldsOutput, fieldMetadata);
                fieldsNumber++;
            }
        }

        WriteFieldsMetadata(fieldsNumber, fieldsOutput);
        return fieldsNumber;
    }

    protected virtual void WriteDictionary(int fieldsNumber, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        if (fieldsNumber > 0)
        {
            WriteDictionary(dictionaryBuilder);
        }

        CodecUtil.WriteFooter(dictionaryOutput);
    }

    public override void Merge(MergeState mergeState, NormsProducer normsProducer)
    {
        if (mergeState.needsIndexSort)
        {
            // This custom merging does not support sorted index.
            // Fall back to the default merge, which is inefficient for this postings format.
            base.Merge(mergeState, normsProducer);
            return;
        }

        FieldsProducer[] fieldsProducers = mergeState.fieldsProducers;
        IList<TermIterator<SegmentTerms>> segmentTermsList = new List<TermIterator<SegmentTerms>>(fieldsProducers.Length);
        for (int segmentIndex = 0; segmentIndex < fieldsProducers.Length; segmentIndex++)
        {
            FieldsProducer fieldsProducer = fieldsProducers[segmentIndex];
            // Iterate the FieldInfo provided by mergeState.fieldInfos because they may be
            // filtered by PerFieldMergeState.
            foreach (FieldInfo fieldInfo in mergeState.fieldInfos[segmentIndex])
            {
                // Iterate all fields only the get the *first* Terms instanceof STUniformSplitTerms.
                // See the break below.
                Terms terms = fieldsProducer.Terms(fieldInfo.name);
                if (terms != null)
                {
                    if (!(terms is STUniformSplitTerms))
                    {
                        // Terms is not directly an instance of STUniformSplitTerms, it is wrapped/filtered.
                        // Fall back to the default merge, which is inefficient for this postings format.
                        base.Merge(mergeState, normsProducer);
                        return;
                    }

                    STUniformSplitTerms sharedTerms = (STUniformSplitTerms)terms;
                    segmentTermsList.Add(new SegmentTerms(segmentIndex, sharedTerms.CreateMergingBlockReader(), mergeState.docMaps[segmentIndex]));
                    // We have the STUniformSplitTerms for the segment. Break the field
                    // loop to iterate the next segment.
                    break;
                }
            }
        }

        WriteSegment((blockWriter, dictionaryBuilder) => MergeSegments(mergeState, normsProducer, segmentTermsList, blockWriter, dictionaryBuilder));
    }

    private ICollection<FieldMetadata> MergeSegments(MergeState mergeState, NormsProducer normsProducer, IList<TermIterator<SegmentTerms>> segmentTermsList, STBlockWriter blockWriter, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        IList<FieldMetadata> fieldMetadataList = CreateFieldMetadataList(mergeState.mergeFieldInfos.GetEnumerator(), mergeState.segmentInfo.MaxDoc());
        Dictionary<string, MergingFieldTerms> fieldTermsMap = CreateMergingFieldTermsMap(fieldMetadataList, mergeState.fieldsProducers.Length);
        PriorityQueue<TermIterator<SegmentTerms>> segmentTermsQueue = CreateSegmentTermsQueue(segmentTermsList);
        IList<TermIterator<SegmentTerms>> groupedSegmentTerms = new List<TermIterator<SegmentTerms>>(segmentTermsList.Count);
        Dictionary<string, IList<SegmentPostings>> fieldPostingsMap = new Dictionary<string, IList<SegmentPostings>>(mergeState.fieldInfos.Length);
        IList<MergingFieldTerms> groupedFieldTerms = new List<MergingFieldTerms>(mergeState.fieldInfos.Length);
        IList<FieldMetadataTermState> termStates = new List<FieldMetadataTermState>(mergeState.fieldInfos.Length);
        while (segmentTermsQueue.Count() != 0)
        {
            TermIterator<SegmentTerms> topSegmentTerms = segmentTermsQueue.Pop();
            if (Asserts.Enabled && !(topSegmentTerms != null && topSegmentTerms.term != null))
                throw new InvalidOperationException("topSegmentTerms!=null&&topSegmentTerms.term!=null");
            BytesRef term = BytesRef.DeepCopyOf(topSegmentTerms.term);
            GroupByTerm(segmentTermsQueue, topSegmentTerms, groupedSegmentTerms);
            CombineSegmentsFields(groupedSegmentTerms, fieldPostingsMap);
            CombinePostingsPerField(term, fieldTermsMap, fieldPostingsMap, groupedFieldTerms);
            WritePostingLines(term, groupedFieldTerms, normsProducer, termStates);
            blockWriter.AddLine(term, termStates, dictionaryBuilder);
            NextTermForIterators(groupedSegmentTerms, segmentTermsQueue);
        }

        return fieldMetadataList;
    }

    private Dictionary<string, MergingFieldTerms> CreateMergingFieldTermsMap(IList<FieldMetadata> fieldMetadataList, int numSegments)
    {
        Dictionary<string, MergingFieldTerms> fieldTermsMap = new Dictionary<string, MergingFieldTerms>(fieldMetadataList.Count);
        foreach (FieldMetadata fieldMetadata in fieldMetadataList)
        {
            FieldInfo fieldInfo = fieldMetadata.GetFieldInfo();
            fieldTermsMap.Put(fieldInfo.name, new MergingFieldTerms(fieldMetadata, new STMergingTermsEnum(fieldInfo.name, numSegments)));
        }

        return fieldTermsMap;
    }

    private PriorityQueue<TermIterator<SegmentTerms>> CreateSegmentTermsQueue(IList<TermIterator<SegmentTerms>> segmentTermsList)
    {
        PriorityQueue<TermIterator<SegmentTerms>> segmentQueue = PriorityQueue.UsingComparator(segmentTermsList.Count, Comparator.NaturalOrder<TermIterator<SegmentTerms>>());
        foreach (TermIterator<SegmentTerms> segmentTerms in segmentTermsList)
        {
            if (segmentTerms.NextTerm())
            {
                // There is at least one term in the segment
                segmentQueue.Add(segmentTerms);
            }
        }

        return segmentQueue;
    }

    private void CombineSegmentsFields(IList<TermIterator<SegmentTerms>> groupedSegmentTerms, Dictionary<string, IList<SegmentPostings>> fieldPostingsMap)
    {
        fieldPostingsMap.Clear();
        foreach (TermIterator<SegmentTerms> segmentTermIterator in groupedSegmentTerms)
        {
            SegmentTerms segmentTerms = (SegmentTerms)segmentTermIterator;
            foreach (KeyValuePair<string, BlockTermState> fieldTermState in segmentTerms.fieldTermStatesMap.EntrySet())
            {
                IList<SegmentPostings> segmentPostingsList = fieldPostingsMap.ComputeIfAbsent(fieldTermState.GetKey(), (_) => new List<SegmentPostings>(groupedSegmentTerms.Count));
                segmentPostingsList.Add(new SegmentPostings(segmentTerms.segmentIndex, fieldTermState.GetValue(), segmentTerms.mergingBlockReader, segmentTerms.docMap));
            }
        }
    }

    private void CombinePostingsPerField(BytesRef term, Dictionary<string, MergingFieldTerms> fieldTermsMap, Dictionary<string, IList<SegmentPostings>> fieldPostingsMap, IList<MergingFieldTerms> groupedFieldTerms)
    {
        groupedFieldTerms.Clear();
        foreach (KeyValuePair<string, IList<SegmentPostings>> fieldPostingsEntry in fieldPostingsMap.EntrySet())
        {
            // The field defined in fieldPostingsMap comes from the FieldInfos of the SegmentReadState.
            // The fieldTermsMap contains entries for fields coming from the SegmentMergeSate.
            // So it is possible that the field is not present in fieldTermsMap because it is removed.
            MergingFieldTerms fieldTerms = fieldTermsMap.GetValueOrDefault(fieldPostingsEntry.GetKey());
            if (fieldTerms != null)
            {
                fieldTerms.ResetIterator(term, fieldPostingsEntry.GetValue());
                groupedFieldTerms.Add(fieldTerms);
            }
        }

        // Keep the fields ordered by their number in the target merge segment.
        groupedFieldTerms.Sort(Comparator.ComparingInt<MergingFieldTerms>((fieldTerms) => fieldTerms.fieldMetadata.GetFieldInfo().number));
    }

    private delegate ICollection<FieldMetadata> SharedTermsWriter(STBlockWriter blockWriter, IIndexDictionary.IBuilder dictionaryBuilder);

    internal sealed class SegmentPostings
    {
        internal readonly int segmentIndex;
        internal readonly BlockTermState termState;
        internal readonly STMergingBlockReader mergingBlockReader;
        internal readonly MergeState.DocMap docMap;
        internal SegmentPostings(int segmentIndex, BlockTermState termState, STMergingBlockReader mergingBlockReader, MergeState.DocMap docMap)
        {
            this.segmentIndex = segmentIndex;
            this.termState = termState;
            this.mergingBlockReader = mergingBlockReader;
            this.docMap = docMap;
        }

        internal PostingsEnum GetPostings(string fieldName, PostingsEnum reuse, int flags)
        {
            return mergingBlockReader.Postings(fieldName, termState, reuse, flags);
        }
    }

    private abstract class TermIterator<T> : IComparable<TermIterator<T>>
    {
        internal BytesRef term;
        internal abstract bool NextTerm();
        public virtual int CompareTo(TermIterator<T> other)
        {
            if (Asserts.Enabled && !(term != null))
                throw new InvalidOperationException("Should not be compared when the iterator is exhausted");
            int comparison = term.CompareTo(other.term);
            if (comparison == 0)
            {
                return CompareSecondary(other);
            }

            return comparison;
        }

        internal abstract int CompareSecondary(TermIterator<T> other);
    }

    private class FieldTerms : TermIterator<FieldTerms>
    {
        internal readonly FieldMetadata fieldMetadata;
        internal readonly TermsEnum termsEnum;
        internal FieldTerms(FieldMetadata fieldMetadata, TermsEnum termsEnum)
        {
            this.fieldMetadata = fieldMetadata;
            this.termsEnum = termsEnum;
        }

        internal override bool NextTerm()
        {
            term = termsEnum.Next();
            return term != null;
        }

        internal override int CompareSecondary(TermIterator<FieldTerms> other)
        {
            return fieldMetadata.GetFieldInfo().number.CompareTo(((FieldTerms)other).fieldMetadata.GetFieldInfo().number);
        }
    }

    private class MergingFieldTerms : FieldTerms
    {
        internal MergingFieldTerms(FieldMetadata fieldMetadata, STMergingTermsEnum termsEnum) : base(fieldMetadata, termsEnum)
        {
        }

        internal virtual void ResetIterator(BytesRef term, IList<SegmentPostings> segmentPostingsList)
        {
            ((STMergingTermsEnum)termsEnum).Reset(term, segmentPostingsList);
        }
    }

    private class SegmentTerms : TermIterator<SegmentTerms>
    {
        internal readonly int segmentIndex;
        internal readonly STMergingBlockReader mergingBlockReader;
        internal readonly Dictionary<string, BlockTermState> fieldTermStatesMap;
        internal readonly MergeState.DocMap docMap;
        internal SegmentTerms(int segmentIndex, STMergingBlockReader mergingBlockReader, MergeState.DocMap docMap)
        {
            this.segmentIndex = segmentIndex;
            this.mergingBlockReader = mergingBlockReader;
            this.docMap = docMap;
            this.fieldTermStatesMap = new Dictionary<string, BlockTermState>();
        }

        internal override bool NextTerm()
        {
            term = mergingBlockReader.Next();
            if (term == null)
            {
                return false;
            }

            mergingBlockReader.ReadFieldTermStatesMap(fieldTermStatesMap);
            return true;
        }

        internal override int CompareSecondary(TermIterator<SegmentTerms> other)
        {
            return segmentIndex.CompareTo(((SegmentTerms)other).segmentIndex);
        }
    }

    private class FieldsIterator : JavaIteratorAdapter<FieldInfo>, IEnumerator<FieldInfo>
    {
        private readonly IPeekableEnumerator<string> fieldNames;
        private readonly FieldInfos fieldInfos;
        internal FieldsIterator(Fields fields, FieldInfos fieldInfos)
        {
            this.fieldNames = fields.GetEnumerator().AsPeekable();
            this.fieldInfos = fieldInfos;
        }

        public override bool HasNext()
        {
            return fieldNames.HasNext();
        }

        public override FieldInfo Next()
        {
            return fieldInfos.FieldInfo(fieldNames.Next());
        }
    }
}
