using static Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms.STUniformSplitPostingsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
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
        WriteSegment(((blockWriter, dictionaryBuilder) => WriteSingleSegment(fields, normsProducer, blockWriter, dictionaryBuilder)));
    }

    /// <summary>
    /// Writes the new segment with the provided {@link SharedTermsWriter}, which can be either a
    /// single segment writer, or a multiple segment merging writer.
    /// </summary>
    private void WriteSegment(SharedTermsWriter termsWriter)
    {
        STBlockWriter blockWriter = new STBlockWriter(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder);
        IndexDictionary.Builder dictionaryBuilder = new FSTDictionary.Builder();
        Collection<FieldMetadata> fieldMetadataList = termsWriter.WriteSharedTerms(blockWriter, dictionaryBuilder);
        blockWriter.FinishLastBlock(dictionaryBuilder);
        int fieldsNumber = WriteFieldMetadataList(fieldMetadataList);
        WriteDictionary(fieldsNumber, dictionaryBuilder);
    }

    private Collection<FieldMetadata> WriteSingleSegment(Fields fields, NormsProducer normsProducer, STBlockWriter blockWriter, IndexDictionary.Builder dictionaryBuilder)
    {
        IList<FieldMetadata> fieldMetadataList = CreateFieldMetadataList(new FieldsIterator(fields, fieldInfos), maxDoc);
        TermIteratorQueue<FieldTerms> fieldTermsQueue = CreateFieldTermsQueue(fields, fieldMetadataList);
        IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms>> groupedFieldTerms = new List(fieldTermsQueue.Count);
        IList<FieldMetadataTermState> termStates = new List(fieldTermsQueue.Count);
        while (fieldTermsQueue.Count() != 0)
        {
            Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms> topFieldTerms = fieldTermsQueue.PopTerms();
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
        IList<FieldMetadata> fieldMetadataList = new List();
        while (fieldInfos.HasNext())
        {
            FieldMetadata fieldMetadata = new FieldMetadata(fieldInfos.Next(), maxDoc);
            fieldMetadata.SetDictionaryStartFP(dictionaryOutput.GetFilePointer());
            fieldMetadataList.Add(fieldMetadata);
        }

        return fieldMetadataList;
    }

    private TermIteratorQueue<FieldTerms> CreateFieldTermsQueue(Fields fields, IList<FieldMetadata> fieldMetadataList)
    {
        TermIteratorQueue<FieldTerms> fieldQueue = new TermIteratorQueue(fieldMetadataList.Count);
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

    private void GroupByTerm<T>(TermIteratorQueue<T> termIteratorQueue, Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> topTermIterator, IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T>> groupedTermIterators)
    {
        groupedTermIterators.Clear();
        groupedTermIterators.Add(topTermIterator);
        while (termIteratorQueue.Count() != 0)
        {
            Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> termIterator = termIteratorQueue.Top();
            if (topTermIterator.term.CompareTo(termIterator.term) != 0)
            {
                return;
            }

            // Same term for another iterator. Combine the iterators.
            groupedTermIterators.Add(termIterator);
            termIteratorQueue.Pop();
        }
    }

    private void WritePostingLines(BytesRef term, IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms>> groupedFieldTerms, NormsProducer normsProducer, IList<FieldMetadataTermState> termStates)
    {
        termStates.Clear();
        foreach (Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms> fieldTermIterator in groupedFieldTerms)
        {
            FieldTerms fieldTerms = (FieldTerms)(fieldTermIterator);
            postingsWriter.SetField(fieldTerms.fieldMetadata.GetFieldInfo());
            BlockTermState blockTermState = WritePostingLine(fieldTerms.termsEnum, fieldTerms.fieldMetadata, normsProducer);
            if (blockTermState != null)
            {
                fieldTerms.fieldMetadata.SetLastTerm(term);
                termStates.Add(new FieldMetadataTermState(fieldTerms.fieldMetadata, blockTermState));
            }
        }
    }

    private void NextTermForIterators<T>(IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T>> termIterators, TermIteratorQueue<T> termIteratorQueue)
    {
        foreach (Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> termIterator in termIterators)
        {
            if (termIterator.NextTerm())
            {
                // There is a next term for the iterator. Add it to the priority queue.
                termIteratorQueue.Add(termIterator);
            }
        }
    }

    private int WriteFieldMetadataList(Collection<FieldMetadata> fieldMetadataList)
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

    protected virtual void WriteDictionary(int fieldsNumber, IndexDictionary.Builder dictionaryBuilder)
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
        IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>> segmentTermsList = new List(fieldsProducers.Length);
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

                    STUniformSplitTerms sharedTerms = (STUniformSplitTerms)(terms);
                    segmentTermsList.Add(new SegmentTerms(segmentIndex, sharedTerms.CreateMergingBlockReader(), mergeState.docMaps[segmentIndex]));
                    // We have the STUniformSplitTerms for the segment. Break the field
                    // loop to iterate the next segment.
                    break;
                }
            }
        }

        WriteSegment(((blockWriter, dictionaryBuilder) => MergeSegments(mergeState, normsProducer, segmentTermsList, blockWriter, dictionaryBuilder)));
    }

    private Collection<FieldMetadata> MergeSegments(MergeState mergeState, NormsProducer normsProducer, IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>> segmentTermsList, STBlockWriter blockWriter, IndexDictionary.Builder dictionaryBuilder)
    {
        IList<FieldMetadata> fieldMetadataList = CreateFieldMetadataList(mergeState.mergeFieldInfos.GetEnumerator(), mergeState.segmentInfo.MaxDoc());
        Dictionary<string, MergingFieldTerms> fieldTermsMap = CreateMergingFieldTermsMap(fieldMetadataList, mergeState.fieldsProducers.Length);
        TermIteratorQueue<SegmentTerms> segmentTermsQueue = CreateSegmentTermsQueue(segmentTermsList);
        IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>> groupedSegmentTerms = new List(segmentTermsList.Count);
        Dictionary<string, IList<SegmentPostings>> fieldPostingsMap = CollectionUtil.NewHashMap(mergeState.fieldInfos.Length);
        IList<MergingFieldTerms> groupedFieldTerms = new List(mergeState.fieldInfos.Length);
        IList<FieldMetadataTermState> termStates = new List(mergeState.fieldInfos.Length);
        while (segmentTermsQueue.Count() != 0)
        {
            Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms> topSegmentTerms = segmentTermsQueue.PopTerms();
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
        Dictionary<string, MergingFieldTerms> fieldTermsMap = CollectionUtil.NewHashMap(fieldMetadataList.Count);
        foreach (FieldMetadata fieldMetadata in fieldMetadataList)
        {
            FieldInfo fieldInfo = fieldMetadata.GetFieldInfo();
            fieldTermsMap.Put(fieldInfo.name, new MergingFieldTerms(fieldMetadata, new STMergingTermsEnum(fieldInfo.name, numSegments)));
        }

        return fieldTermsMap;
    }

    private TermIteratorQueue<SegmentTerms> CreateSegmentTermsQueue(IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>> segmentTermsList)
    {
        TermIteratorQueue<SegmentTerms> segmentQueue = new TermIteratorQueue(segmentTermsList.Count);
        foreach (Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms> segmentTerms in segmentTermsList)
        {
            if (segmentTerms.NextTerm())
            {
                // There is at least one term in the segment
                segmentQueue.Add(segmentTerms);
            }
        }

        return segmentQueue;
    }

    private void CombineSegmentsFields(IList<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>> groupedSegmentTerms, Dictionary<string, IList<SegmentPostings>> fieldPostingsMap)
    {
        fieldPostingsMap.Clear();
        foreach (Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms> segmentTermIterator in groupedSegmentTerms)
        {
            SegmentTerms segmentTerms = (SegmentTerms)(segmentTermIterator);
            foreach (KeyValuePair<string, BlockTermState> fieldTermState in segmentTerms.fieldTermStatesMap.EntrySet())
            {
                IList<SegmentPostings> segmentPostingsList = fieldPostingsMap.ComputeIfAbsent(fieldTermState.GetKey(), ((k) => new List(groupedSegmentTerms.Count)));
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
            MergingFieldTerms fieldTerms = fieldTermsMap[fieldPostingsEntry.GetKey()];
            if (fieldTerms != null)
            {
                fieldTerms.ResetIterator(term, fieldPostingsEntry.GetValue());
                groupedFieldTerms.Add(fieldTerms);
            }
        }

        // Keep the fields ordered by their number in the target merge segment.
        groupedFieldTerms.Sort(Comparator.ComparingInt(((fieldTerms) => fieldTerms.fieldMetadata.GetFieldInfo().number)));
    }

    private interface SharedTermsWriter
    {
        Collection<FieldMetadata> WriteSharedTerms(STBlockWriter blockWriter, IndexDictionary.Builder dictionaryBuilder);
    }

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

    private class TermIteratorQueue<T> : PriorityQueue<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T>>
    {
        internal TermIteratorQueue(int numFields) : base(numFields)
        {
        }

        protected override bool LessThan(Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> a, Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> b)
        {
            return a.CompareTo(b) < 0;
        }

        internal virtual Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> PopTerms()
        {
            Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> topTerms = Pop();
            if (!(topTerms != null))
                Debug.Fail("topTerms!=null");
            if (!(topTerms.term != null))
                Debug.Fail("topTerms.term!=null");
            return topTerms;
        }
    }

    private abstract class TermIterator<T> : IComparable<Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T>>
    {
        internal BytesRef term;
        internal abstract bool NextTerm();
        public virtual int CompareTo(Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> other)
        {
            if (!(term != null))
                Debug.Fail("Should not be compared when the iterator is exhausted");
            int comparison = term.CompareTo(other.term);
            if (comparison == 0)
            {
                return CompareSecondary(other);
            }

            return comparison;
        }

        internal abstract int CompareSecondary(Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<T> other);
    }

    private class FieldTerms : Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms>
    {
        internal readonly FieldMetadata fieldMetadata;
        internal readonly Org.Apache.Lucene.Index.TermsEnum termsEnum;
        internal FieldTerms(FieldMetadata fieldMetadata, Org.Apache.Lucene.Index.TermsEnum termsEnum)
        {
            this.fieldMetadata = fieldMetadata;
            this.termsEnum = termsEnum;
        }

        internal override bool NextTerm()
        {
            term = termsEnum.Next();
            return term != null;
        }

        internal override int CompareSecondary(Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<FieldTerms> other)
        {
            return Integer.Compare(fieldMetadata.GetFieldInfo().number, ((FieldTerms)(other)).fieldMetadata.GetFieldInfo().number);
        }
    }

    private class MergingFieldTerms : FieldTerms
    {
        internal MergingFieldTerms(FieldMetadata fieldMetadata, STMergingTermsEnum termsEnum) : base(fieldMetadata, termsEnum)
        {
        }

        internal virtual void ResetIterator(BytesRef term, IList<SegmentPostings> segmentPostingsList)
        {
            ((STMergingTermsEnum)(termsEnum)).Reset(term, segmentPostingsList);
        }
    }

    private class SegmentTerms : Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms>
    {
        private readonly int segmentIndex;
        private readonly STMergingBlockReader mergingBlockReader;
        private readonly Dictionary<string, BlockTermState> fieldTermStatesMap;
        private readonly MergeState.DocMap docMap;
        internal SegmentTerms(int segmentIndex, STMergingBlockReader mergingBlockReader, MergeState.DocMap docMap)
        {
            this.segmentIndex = segmentIndex;
            this.mergingBlockReader = mergingBlockReader;
            this.docMap = docMap;
            this.fieldTermStatesMap = new Dictionary();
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

        internal override int CompareSecondary(Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator<SegmentTerms> other)
        {
            return Integer.Compare(segmentIndex, ((SegmentTerms)(other)).segmentIndex);
        }
    }

    private class FieldsIterator : IEnumerator<FieldInfo>
    {
        private readonly IEnumerator<string> fieldNames;
        private readonly FieldInfos fieldInfos;
        internal FieldsIterator(Fields fields, FieldInfos fieldInfos)
        {
            this.fieldNames = fields.GetEnumerator();
            this.fieldInfos = fieldInfos;
        }

        public virtual bool HasNext()
        {
            return fieldNames.HasNext();
        }

        public virtual FieldInfo Next()
        {
            return fieldInfos.FieldInfo(fieldNames.Next());
        }

        Org.Apache.Lucene.Index.FieldInfo System.Collections.Generic.IEnumerator<Org.Apache.Lucene.Index.FieldInfo>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }
}
