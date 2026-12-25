using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Codecs.SimpleText.SimpleTextFieldsWriter;
using LongPair = Lucene.Util.Fst.PairOutputs<Lucene.Support.Long, Lucene.Support.Long>.Pair<Lucene.Support.Long, Lucene.Support.Long>;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextFieldsReader : FieldsProducer
{
    private readonly TreeMap<string, long> fields;
    private readonly IndexInput @in;
    private readonly FieldInfos fieldInfos;
    private readonly int maxDoc;
    public SimpleTextFieldsReader(SegmentReadState state)
    {
        this.maxDoc = state.SegmentInfo.MaxDoc;
        fieldInfos = state.FieldInfos;
        @in = state.Directory.OpenInput(SimpleTextPostingsFormat.GetPostingsFileName(state.SegmentInfo.Name, state.SegmentSuffix), state.Context);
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
        ChecksumIndexInput input = new BufferedChecksumIndexInput(@in);
        BytesRefBuilder scratch = new BytesRefBuilder();
        TreeMap<string, long> fields = new TreeMap<string, long>(StringComparer.Ordinal);
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (scratch.Get().Equals(End))
            {
                SimpleTextUtil.CheckFooter(input);
                return fields;
            }
            else if (StringHelper.StartsWith(scratch.Get(), field))
            {
                string fieldName = Encoding.UTF8.GetString(scratch.Bytes, field.Length, scratch.Length - field.Length);
                fields.Put(fieldName, input.FilePointer);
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
        private readonly bool ended = false;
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
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.Output;
                LongPair pair1 = pair.Output1;
                LongPair pair2 = pair.Output2;
                docsStart = pair1.Output1;
                skipPointer = pair1.Output2;
                docFreq = pair2.Output1.IntValue;
                totalTermFreq = pair2.Output2;
                return true;
            }
            else
            {
                return false;
            }
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            // System.out.println("seek to text=" + text.utf8ToString());
            BytesRefFSTEnum<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>.InputOutput<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> result = fstEnum.SeekCeil(text);
            if (result == null)
            {
                // System.out.println("  end");
                return SeekStatus.End;
            }
            else
            {
                // System.out.println("  got text=" + term.utf8ToString());
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.Output;
                LongPair pair1 = pair.Output1;
                LongPair pair2 = pair.Output2;
                docsStart = pair1.Output1;
                skipPointer = pair1.Output2;
                docFreq = pair2.Output1.IntValue;
                totalTermFreq = pair2.Output2;
                if (result.Input.Equals(text))
                {
                    // System.out.println("  match docsStart=" + docsStart);
                    return SeekStatus.Found;
                }
                else
                {
                    // System.out.println("  not match docsStart=" + docsStart);
                    return SeekStatus.NotFound;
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
                PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair> pair = result.Output;
                LongPair pair1 = pair.Output1;
                LongPair pair2 = pair.Output2;
                docsStart = pair1.Output1;
                skipPointer = pair1.Output2;
                docFreq = pair2.Output1.IntValue;
                totalTermFreq = pair2.Output2;
                return result.Input;
            }
            else
            {
                return null;
            }
        }

        public override BytesRef Term => fstEnum.Current.Input;

        public override long Ord
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override int DocFreq => docFreq;

        public override long TotalTermFreq => indexOptions == IndexOptions.Docs ? docFreq : totalTermFreq;

        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            bool hasPositions = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
            if (hasPositions && PostingsEnum.FeatureRequested(flags, PostingsEnum.Positions))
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

            return docsEnum.Reset(docsStart, indexOptions == IndexOptions.Docs, docFreq, skipPointer);
        }

        public override ImpactsEnum GetImpacts(int flags)
        {
            if (docFreq <= SimpleTextSkipWriter.BlockSize)
            {
                // no skip data
                return new SlowImpactsEnum(GetPostings(null, flags));
            }

            return (ImpactsEnum)GetPostings(null, flags);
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

        public override int DocID => docID;

        public override int Freq => tf;

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset => -1;

        public override int EndOffset => -1;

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
            if (docID == NoMoreDocs)
            {
                return docID;
            }

            bool first = true;
            int termFreq = 0;
            while (true)
            {
                long lineStart = @in.FilePointer;
                SimpleTextUtil.ReadLine(@in, scratch);
                if (StringHelper.StartsWith(scratch.Get(), Doc))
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

                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, Doc.Length, scratch.Length - Doc.Length);
                    docID = ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
                    termFreq = 0;
                    first = false;
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.Freq))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, SimpleTextFieldsWriter.Freq.Length, scratch.Length - SimpleTextFieldsWriter.Freq.Length);
                    termFreq = ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
                }
                else if (StringHelper.StartsWith(scratch.Get(), Pos))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.StartOffset))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.EndOffset))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), Payload))
                {
                }
                else
                {
                    if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SkipList) || StringHelper.StartsWith(scratch.Get(), term) || StringHelper.StartsWith(scratch.Get(), field) || StringHelper.StartsWith(scratch.Get(), End)))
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

                    return docID = NoMoreDocs;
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

            if (Asserts.Enabled && !(DocID < target))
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

        public override long Cost => cost;

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                skipReader.SkipTo(target);
                if (skipReader.NextSkipDoc != DocIdSetIterator.NoMoreDocs)
                {
                    seekTo = skipReader.NextSkipDocFP;
                }

                nextSkipDoc = skipReader.NextSkipDoc;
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
            readPositions = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
            readOffsets = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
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

        public override int DocID => docID;

        public override int Freq => tf;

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
                long lineStart = @in.FilePointer;
                SimpleTextUtil.ReadLine(@in, scratch);
                // System.out.println("NEXT DOC: " + scratch.utf8ToString());
                if (StringHelper.StartsWith(scratch.Get(), Doc))
                {
                    if (!first)
                    {
                        nextDocStart = lineStart;
                        @in.Seek(posStart);
                        return docID;
                    }

                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, Doc.Length, scratch.Length - Doc.Length);
                    docID = ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
                    tf = 0;
                    first = false;
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.Freq))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, SimpleTextFieldsWriter.Freq.Length, scratch.Length - SimpleTextFieldsWriter.Freq.Length);
                    tf = ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
                    posStart = @in.FilePointer;
                }
                else if (StringHelper.StartsWith(scratch.Get(), Pos))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.StartOffset))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.EndOffset))
                {
                }
                else if (StringHelper.StartsWith(scratch.Get(), Payload))
                {
                }
                else
                {
                    if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SkipList) || StringHelper.StartsWith(scratch.Get(), term) || StringHelper.StartsWith(scratch.Get(), field) || StringHelper.StartsWith(scratch.Get(), End)))
                        throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SimpleTextSkipWriter.SKIP_LIST)||StringHelper.StartsWith(scratch.Get(),TERM)||StringHelper.StartsWith(scratch.Get(),FIELD)||StringHelper.StartsWith(scratch.Get(),END)");
                    if (!first)
                    {
                        nextDocStart = lineStart;
                        @in.Seek(posStart);
                        return docID;
                    }

                    return docID = NoMoreDocs;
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

            if (Asserts.Enabled && !(DocID < target))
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
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), Pos))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes, Pos.Length, scratch.Length - Pos.Length);
                pos = ArrayUtil.ParseInt(scratchUTF16_2.Chars, 0, scratchUTF16_2.Length);
            }
            else
            {
                pos = -1;
            }

            if (readOffsets)
            {
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.StartOffset))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes, SimpleTextFieldsWriter.StartOffset.Length, scratch.Length - SimpleTextFieldsWriter.StartOffset.Length);
                startOffset = ArrayUtil.ParseInt(scratchUTF16_2.Chars, 0, scratchUTF16_2.Length);
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SimpleTextFieldsWriter.EndOffset))
                    throw new InvalidOperationException("got line=" + scratch.Get().Utf8ToString());
                scratchUTF16_2.Grow(scratch.Length - SimpleTextFieldsWriter.EndOffset.Length);
                scratchUTF16_2.CopyUTF8Bytes(scratch.Bytes, SimpleTextFieldsWriter.EndOffset.Length, scratch.Length - SimpleTextFieldsWriter.EndOffset.Length);
                endOffset = ArrayUtil.ParseInt(scratchUTF16_2.Chars, 0, scratchUTF16_2.Length);
            }

            long fp = @in.FilePointer;
            SimpleTextUtil.ReadLine(@in, scratch);
            if (StringHelper.StartsWith(scratch.Get(), Payload))
            {
                int len = scratch.Length - Payload.Length;
                scratch2.GrowNoCopy(len);
                Array.Copy(scratch.Bytes, Payload.Length, scratch2.Bytes, 0, len);
                scratch2.Length = len;
                payload = scratch2.Get();
            }
            else
            {
                payload = null;
                @in.Seek(fp);
            }

            return pos;
        }

        public override int StartOffset => startOffset;

        public override int EndOffset => endOffset;

        public override BytesRef GetPayload()
        {
            return payload;
        }

        public override long Cost => cost;

        public override void AdvanceShallow(int target)
        {
            if (target > nextSkipDoc)
            {
                skipReader.SkipTo(target);
                if (skipReader.NextSkipDoc != DocIdSetIterator.NoMoreDocs)
                {
                    seekTo = skipReader.NextSkipDocFP;
                }
            }

            nextSkipDoc = skipReader.NextSkipDoc;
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
            fieldInfo = this.pclass.fieldInfos.GetFieldInfo(field);
            LoadTerms();
        }

        private void LoadTerms()
        {
            PositiveIntOutputs posIntOutputs = PositiveIntOutputs.Singleton;
            FSTCompiler<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>> fstCompiler;
            PairOutputs<Long, Long> outputsOuter = new PairOutputs<Long, Long>(posIntOutputs, posIntOutputs);
            PairOutputs<Long, Long> outputsInner = new PairOutputs<Long, Long>(posIntOutputs, posIntOutputs);
            PairOutputs<LongPair, LongPair> outputs = new PairOutputs<LongPair, LongPair>(outputsOuter, outputsInner);
            fstCompiler = new FSTCompiler.Builder<PairOutputs<LongPair, LongPair>.Pair<LongPair, LongPair>>(FST.InputType.Byte1, outputs).Build();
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
                if (scratch.Get().Equals(End) || StringHelper.StartsWith(scratch.Get(), field))
                {
                    if (lastDocsStart != -1)
                    {
                        LongPair pair1 = outputsOuter.NewPair(lastDocsStart, skipPointer);
                        LongPair pair2 = outputsInner.NewPair((long)docFreq, totalTermFreq);
                        var val = outputs.NewPair(pair1, pair2);
                        fstCompiler.Add(Util.Fst.Util.ToIntsRef(lastTerm.Get(), scratchIntsRef), val);
                        sumTotalTermFreq += totalTermFreq;
                    }

                    break;
                }
                else if (StringHelper.StartsWith(scratch.Get(), Doc))
                {
                    docFreq++;
                    sumDocFreq++;
                    totalTermFreq++;
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, Doc.Length, scratch.Length - Doc.Length);
                    int docID = ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length);
                    visitedDocs.Set(docID);
                }
                else if (StringHelper.StartsWith(scratch.Get(), Freq))
                {
                    scratchUTF16.CopyUTF8Bytes(scratch.Bytes, Freq.Length, scratch.Length - Freq.Length);
                    totalTermFreq += ArrayUtil.ParseInt(scratchUTF16.Chars, 0, scratchUTF16.Length) - 1;
                }
                else if (StringHelper.StartsWith(scratch.Get(), SimpleTextSkipWriter.SkipList))
                {
                    skipPointer = @in.FilePointer;
                }
                else if (StringHelper.StartsWith(scratch.Get(), term))
                {
                    if (lastDocsStart != -1)
                    {
                        fstCompiler.Add(Util.Fst.Util.ToIntsRef(lastTerm.Get(), scratchIntsRef), outputs.NewPair(outputsOuter.NewPair(lastDocsStart, skipPointer), outputsInner.NewPair((long)docFreq, totalTermFreq)));
                    }

                    lastDocsStart = @in.FilePointer;
                    int len = scratch.Length - term.Length;
                    lastTerm.GrowNoCopy(len);
                    Array.Copy(scratch.Bytes, term.Length, lastTerm.Bytes, 0, len);
                    lastTerm.Length = len;
                    docFreq = 0;
                    sumTotalTermFreq += totalTermFreq;
                    totalTermFreq = 0;
                    termCount++;
                    skipPointer = 0;
                }
            }

            docCount = visitedDocs.Cardinality();
            fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.FSTReader);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(terms=" + termCount + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
        }

        public override TermsEnum GetIterator()
        {
            if (fst != null)
            {
                return new SimpleTextTermsEnum(pclass, fst, fieldInfo.IndexOptions);
            }
            else
            {
                return TermsEnum.Empty;
            }
        }

        public override long Count => (long)termCount;

        public override long SumTotalTermFreq => sumTotalTermFreq;

        public override long SumDocFreq => sumDocFreq;

        public override int DocCount => docCount;

        public override bool HasFreqs => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs);

        public override bool HasOffsets => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);

        public override bool HasPositions => fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);

        public override bool HasPayloads => fieldInfo.HasPayloads;

        private readonly SimpleTextFieldsReader pclass;
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
    }

    private readonly Dictionary<string, SimpleTextTerms> termsCache = new Dictionary<string, SimpleTextTerms>();
    public override Terms GetTerms(string field)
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
                    catch (IOException e)
                    {
                        throw new IOException(e.Message, e);
                    }

                    termsCache.Put(field, terms);
                }
            }

            return terms;
        }
    }

    public override int Count => -1;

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
