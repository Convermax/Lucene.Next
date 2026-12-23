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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
internal class SimpleTextFieldsWriter : FieldsConsumer
{
    private Lucene.Store.IndexOutput @out;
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
    internal static readonly BytesRef END = new BytesRef("END");
    internal static readonly BytesRef FIELD = new BytesRef("field ");
    internal static readonly BytesRef TERM = new BytesRef("  term ");
    internal static readonly BytesRef DOC = new BytesRef("    doc ");
    internal static readonly BytesRef FREQ = new BytesRef("      freq ");
    internal static readonly BytesRef POS = new BytesRef("      pos ");
    internal static readonly BytesRef START_OFFSET = new BytesRef("      startOffset ");
    internal static readonly BytesRef END_OFFSET = new BytesRef("      endOffset ");
    internal static readonly BytesRef PAYLOAD = new BytesRef("        payload ");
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
                flags = PostingsEnum.POSITIONS;
                if (hasPayloads)
                {
                    flags = flags | PostingsEnum.PAYLOADS;
                }

                if (hasOffsets)
                {
                    flags = flags | PostingsEnum.OFFSETS;
                }
            }
            else
            {
                if (hasFreqs)
                {
                    flags = flags | PostingsEnum.FREQS;
                }
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
                    if (doc == PostingsEnum.NO_MORE_DOCS)
                    {
                        break;
                    }

                    if (!wroteTerm)
                    {
                        if (!wroteField)
                        {
                            // we lazily do this, in case the field had
                            // no terms
                            Write(FIELD);
                            Write(field);
                            Newline();
                            wroteField = true;
                        }

                        // we lazily do this, in case the term had
                        // zero docs
                        Write(TERM);
                        Write(term);
                        Newline();
                        wroteTerm = true;
                    }

                    if (lastDocFilePointer == -1)
                    {
                        lastDocFilePointer = @out.GetFilePointer();
                    }

                    Write(DOC);
                    Write(Convert.ToString(doc, CultureInfo.InvariantCulture));
                    Newline();
                    if (hasFreqs)
                    {
                        int freq = postingsEnum.Freq();
                        Write(FREQ);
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
                                Write(POS);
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
                                    Write(START_OFFSET);
                                    Write(Convert.ToString(startOffset, CultureInfo.InvariantCulture));
                                    Newline();
                                    Write(END_OFFSET);
                                    Write(Convert.ToString(endOffset, CultureInfo.InvariantCulture));
                                    Newline();
                                }

                                BytesRef payload = postingsEnum.GetPayload();
                                if (payload != null && payload.length > 0)
                                {
                                    if (Asserts.Enabled && !(payload.length != 0))
                                        throw new InvalidOperationException("payload.length!=0");
                                    Write(PAYLOAD);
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
                    if (docCount != 0 && docCount % SimpleTextSkipWriter.BLOCK_SIZE == 0)
                    {
                        skipWriter.BufferSkip(doc, lastDocFilePointer, docCount, competitiveImpactAccumulator);
                        competitiveImpactAccumulator.Clear();
                        lastDocFilePointer = -1;
                    }
                }

                if (docCount >= SimpleTextSkipWriter.BLOCK_SIZE)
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
                Write(END);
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