using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
using Org.Apache.Lucene.Util.Packed;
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
internal sealed class FreqProxTermsWriter : TermsHash
{
    internal FreqProxTermsWriter(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Counter bytesUsed, TermsHash termVectors) : base(intBlockAllocator, byteBlockAllocator, bytesUsed, termVectors)
    {
    }

    private void ApplyDeletes(SegmentWriteState state, Fields fields)
    {
        // Process any pending Term deletes for this newly
        // flushed segment:
        if (state.segUpdates != null && state.segUpdates.deleteTerms.Count() > 0)
        {
            BufferedUpdates.DeletedTerms segDeletes = state.segUpdates.deleteTerms;
            FrozenBufferedUpdates.TermDocsIterator iterator = new FrozenBufferedUpdates.TermDocsIterator(fields, true);
            segDeletes.ForEachOrdered(((term, docId) =>
            {
                DocIdSetIterator postings = iterator.NextTerm(term.Field(), term.Bytes());
                if (postings != null)
                {
                    if (!(docId < PostingsEnum.NO_MORE_DOCS))
                        Debug.Fail("docId<PostingsEnum.NO_MORE_DOCS");
                    int doc;
                    while ((doc = postings.NextDoc()) < docId)
                    {
                        if (state.liveDocs == null)
                        {
                            state.liveDocs = new FixedBitSet(state.segmentInfo.MaxDoc());
                            state.liveDocs[0] = state.segmentInfo.MaxDoc();
                        }

                        if (state.liveDocs.GetAndClear(doc))
                        {
                            state.delCountOnFlush++;
                        }
                    }
                }
            }));
        }
    }

