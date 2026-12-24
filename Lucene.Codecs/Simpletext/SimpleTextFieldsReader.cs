using static Lucene.Codecs.Simpletext.SimpleTextFieldsWriter;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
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
using LongPair = Lucene.Util.Fst.PairOutputs<J2N.Numerics.Int64, J2N.Numerics.Int64>.Pair<J2N.Numerics.Int64, J2N.Numerics.Int64>;
using Int64 = J2N.Numerics.Int64;
namespace Lucene.Codecs.Simpletext;
internal class SimpleTextFieldsReader : FieldsProducer
{
    private readonly TreeMap<string, long> fields;
    private readonly IndexInput @in;
    private readonly FieldInfos fieldInfos;
    private readonly int maxDoc;
    public SimpleTextFieldsReader(SegmentReadState state)
    {
        this.maxDoc = state.segmentInfo.MaxDoc();
        fieldInfos = state.fieldInfos;
        @in = state.directory.OpenInput(SimpleTextPostingsFormat.GetPostingsFileName(state.segmentInfo.name, state.segmentSuffix), state.context);
        try
        {
            fields = ReadFields(@in.Clone());
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    private TreeMap<string, long> ReadFields(IndexInput @in)
    {
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(@in);
        BytesRefBuilder scratch = new BytesRefBuilder();
        TreeMap<string, long> fields = new TreeMap<string, long>(StringComparer.Ordinal);
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (scratch.Get().Equals(END))
            {
                SimpleTextUtil.CheckFooter(input);
                return fields;
            }
            else if (StringHelper.StartsWith(scratch.Get(), FIELD))
            {
                string fieldName = Encoding.UTF8.GetString(scratch.Bytes(), FIELD.length, scratch.Length() - FIELD.length);
                fields.Put(fieldName, input.GetFilePointer());
            }
        }
    }

    private class SimpleTextTermsEnum : BaseTermsEnum
    {
        private readonly IndexOptions indexOptions;
        private int docFreq;
        private long totalTermFreq;
        private long docsStart;
        private long skipPointer;
        private bool ended;
        private readonly BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> fstEnum;
        public SimpleTextTermsEnum(SimpleTextFieldsReader pclass, FST<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> fst, IndexOptions indexOptions)
        {
            this.pclass = pclass;
            this.indexOptions = indexOptions;
            fstEnum = new BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>(fst);
        }

        public override bool SeekExact(BytesRef text)
        {
            BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>.InputOutput<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> result = fstEnum.SeekExact(text);
            if (result != null)
            {
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.output;
                LongPair pair1 = pair.output1;
                LongPair pair2 = pair.output2;
                docsStart = pair1.output1;
                skipPointer = pair1.output2;
                docFreq = pair2.output1.IntValue();
                totalTermFreq = pair2.output2;
                return true;
            }
            else
            {
                return false;
            }
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            // System.out.println("seek to text=" + text.utf8ToString());
            BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>.InputOutput<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> result = fstEnum.SeekCeil(text);
            if (result == null)
            {
                // System.out.println("  end");
                return SeekStatus.END;
            }
            else
            {
                // System.out.println("  got text=" + term.utf8ToString());
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.output;
                LongPair pair1 = pair.output1;
                LongPair pair2 = pair.output2;
                docsStart = pair1.output1;
                skipPointer = pair1.output2;
                docFreq = pair2.output1.IntValue();
                totalTermFreq = pair2.output2;
                if (result.input.Equals(text))
                {
                    // System.out.println("  match docsStart=" + docsStart);
                    return SeekStatus.FOUND;
                }
                else
                {
                    // System.out.println("  not match docsStart=" + docsStart);
                    return SeekStatus.NOT_FOUND;
                }
            }
        }

        public override BytesRef Next()
        {
            if (Asserts.Enabled && !(!ended))
                throw new InvalidOperationException("!ended");
            BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>.InputOutput<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> result = fstEnum.Next();
            if (result != null)
            {
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.output;
                LongPair pair1 = pair.output1;
                LongPair pair2 = pair.output2;
                docsStart = pair1.output1;
                skipPointer = pair1.output2;
                docFreq = pair2.output1.IntValue();
                totalTermFreq = pair2.output2;
                return result.input;
            }
            else
            {
                return null;
            }
        }

        public override BytesRef Term()
        {
            return fstEnum.Current().input;
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            return docFreq;
        }

        public override long TotalTermFreq()
        {
            return indexOptions == IndexOptions.DOCS ? docFreq : totalTermFreq;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            bool hasPositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            if (hasPositions && PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
            {
                SimpleTextPostingsEnum docsAndPositionsEnum;
                if (reuse != null && reuse is SimpleTextPostingsEnum simpleTextPostingsEnum && simpleTextPostingsEnum.CanReuse(this.pclass.@in))
                {
                    docsAndPositionsEnum = simpleTextPostingsEnum;
                }
                else
                {
                    docsAndPositionsEnum = new SimpleTextPostingsEnum(pclass);
                }

                return docsAndPositionsEnum.Reset(docsStart, indexOptions, docFreq, skipPointer);
            }

            SimpleTextDocsEnum docsEnum;
            if (reuse != null && reuse is SimpleTextDocsEnum simpleTextDocsEnum && simpleTextDocsEnum.CanReuse(this.pclass.@in))
            {
                docsEnum = simpleTextDocsEnum;
            }
            else
            {
                docsEnum = new SimpleTextDocsEnum(pclass);
            }

            return docsEnum.Reset(docsStart, indexOptions == IndexOptions.DOCS, docFreq, skipPointer);
        }

        public override ImpactsEnum Impacts(int flags)
        {
            if (docFreq <= SimpleTextSkipWriter.BLOCK_SIZE)
            {
                // no skip data
                return new SlowImpactsEnum(Postings(null, flags));
            }

            return (ImpactsEnum)(Postings(null, flags));
        }
        private readonly SimpleTextFieldsReader pclass;
    }

    private class SimpleTextDocsEnum : ImpactsEnum
    {
        private readonly IndexInput inStart;
        private readonly IndexInput @in;
        private bool omitTF;
        private int docID = -1;
        private int tf;
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        private int cost;
        // for skip list data
        private SimpleTextSkipReader skipReader;
        private int nextSkipDoc = 0;
        private long seekTo = -1;
        public SimpleTextDocsEnum(SimpleTextFieldsReader pclass)
        {
            this.pclass = pclass;
            this.inStart = this.pclass.@in;
            this.@in = this.inStart.Clone();
            this.skipReader = new SimpleTextSkipReader(this.inStart.Clone());
        }

        public virtual bool CanReuse(IndexInput @in)
        {
            return @in == inStart;
        }

        public virtual SimpleTextDocsEnum Reset(long fp, bool omitTF, int docFreq, long skipPointer)
        {
            @in.Seek(fp);
            this.omitTF = omitTF;
            docID = -1;
            tf = 1;
            cost = docFreq;
            skipReader.Reset(skipPointer, docFreq);
            nextSkipDoc = 0;
            seekTo = -1;
            return this;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            return tf;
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

        public override int NextDoc()
        {
            return Advance(docID + 1);
        }

        private int ReadDoc()
        {
            if (docID == NO_MORE_DOCS)
            {
                return docID;
            }

            bool first = true;
            int termFreq = 0;
            while (true)
            {
                long lineStart = @in.GetFilePointer();
                SimpleTextUtil.ReadLine(@in, scratch);
                if (StringHelper.StartsWith(scratch.Get(), DOC))
                {
                    if (!first)
                    {
                        @in.Seek(lineStart);
                        if (!omitTF)
                        {
                            tf = termFreq;
                        }

                        return docID;
                    }

                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), DOC.length, scratch.Length() - DOC.length);
                    docID = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                    termFreq = 0;
                    first = false;
                }
                else if (StringHelper.StartsWith(scratch.Get(), FREQ))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), FREQ.length, scratch.Length() - FREQ.length);
                    termFreq = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                }
                else if (StringHelper.StartsWith(scratch.Get(), POS))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), START_OFFSET))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), END_OFFSET))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), PAYLOAD))
                {
                }
                else
                {
                    if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SKIP_LIST) || StringHelper.StartsWith(scratch.Get(), TERM) || StringHelper.StartsWith(scratch.Get(), FIELD) || StringHelper.StartsWith(scratch.Get(), END)))
                        throw new InvalidOperationException("scratch=" + scratch.Get().Utf8ToString());
                    if (!first)
                    {
                        @in.Seek(lineStart);
                        if (!omitTF)
                        {
                            tf = termFreq;
                        }

                        return docID;
                    }

                    return docID = NO_MORE_DOCS;
                }
            }
        }

        private int AdvanceTarget(int target)
        {
            if (seekTo > 0)
            {
                @in.Seek(seekTo);
                seekTo = -1;
            }

            if (Asserts.Enabled && !(DocID() < target))
                throw new InvalidOperationException("DocID()<target");
            int doc;
            do
            {
                doc = ReadDoc();
            }
            while (doc < target);
            return doc;
        }

        public override int Advance(int target)
        {
            AdvanceShallow(target);
            return AdvanceTarget(target);
        }

        public override long Cost()
        {
            return cost;
        }

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                skipReader.SkipTo(target);
                if (skipReader.GetNextSkipDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    seekTo = skipReader.GetNextSkipDocFP();
                }

                nextSkipDoc = skipReader.GetNextSkipDoc();
            }

            if (Asserts.Enabled && !(nextSkipDoc >= target))
                throw new InvalidOperationException("nextSkipDoc>=target");
        }

        public override Impacts GetImpacts()
        {
            AdvanceShallow(docID);
            return skipReader.GetImpacts();
        }
        private SimpleTextFieldsReader pclass;
    }

    private class SimpleTextPostingsEnum : ImpactsEnum
    {
        private readonly IndexInput inStart;
        private readonly IndexInput @in;
        private int docID = -1;
        private int tf;
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly BytesRefBuilder scratch2 = new BytesRefBuilder();
        private readonly CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        private readonly CharsRefBuilder scratchUTF16_2 = new CharsRefBuilder();
        private int pos;
        private BytesRef payload;
        private long nextDocStart;
        private bool readOffsets;
        private bool readPositions;
        private int startOffset;
        private int endOffset;
        private int cost;
        // for skip list data
        private SimpleTextSkipReader skipReader;
        private int nextSkipDoc = 0;
        private long seekTo = -1;
        public SimpleTextPostingsEnum(SimpleTextFieldsReader pclass)
        {
            this.pclass = pclass;
            this.inStart = this.pclass.@in;
            this.@in = inStart.Clone();
            this.skipReader = new SimpleTextSkipReader(this.inStart.Clone());
        }

        public virtual bool CanReuse(IndexInput @in)
        {
            return @in == inStart;
        }

        public virtual SimpleTextPostingsEnum Reset(long fp, IndexOptions indexOptions, int docFreq, long skipPointer)
        {
            nextDocStart = fp;
            docID = -1;
            readPositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            readOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            if (!readOffsets)
            {
                startOffset = -1;
                endOffset = -1;
            }

            cost = docFreq;
            skipReader.Reset(skipPointer, docFreq);
            nextSkipDoc = 0;
            seekTo = -1;
            return this;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Freq()
        {
            return tf;
        }

        public override int NextDoc()
        {
            return Advance(docID + 1);
        }

        private int ReadDoc()
        {
            bool first = true;
            @in.Seek(nextDocStart);
            long posStart = 0;
            while (true)
            {
                long lineStart = @in.GetFilePointer();
                SimpleTextUtil.ReadLine(@in, scratch);
                // System.out.println("NEXT DOC: " + scratch.utf8ToString());
                if (StringHelper.StartsWith(scratch.Get(), DOC))
                {
                    if (!first)
                    {
                        nextDocStart = lineStart;
                        @in.Seek(posStart);
                        return docID;
                    }

                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), DOC.length, scratch.Length() - DOC.length);
                    docID = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                    tf = 0;
                    first = false;
                }
                else if (StringHelper.StartsWith(scratch.Get(), FREQ))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), FREQ.length, scratch.Length() - FREQ.length);
                    tf = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                    posStart = @in.GetFilePointer();
                }
                else if (StringHelper.StartsWith(scratch.Get(), POS))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), START_OFFSET))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), END_OFFSET))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), PAYLOAD))
                {
                }
                else
                {
                    if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SKIP_LIST) || StringHelper.StartsWith(scratch.Get(), TERM) || StringHelper.StartsWith(scratch.Get(), FIELD) || StringHelper.StartsWith(scratch.Get(), END)))
                        throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SimpleTextSkipWriter.SKIP_LIST)||StringHelper.StartsWith(scratch.Get(),TERM)||StringHelper.StartsWith(scratch.Get(),FIELD)||StringHelper.StartsWith(scratch.Get(),END)");
                    if (!first)
                    {
                        nextDocStart = lineStart;
                        @in.Seek(posStart);
                        return docID;
                    }

                    return docID = NO_MORE_DOCS;
                }
            }
        }

        private int AdvanceTarget(int target)
        {
            if (seekTo > 0)
            {
                nextDocStart = seekTo;
                seekTo = -1;
            }

            if (Asserts.Enabled && !(DocID() < target))
                throw new InvalidOperationException("DocID()<target");
            int doc;
            do
            {
                doc = ReadDoc();
            }
            while (doc < target);
            return doc;
        }

        public override int Advance(int target)
        {
            AdvanceShallow(target);
            return AdvanceTarget(target);
        }

        public override int NextPosition()
        {
            if (readPositions)
            {
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), POS)))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes(), POS.length, scratch.Length() - POS.length);
                pos = ArrayUtil.ParseInt(scratchUTF16_2.Chars(), 0, scratchUTF16_2.Length());
            }
            else
            {
                pos = -1;
            }

            if (readOffsets)
            {
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), START_OFFSET)))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes(), START_OFFSET.length, scratch.Length() - START_OFFSET.length);
                startOffset = ArrayUtil.ParseInt(scratchUTF16_2.Chars(), 0, scratchUTF16_2.Length());
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), END_OFFSET)))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.Grow(scratch.Length() - END_OFFSET.length);
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes(), END_OFFSET.length, scratch.Length() - END_OFFSET.length);
                endOffset = ArrayUtil.ParseInt(scratchUTF16_2.Chars(), 0, scratchUTF16_2.Length());
            }

            long fp = @in.GetFilePointer();
            SimpleTextUtil.ReadLine(@in, scratch);
            if (StringHelper.StartsWith(scratch.Get(), PAYLOAD))
            {
                int len = scratch.Length() - PAYLOAD.length;
                scratch2.GrowNoCopy(len);
                Array.Copy(scratch.Bytes(), PAYLOAD.length, scratch2.Bytes(), 0, len);
                scratch2.SetLength(len);
                payload = scratch2.Get();
            }
            else
            {
                payload = null;
                @in.Seek(fp);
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

        public override BytesRef GetPayload()
        {
            return payload;
        }

        public override long Cost()
        {
            return cost;
        }

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                skipReader.SkipTo(target);
                if (skipReader.GetNextSkipDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    seekTo = skipReader.GetNextSkipDocFP();
                }
            }

            nextSkipDoc = skipReader.GetNextSkipDoc();
            if (Asserts.Enabled && !(nextSkipDoc >= target))
                throw new InvalidOperationException("nextSkipDoc>=target");
        }

        public override Impacts GetImpacts()
        {
            AdvanceShallow(docID);
            return skipReader.GetImpacts();
        }
        private readonly SimpleTextFieldsReader pclass;
    }

    private class SimpleTextTerms : Terms
    {
        private readonly long termsStart;
        private readonly FieldInfo fieldInfo;
        private readonly int maxDoc;
        private long sumTotalTermFreq;
        private long sumDocFreq;
        private int docCount;
        private FST<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> fst;
        private int termCount;
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        public SimpleTextTerms(SimpleTextFieldsReader pclass, string field, long termsStart, int maxDoc)
        {
            this.pclass = pclass;
            this.maxDoc = maxDoc;
            this.termsStart = termsStart;
            fieldInfo = this.pclass.fieldInfos.FieldInfo(field);
            LoadTerms();
        }

        private void LoadTerms()
        {
            PositiveIntOutputs posIntOutputs = PositiveIntOutputs.GetSingleton();
            FSTCompiler<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> fstCompiler;
            PairOutputs<Int64, Int64> outputsOuter = new PairOutputs<Int64, Int64>(posIntOutputs, posIntOutputs);
            PairOutputs<Int64, Int64> outputsInner = new PairOutputs<Int64, Int64>(posIntOutputs, posIntOutputs);
            PairOutputs<LongPair, LongPair> outputs = new PairOutputs<LongPair, LongPair>(outputsOuter, outputsInner); 
            fstCompiler = new FSTCompiler.Builder<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>(FST.INPUT_TYPE.BYTE1, outputs).Build();
            IndexInput @in = this.pclass.@in.Clone();
            @in.Seek(termsStart);
            BytesRefBuilder lastTerm = new BytesRefBuilder();
            long lastDocsStart = -1;
            int docFreq = 0;
            long totalTermFreq = 0;
            long skipPointer = 0;
            FixedBitSet visitedDocs = new FixedBitSet(maxDoc);
            IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
            while (true)
            {
                SimpleTextUtil.ReadLine(@in, scratch);
                if (scratch.Get().Equals(END) || StringHelper.StartsWith(scratch.Get(), FIELD))
                {
                    if (lastDocsStart != -1)
                    {
                        LongPair pair1 = outputsOuter.NewPair(lastDocsStart, skipPointer);
                        LongPair pair2 = outputsInner.NewPair((long)(docFreq), totalTermFreq);
                        var val = outputs.NewPair(pair1, pair2);
                        fstCompiler.Add(Util.Fst.Util.ToIntsRef(lastTerm.Get(), scratchIntsRef), val);
                        sumTotalTermFreq += totalTermFreq;
                    }

                    break;
                }
                else if (StringHelper.StartsWith(scratch.Get(), DOC))
                {
                    docFreq++;
                    sumDocFreq++;
                    totalTermFreq++;
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), DOC.length, scratch.Length() - DOC.length);
                    int docID = ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
                    visitedDocs.Set(docID);
                }
                else if (StringHelper.StartsWith(scratch.Get(), FREQ))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), FREQ.length, scratch.Length() - FREQ.length);
                    totalTermFreq += ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length()) - 1;
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SKIP_LIST))
                {
                    skipPointer = @in.GetFilePointer();
                }
                else if (StringHelper.StartsWith(scratch.Get(), TERM))
                {
                    if (lastDocsStart != -1)
                    {
                        fstCompiler.Add(Util.Fst.Util.ToIntsRef(lastTerm.Get(), scratchIntsRef), outputs.NewPair(outputsOuter.NewPair(lastDocsStart, skipPointer), outputsInner.NewPair((long)(docFreq), totalTermFreq)));
                    }

                    lastDocsStart = @in.GetFilePointer();
                    int len = scratch.Length() - TERM.length;
                    lastTerm.GrowNoCopy(len);
                    Array.Copy(scratch.Bytes(), TERM.length, lastTerm.Bytes(), 0, len);
                    lastTerm.SetLength(len);
                    docFreq = 0;
                    sumTotalTermFreq += totalTermFreq;
                    totalTermFreq = 0;
                    termCount++;
                    skipPointer = 0;
                }
            }

            docCount = visitedDocs.Cardinality();
            fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(terms=" + termCount + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            if (fst != null)
            {
                return new SimpleTextTermsEnum(pclass, fst, fieldInfo.GetIndexOptions());
            }
            else
            {
                return TermsEnum.EMPTY;
            }
        }

        public override long Size()
        {
            return (long)(termCount);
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
            return fieldInfo.HasPayloads();
        }

        private readonly SimpleTextFieldsReader pclass;
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
    }

    private readonly Dictionary<string, SimpleTextTerms> termsCache = new Dictionary<string, SimpleTextTerms>();
    public override Terms Terms(string field)
    {
        lock (this)
        {
            SimpleTextTerms? terms = termsCache.GetValueOrDefault(field);
            if (terms == null)
            {
                long? fp = fields.TryGetValue(field, out long start) ? start : null;
                if (fp == null)
                {
                    return null;
                }
                else
                {
                    try
                    {
                        // TODO: rework SimpleTextTerms to avoid IO during construction
                        terms = new SimpleTextTerms(this, field, fp.Value, maxDoc);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new System.IO.IOException(e.Message, e);
                    }

                    termsCache.Put(field, terms);
                }
            }

            return terms;
        }
    }

    public override int Size()
    {
        return -1;
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ")";
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
    }
}