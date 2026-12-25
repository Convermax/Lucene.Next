using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextFieldsWriter : FieldsConsumer
{
    private IndexOutput @out;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    private readonly SegmentWriteState writeState;
    internal readonly string segment;
    /// <summary>
    /// for write skip data.
    /// </summary>
    private int docCount = 0;
    private readonly SimpleTextSkipWriter skipWriter;
    private readonly CompetitiveImpactAccumulator competitiveImpactAccumulator = new CompetitiveImpactAccumulator();
    private long lastDocFilePointer = -1;
    internal static readonly BytesRef End = new BytesRef("END");
    internal static readonly BytesRef field = new BytesRef("field ");
    internal static readonly BytesRef term = new BytesRef("  term ");
    internal static readonly BytesRef Doc = new BytesRef("    doc ");
    internal static readonly BytesRef Freq = new BytesRef("      freq ");
    internal static readonly BytesRef Pos = new BytesRef("      pos ");
    internal static readonly BytesRef StartOffset = new BytesRef("      startOffset ");
    internal static readonly BytesRef EndOffset = new BytesRef("      endOffset ");
    internal static readonly BytesRef Payload = new BytesRef("        payload ");
    public SimpleTextFieldsWriter(SegmentWriteState writeState)
    {
        string fileName = SimpleTextPostingsFormat.GetPostingsFileName(writeState.segmentInfo.name, writeState.segmentSuffix);
        segment = writeState.segmentInfo.name;
        @out = writeState.directory.CreateOutput(fileName, writeState.context);
        this.writeState = writeState;
        this.skipWriter = new SimpleTextSkipWriter(writeState);
    }

    public override void Write(Fields fields, NormsProducer norms)
    {
        Write(writeState.fieldInfos, fields, norms);
    }

    public virtual void Write(FieldInfos fieldInfos, Fields fields, NormsProducer normsProducer)
    {
        // for each field
        foreach (string field in fields)
        {
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                // Annoyingly, this can happen!
                continue;
            }

            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            bool wroteField = false;
            bool hasPositions = terms.HasPositions();
            bool hasFreqs = terms.HasFreqs();
            bool hasPayloads = fieldInfo.HasPayloads();
            bool hasOffsets = terms.HasOffsets();
            bool fieldHasNorms = fieldInfo.HasNorms();
            NumericDocValues norms = null;
            if (fieldHasNorms && normsProducer != null)
            {
                norms = normsProducer.GetNorms(fieldInfo);
            }

            int flags = 0;
            if (hasPositions)
            {
                flags = PostingsEnum.Positions;
                if (hasPayloads)
                {
                    flags = flags | PostingsEnum.Payloads;
                }

                if (hasOffsets)
                {
                    flags = flags | PostingsEnum.Offsets;
                }
            }
            else
            {
                if (hasFreqs)
                {
                    flags = flags | PostingsEnum.Freqs;
                }
            }

            TermsEnum termsEnum = terms.GetEnumerator();
            PostingsEnum postingsEnum = null;
            // for each term in field
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                docCount = 0;
                skipWriter.ResetSkip();
                competitiveImpactAccumulator.Clear();
                lastDocFilePointer = -1;
                postingsEnum = termsEnum.Postings(postingsEnum, flags);
                if (Asserts.Enabled && !(postingsEnum != null))
                    throw new InvalidOperationException("termsEnum=" + termsEnum + " hasPos=" + hasPositions + " flags=" + flags);
                bool wroteTerm = false;
                // for each doc in field+term
                while (true)
                {
                    int doc = postingsEnum.NextDoc();
                    if (doc == PostingsEnum.NoMoreDocs)
                    {
                        break;
                    }

                    if (!wroteTerm)
                    {
                        if (!wroteField)
                        {
                            // we lazily do this, in case the field had
                            // no terms
                            Write(SimpleTextFieldsWriter.field);
                            Write(field);
                            Newline();
                            wroteField = true;
                        }

                        // we lazily do this, in case the term had
                        // zero docs
                        Write(SimpleTextFieldsWriter.term);
                        Write(term);
                        Newline();
                        wroteTerm = true;
                    }

                    if (lastDocFilePointer == -1)
                    {
                        lastDocFilePointer = @out.GetFilePointer();
                    }

                    Write(Doc);
                    Write(Convert.ToString(doc, CultureInfo.InvariantCulture));
                    Newline();
                    if (hasFreqs)
                    {
                        int freq = postingsEnum.Freq();
                        Write(Freq);
                        Write(Convert.ToString(freq, CultureInfo.InvariantCulture));
                        Newline();
                        if (hasPositions)
                        {
                            // for assert:
                            int lastStartOffset = 0;
                            // for each pos in field+term+doc
                            for (int i = 0; i < freq; i++)
                            {
                                int position = postingsEnum.NextPosition();
                                Write(Pos);
                                Write(Convert.ToString(position, CultureInfo.InvariantCulture));
                                Newline();
                                if (hasOffsets)
                                {
                                    int startOffset = postingsEnum.StartOffset();
                                    int endOffset = postingsEnum.EndOffset();
                                    if (Asserts.Enabled && !(endOffset >= startOffset))
                                        throw new InvalidOperationException("endOffset>=startOffset");
                                    if (Asserts.Enabled && !(startOffset >= lastStartOffset))
                                        throw new InvalidOperationException("startOffset=" + startOffset + " lastStartOffset=" + lastStartOffset);
                                    lastStartOffset = startOffset;
                                    Write(StartOffset);
                                    Write(Convert.ToString(startOffset, CultureInfo.InvariantCulture));
                                    Newline();
                                    Write(EndOffset);
                                    Write(Convert.ToString(endOffset, CultureInfo.InvariantCulture));
                                    Newline();
                                }

                                BytesRef payload = postingsEnum.GetPayload();
                                if (payload != null && payload.length > 0)
                                {
                                    if (Asserts.Enabled && !(payload.length != 0))
                                        throw new InvalidOperationException("payload.length!=0");
                                    Write(Payload);
                                    Write(payload);
                                    Newline();
                                }
                            }
                        }

                        competitiveImpactAccumulator.Add(freq, GetNorm(doc, norms));
                    }
                    else
                    {
                        competitiveImpactAccumulator.Add(1, GetNorm(doc, norms));
                    }

                    docCount++;
                    if (docCount != 0 && docCount % SimpleTextSkipWriter.BlockSize == 0)
                    {
                        skipWriter.BufferSkip(doc, lastDocFilePointer, docCount, competitiveImpactAccumulator);
                        competitiveImpactAccumulator.Clear();
                        lastDocFilePointer = -1;
                    }
                }

                if (docCount >= SimpleTextSkipWriter.BlockSize)
                {
                    skipWriter.WriteSkip(@out);
                }
            }
        }
    }

    private void Write(string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void Write(BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline()
    {
        SimpleTextUtil.WriteNewline(@out);
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                Write(End);
                Newline();
                SimpleTextUtil.WriteChecksum(@out, scratch);
            }
            finally
            {
                @out.Dispose();
                @out = null;
            }
        }
    }

    private long GetNorm(int doc, NumericDocValues norms)
    {
        if (norms == null)
        {
            return 1L;
        }

        bool found = norms.AdvanceExact(doc);
        if (found == false)
        {
            return 1L;
        }

        return norms.LongValue();
    }
}