    public override void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, NormsProducer norms)
    {
        base.Flush(fieldsToFlush, state, sortMap, norms);
        // Gather all fields that saw any postings:
        IList<FreqProxTermsWriterPerField> allFields = new List();
        foreach (TermsHashPerField f in fieldsToFlush.Values())
        {
            FreqProxTermsWriterPerField perField = (FreqProxTermsWriterPerField)(f);
            if (perField.GetNumTerms() > 0)
            {
                perField.SortTerms();
                if (!(perField.indexOptions != IndexOptions.NONE))
                    Debug.Fail("perField.indexOptions!=IndexOptions.NONE");
                allFields.Add(perField);
            }
        }

        if (!state.fieldInfos.HasPostings())
        {
            if (!(allFields.IsEmpty()))
                Debug.Fail("allFields.IsEmpty()");
            return;
        }

        // Sort by field name
        CollectionUtil.IntroSort(allFields);
        Fields fields = new FreqProxFields(allFields);
        ApplyDeletes(state, fields);
        if (sortMap != null)
        {
            Org.Apache.Lucene.Index.Sorter.DocMap docMap = sortMap;
            FieldInfos infos = state.fieldInfos;
            fields = new AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields(fields, infos, docMap);
        }

        using (FieldsConsumer consumer = state.segmentInfo.GetCodec().PostingsFormat().FieldsConsumer(state))
        {
            consumer.Write(fields, norms);
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields : FilterLeafReader.FilterFields
    {
        public override Terms Terms(string field)
        {
            Terms terms = @in.Terms(field);
            if (terms == null)
            {
                return null;
            }
            else
            {
                return new SortingTerms(terms, infos.FieldInfo(field).GetIndexOptions(), docMap);
            }
        }

        private readonly Org.Apache.Lucene.Index.Fields fields;
        private readonly FieldInfos infos;
        private readonly Org.Apache.Lucene.Index.Sorter.DocMap docMap;
        public AnonymousOrgApacheLuceneIndexFilterLeafReaderFilterFields(Org.Apache.Lucene.Index.Fields fields, FieldInfos infos, Org.Apache.Lucene.Index.Sorter.DocMap docMap) : base(fields)
        {
            this.fields = fields;
            this.infos = infos;
            this.docMap = docMap;
        }
    }

    public override TermsHashPerField AddField(FieldInvertState invertState, FieldInfo fieldInfo)
    {
        return new FreqProxTermsWriterPerField(invertState, this, fieldInfo, nextTermsHash.AddField(invertState, fieldInfo));
    }

    internal class SortingTerms : FilterLeafReader.FilterTerms
    {
        private readonly Org.Apache.Lucene.Index.Sorter.DocMap docMap;
        private readonly IndexOptions indexOptions;
        internal SortingTerms(Terms @in, IndexOptions indexOptions, Org.Apache.Lucene.Index.Sorter.DocMap docMap) : base(@in)
        {
            this.docMap = docMap;
            this.indexOptions = indexOptions;
        }

        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            return new SortingTermsEnum(@in.GetEnumerator(), docMap, indexOptions);
        }

        public override Org.Apache.Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            return new SortingTermsEnum(@in.Intersect(compiled, startTerm), docMap, indexOptions);
        }
    }

    private class SortingTermsEnum : FilterLeafReader.FilterTermsEnum
    {
        // pkg-protected to avoid synthetic accessor methods
        internal readonly Org.Apache.Lucene.Index.Sorter.DocMap docMap;
        private readonly IndexOptions indexOptions;
        internal SortingTermsEnum(Org.Apache.Lucene.Index.TermsEnum @in, Org.Apache.Lucene.Index.Sorter.DocMap docMap, IndexOptions indexOptions) : base(@in)
        {
            this.docMap = docMap;
            this.indexOptions = indexOptions;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            if (indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0 && PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS))
            {
                PostingsEnum inReuse;
                SortingPostingsEnum wrapReuse;
                if (reuse != null && reuse is SortingPostingsEnum)
                {
                    // if we're asked to reuse the given DocsEnum and it is Sorting, return
                    // the wrapped one, since some Codecs expect it.
                    wrapReuse = (SortingPostingsEnum)(reuse);
                    inReuse = wrapReuse.GetWrapped();
                }
                else
                {
                    wrapReuse = new SortingPostingsEnum();
                    inReuse = reuse;
                }

                PostingsEnum inDocsAndPositions = @in.Postings(inReuse, flags);
                // we ignore the fact that positions/offsets may be stored but not asked for,
                // since this code is expected to be used during addIndexes which will
                // ask for everything. if that assumption changes in the future, we can
                // factor in whether 'flags' says offsets are not required.
                bool storePositions = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
                bool storeOffsets = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
                wrapReuse.Reset(docMap, inDocsAndPositions, storePositions, storeOffsets);
                return wrapReuse;
            }

            PostingsEnum inReuse;
            SortingDocsEnum wrapReuse;
            if (reuse != null && reuse is SortingDocsEnum)
            {
                // if we're asked to reuse the given DocsEnum and it is Sorting, return
                // the wrapped one, since some Codecs expect it.
                wrapReuse = (SortingDocsEnum)(reuse);
                inReuse = wrapReuse.GetWrapped();
            }
            else
            {
                wrapReuse = new SortingDocsEnum();
                inReuse = reuse;
            }

            PostingsEnum inDocs = @in.Postings(inReuse, flags);
            wrapReuse.Reset(docMap, inDocs);
            return wrapReuse;
        }
    }

    internal class SortingDocsEnum : PostingsEnum
    {
        private readonly LSBRadixSorter sorter;
        private PostingsEnum @in;
        private int[] docs = IntsRef.EMPTY_INTS;
        private int docIt;
        private int upTo;
        internal SortingDocsEnum()
        {
            sorter = new LSBRadixSorter();
        }

        internal virtual void Reset(Org.Apache.Lucene.Index.Sorter.DocMap docMap, PostingsEnum @in)
        {
            this.@in = @in;
            int i = 0;
            for (int doc = @in.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = @in.NextDoc())
            {
                if (docs.Length <= i)
                {
                    docs = ArrayUtil.Grow(docs);
                }

                docs[i++] = docMap.OldToNew(doc);
            }

            upTo = i;
            if (docs.Length == upTo)
            {
                docs = ArrayUtil.Grow(docs);
            }

            docs[upTo] = DocIdSetIterator.NO_MORE_DOCS;
            int maxDoc = docMap.Count();
            int numBits = PackedInts.BitsRequired(Math.Max(0, maxDoc - 1));
            // Even though LSBRadixSorter cannot take advantage of partial ordering like TimSorter it is
            // often still faster for nearly-sorted inputs.
            sorter.Sort(numBits, docs, upTo);
            docIt = -1;
        }

        internal virtual PostingsEnum GetWrapped()
        {
            return @in;
        }

        public override int Advance(int target)
        {
            // need to support it for checkIndex, but in practice it won't be called, so
            // don't bother to implement efficiently for now.
            return SlowAdvance(target);
        }

        public override int DocID()
        {
            return docIt < 0 ? -1 : docs[docIt];
        }

        public override int NextDoc()
        {
            return docs[++docIt];
        }

        public override long Cost()
        {
            return upTo;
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
    }

    internal class SortingPostingsEnum : PostingsEnum
    {
        /// <summary>
        /// A {@link TimSorter} which sorts two parallel arrays of doc IDs and offsets in one go. Everyti
        /// me a doc ID is 'swapped', its corresponding offset is swapped too.
        /// </summary>
        private sealed class DocOffsetSorter : TimSorter
        {
            private int[] docs;
            private long[] offsets;
            private int[] tmpDocs;
            private long[] tmpOffsets;
            public DocOffsetSorter(int numTempSlots) : base(numTempSlots)
            {
                this.tmpDocs = IntsRef.EMPTY_INTS;
                this.tmpOffsets = LongsRef.EMPTY_LONGS;
            }

            public void Reset(int[] docs, long[] offsets)
            {
                this.docs = docs;
                this.offsets = offsets;
            }

            protected int Compare(int i, int j)
            {
                return docs[i] - docs[j];
            }

            protected void Swap(int i, int j)
            {
                int tmpDoc = docs[i];
                docs[i] = docs[j];
                docs[j] = tmpDoc;
                long tmpOffset = offsets[i];
                offsets[i] = offsets[j];
                offsets[j] = tmpOffset;
            }

            protected override void Copy(int src, int dest)
            {
                docs[dest] = docs[src];
                offsets[dest] = offsets[src];
            }

            protected override void Save(int i, int len)
            {
                if (tmpDocs.Length < len)
                {
                    tmpDocs = new int[ArrayUtil.Oversize(len, sizeof(int))];
                    tmpOffsets = new long[tmpDocs.Length];
                }

                Array.Copy(docs, i, tmpDocs, 0, len);
                Array.Copy(offsets, i, tmpOffsets, 0, len);
            }

            protected override void Restore(int i, int j)
            {
                docs[j] = tmpDocs[i];
                offsets[j] = tmpOffsets[i];
            }

            protected override int CompareSaved(int i, int j)
            {
                return tmpDocs[i] - docs[j];
            }
        }

        private DocOffsetSorter sorter;
        private int[] docs = IntsRef.EMPTY_INTS;
        private long[] offsets = LongsRef.EMPTY_LONGS;
        private int upto;
        private ByteBuffersDataInput postingInput;
        private PostingsEnum @in;
        private bool storePositions, storeOffsets;
        private int docIt;
        private int pos;
        private int startOffset;
        private int endOffset;
        private readonly BytesRef payload = new BytesRef();
        private int currFreq;
        private readonly ByteBuffersDataOutput buffer = ByteBuffersDataOutput.NewResettableInstance();
        internal virtual void Reset(Org.Apache.Lucene.Index.Sorter.DocMap docMap, PostingsEnum @in, bool storePositions, bool storeOffsets)
        {
            this.@in = @in;
            this.storePositions = storePositions;
            this.storeOffsets = storeOffsets;
            if (sorter == null)
            {
                int numTempSlots = docMap.Count() / 8;
                sorter = new DocOffsetSorter(numTempSlots);
            }

            docIt = -1;
            startOffset = -1;
            endOffset = -1;
            buffer.Reset();
            int doc;
            int i = 0;
            while ((doc = @in.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (i == docs.Length)
                {
                    int newLength = ArrayUtil.Oversize(i + 1, 4);
                    docs = ArrayUtil.GrowExact(docs, newLength);
                    offsets = ArrayUtil.GrowExact(offsets, newLength);
                }

                docs[i] = docMap.OldToNew(doc);
                offsets[i] = buffer.Count();
                AddPositions(@in, buffer);
                i++;
            }

            upto = i;
            sorter.Reset(docs, offsets);
            sorter.Sort(0, upto);
            this.postingInput = buffer.ToDataInput();
        }

        private void AddPositions(PostingsEnum @in, Org.Apache.Lucene.Store.DataOutput @out)
        {
            int freq = @in.Freq();
            @out.WriteVInt(freq);
            if (storePositions)
            {
                int previousPosition = 0;
                int previousEndOffset = 0;
                for (int i = 0; i < freq; i++)
                {
                    int pos = @in.NextPosition();
                    BytesRef payload = @in.GetPayload();
                    // The low-order bit of token is set only if there is a payload, the
                    // previous bits are the delta-encoded position.
                    int token = (pos - previousPosition) << 1 | (payload == null ? 0 : 1);
                    @out.WriteVInt(token);
                    previousPosition = pos;
                    if (storeOffsets)
                    {
                        // don't encode offsets if they are not stored
                        int startOffset = @in.StartOffset();
                        int endOffset = @in.EndOffset();
                        @out.WriteVInt(startOffset - previousEndOffset);
                        @out.WriteVInt(endOffset - startOffset);
                        previousEndOffset = endOffset;
                    }

                    if (payload != null)
                    {
                        @out.WriteVInt(payload.length);
                        @out.WriteBytes(payload.bytes, payload.offset, payload.length);
                    }
                }
            }
        }

        public override int Advance(int target)
        {
            // need to support it for checkIndex, but in practice it won't be called, so
            // don't bother to implement efficiently for now.
            return SlowAdvance(target);
        }

        public override int DocID()
        {
            return docIt < 0 ? -1 : docIt >= upto ? NO_MORE_DOCS : docs[docIt];
        }

        public override int EndOffset()
        {
            return endOffset;
        }

        public override int Freq()
        {
            return currFreq;
        }

        public override BytesRef GetPayload()
        {
            return payload.length == 0 ? null : payload;
        }

        public override int NextDoc()
        {
            if (++docIt >= upto)
                return DocIdSetIterator.NO_MORE_DOCS;
            postingInput.Seek(offsets[docIt]);
            currFreq = postingInput.ReadVInt();
            // reset variables used in nextPosition
            pos = 0;
            endOffset = 0;
            return docs[docIt];
        }

        public override int NextPosition()
        {
            if (storePositions == false)
            {
                return -1;
            }

            int token = postingInput.ReadVInt();
            pos += token >>> 1;
            if (storeOffsets)
            {
                startOffset = endOffset + postingInput.ReadVInt();
                endOffset = startOffset + postingInput.ReadVInt();
            }

            if ((token & 1) != 0)
            {
                payload.offset = 0;
                payload.length = postingInput.ReadVInt();
                if (payload.length > payload.bytes.Length)
                {
                    payload.bytes = new byte[ArrayUtil.Oversize(payload.length, 1)];
                }

                postingInput.ReadBytes(payload.bytes, 0, payload.length);
            }
            else
            {
                payload.length = 0;
            }

            return pos;
        }

        public override int StartOffset()
        {
            return startOffset;
        }

        /// <summary>
        /// Returns the wrapped {@link PostingsEnum}.
        /// </summary>
        internal virtual PostingsEnum GetWrapped()
        {
            return @in;
        }

        public override long Cost()
        {
            return @in.Cost();
        }
    }
}
