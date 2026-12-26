using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Search.Suggest.Documents.CompletionPostingsFormat;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Weighted FSTs for any indexed <see cref="SuggestField"/> is built on <see cref="Write(Fields, NormsProducer)"/>. A weighted FST maps the analyzed forms of a field to its surface
/// form and document id. FSTs are stored in the CompletionDictionary (.lkp).
/// </para>
/// <para>
/// The file offsets of a field's FST are stored in the CompletionIndex (.cmp) along with the
/// field's internal number <see cref="FieldInfo.Number"/> on <see cref="Dispose()"/>.
/// </para>
/// </summary>
internal sealed class CompletionFieldsConsumer : FieldsConsumer
{
    private readonly string delegatePostingsFormatName;
    private readonly Dictionary<string, CompletionMetaData> seenFields = new Dictionary<string, CompletionMetaData>();
    private readonly SegmentWriteState state;
    private IndexOutput dictOut;
    private FieldsConsumer delegateFieldsConsumer;
    private readonly string codecName;

    internal CompletionFieldsConsumer(string codecName, PostingsFormat delegatePostingsFormat, SegmentWriteState state)
    {
        this.codecName = codecName;
        this.delegatePostingsFormatName = delegatePostingsFormat.Name;
        this.state = state;
        string dictFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, DictExtension);
        try
        {
            this.delegateFieldsConsumer = delegatePostingsFormat.GetFieldsConsumer(state);
            dictOut = state.Directory.CreateOutput(dictFile, state.Context);
            CodecUtil.WriteIndexHeader(dictOut, codecName, CompletionVersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, dictOut, delegateFieldsConsumer);
            throw;
        }
    }

    public override void Write(Fields fields, NormsProducer norms)
    {
        delegateFieldsConsumer.Write(fields, norms);

        foreach (string field in fields)
        {
            CompletionTermWriter termWriter = new CompletionTermWriter();
            Terms terms = fields.GetTerms(field);
            if (terms == null)
            {
                // this can happen from ghost fields, where the incoming Fields iterator claims a field
                // exists but it does not
                continue;
            }

            TermsEnum termsEnum = terms.GetIterator();

            // write terms
            BytesRef term;
            while ((term = termsEnum.Next()) != null)
            {
                termWriter.Write(term, termsEnum);
            }

            // store lookup, if needed
            long filePointer = dictOut.FilePointer;
            if (termWriter.Finish(dictOut))
            {
                seenFields.Put(field, new CompletionMetaData(filePointer, termWriter.minWeight, termWriter.maxWeight, termWriter.type));
            }
        }
    }

    private bool closed = false;

    public override void Dispose()
    {
        if (closed)
        {
            return;
        }

        closed = true;
        string indexFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, IndexExtension);
        try
        {
            using (IndexOutput indexOut = state.Directory.CreateOutput(indexFile, state.Context))
            {
                delegateFieldsConsumer.Dispose();
                CodecUtil.WriteIndexHeader(indexOut, codecName, CompletionVersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                /*
                * we write the delegate postings format name so we can load it
                * without getting an instance in the ctor
                */
                indexOut.WriteString(delegatePostingsFormatName);
                // write # of seen fields
                indexOut.WriteVInt(seenFields.Count);
                // write field numbers and dictOut offsets
                foreach (KeyValuePair<string, CompletionMetaData> seenField in seenFields.GetEntrySet())
                {
                    FieldInfo fieldInfo = state.FieldInfos.GetFieldInfo(seenField.Key);
                    indexOut.WriteVInt(fieldInfo.Number);
                    CompletionMetaData metaData = seenField.Value;
                    indexOut.WriteVLong(metaData.FilePointer);
                    indexOut.WriteVLong(metaData.MinWeight);
                    indexOut.WriteVLong(metaData.MaxWeight);
                    indexOut.WriteByte(metaData.Type);
                }

                CodecUtil.WriteFooter(indexOut);
                CodecUtil.WriteFooter(dictOut);
                IOUtils.Dispose(dictOut);
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, dictOut, delegateFieldsConsumer);
            throw;
        }
    }

    private record CompletionMetaData(long FilePointer, long MinWeight, long MaxWeight, byte Type)
    {
    }

    // builds an FST based on the terms written
    private class CompletionTermWriter
    {
        private PostingsEnum postingsEnum = null;
        private int docCount = 0;
        internal long maxWeight = 0;
        internal long minWeight = long.MaxValue;
        internal byte type;
        private bool first;

        private readonly BytesRefBuilder scratch = new BytesRefBuilder();
        private readonly NRTSuggesterBuilder builder;

        public CompletionTermWriter()
        {
            builder = new NRTSuggesterBuilder();
            first = true;
        }

        /// <summary>
        /// Stores the built FST in <c>output</c> Returns true if there was anything stored, false
        /// otherwise
        /// </summary>
        public virtual bool Finish(IndexOutput output)
        {
            bool stored = builder.Store(output);
            if (Asserts.Enabled && !(stored || docCount == 0))
                throw new InvalidOperationException("the FST is null but docCount is != 0 actual value: [" + docCount + "]");
            if (docCount == 0)
            {
                minWeight = 0;
            }

            return stored;
        }

        /// <summary>
        /// Writes all postings (surface form, weight, document id) for <c>term</c>
        /// </summary>
        public virtual void Write(BytesRef term, TermsEnum termsEnum)
        {
            postingsEnum = termsEnum.GetPostings(postingsEnum, PostingsEnum.Payloads);
            builder.StartTerm(term);
            int docFreq = 0;
            while (postingsEnum.NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                int docID = postingsEnum.DocID;
                for (int i = 0; i < postingsEnum.Freq; i++)
                {
                    postingsEnum.NextPosition();
                    if (Asserts.Enabled && !(postingsEnum.GetPayload() != null))
                        throw new InvalidOperationException("postingsEnum.GetPayload()!=null");
                    BytesRef payload = postingsEnum.GetPayload();
                    ByteArrayDataInput input = new ByteArrayDataInput(payload.Bytes, payload.Offset, payload.Length);
                    int len = input.ReadVInt();
                    scratch.GrowNoCopy(len);
                    scratch.Length = len;
                    input.ReadBytes(scratch.Bytes, 0, scratch.Length);
                    long weight = input.ReadVInt() - 1;
                    maxWeight = Math.Max(maxWeight, weight);
                    minWeight = Math.Min(minWeight, weight);
                    byte type = input.ReadByte();
                    if (first)
                    {
                        this.type = type;
                        first = false;
                    }
                    else if (this.type != type)
                    {
                        throw new ArgumentException("single field name has mixed types");
                    }

                    builder.AddEntry(docID, scratch.Get(), weight);
                }

                docFreq++;
                docCount = Math.Max(docCount, docFreq + 1);
            }

            builder.FinishTerm();
        }
    }
}
