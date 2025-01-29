using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Memory;
public class FSTTermsWriter : FieldsConsumer
{
    internal static readonly string TERMS_EXTENSION = "tfp";
    internal static readonly string TERMS_CODEC_NAME = "FSTTerms";
    public static readonly int TERMS_VERSION_START = 2;
    public static readonly int TERMS_VERSION_CURRENT = TERMS_VERSION_START;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    internal Lucene.Store.IndexOutput @out;
    internal readonly int maxDoc;
    internal readonly IList<FieldMetaData> fields = new List<FieldMetaData>();
    public FSTTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter)
    {
        string termsFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_EXTENSION);
        this.postingsWriter = postingsWriter;
        this.fieldInfos = state.fieldInfos;
        this.@out = state.directory.CreateOutput(termsFileName, state.context);
        this.maxDoc = state.segmentInfo.MaxDoc();
        try
        {
            CodecUtil.WriteIndexHeader(@out, TERMS_CODEC_NAME, TERMS_VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            this.postingsWriter.Init(@out, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out);
            throw t;
        }
    }

    private void WriteTrailer(Lucene.Store.IndexOutput @out, long dirStart)
    {
        @out.WriteLong(dirStart);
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

            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            bool hasFreq = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = new TermsWriter(fieldInfo, this);
            long sumTotalTermFreq = 0;
            long sumDocFreq = 0;
            FixedBitSet docsSeen = new FixedBitSet(maxDoc);
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                BlockTermState termState = postingsWriter.WriteTerm(term, termsEnum, docsSeen, norms);
                if (termState != null)
                {
                    termsWriter.FinishTerm(term, termState);
                    sumTotalTermFreq += termState.totalTermFreq;
                    sumDocFreq += termState.docFreq;
                }
            }

            termsWriter.Finish(hasFreq ? sumTotalTermFreq : -1, sumDocFreq, docsSeen.Cardinality());
        }
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                using (Lucene.Store.IndexOutput _ = @out)
                using (postingsWriter)
                {
                    // write field summary
                    long dirStart = @out.GetFilePointer();
                    @out.WriteVInt(fields.Count);
                    foreach (FieldMetaData field in fields)
                    {
                        @out.WriteVInt(field.fieldInfo.number);
                        @out.WriteVLong(field.numTerms);
                        if (field.fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                        {
                            @out.WriteVLong(field.sumTotalTermFreq);
                        }

                        @out.WriteVLong(field.sumDocFreq);
                        @out.WriteVInt(field.docCount);
                        field.dict.Save(@out, @out);
                    }

                    WriteTrailer(@out, dirStart);
                    CodecUtil.WriteFooter(@out);
                }
            }
            finally
            {
                @out = null;
            }
        }
    }

    internal class FieldMetaData
    {
        public readonly FieldInfo fieldInfo;
        public readonly long numTerms;
        public readonly long sumTotalTermFreq;
        public readonly long sumDocFreq;
        public readonly int docCount;
        public readonly FST<FSTTermOutputs.TermData> dict;
        public FieldMetaData(FieldInfo fieldInfo, long numTerms, long sumTotalTermFreq, long sumDocFreq, int docCount, FST<FSTTermOutputs.TermData> fst)
        {
            this.fieldInfo = fieldInfo;
            this.numTerms = numTerms;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.sumDocFreq = sumDocFreq;
            this.docCount = docCount;
            this.dict = fst;
        }
    }

    internal sealed class TermsWriter
    {
        private readonly FSTCompiler<FSTTermOutputs.TermData> fstCompiler;
        private readonly FSTTermOutputs outputs;
        private readonly FieldInfo fieldInfo;
        private long numTerms;
        private readonly IntsRefBuilder scratchTerm = new IntsRefBuilder();
        private readonly ByteBuffersDataOutput metaWriter = ByteBuffersDataOutput.NewResettableInstance();
        internal TermsWriter(FieldInfo fieldInfo, FSTTermsWriter pclass)
        {
            this.pclass = pclass;
            this.numTerms = 0;
            this.fieldInfo = fieldInfo;
            this.pclass.postingsWriter.SetField(fieldInfo);
            this.outputs = new FSTTermOutputs(fieldInfo);
            this.fstCompiler = new FSTCompiler<FSTTermOutputs.TermData>.Builder<FSTTermOutputs.TermData>(FST<FSTTermOutputs.TermData>.INPUT_TYPE.BYTE1, outputs).Build();
        }

        public void FinishTerm(BytesRef text, BlockTermState state)
        {
            // write term meta data into fst
            FSTTermOutputs.TermData meta = new FSTTermOutputs.TermData();
            meta.bytes = null;
            meta.docFreq = state.docFreq;
            meta.totalTermFreq = state.totalTermFreq;
            this.pclass.postingsWriter.EncodeTerm(metaWriter, fieldInfo, state, true);
            if (metaWriter.Size() > 0)
            {
                meta.bytes = metaWriter.ToArrayCopy();
                metaWriter.Reset();
            }

            fstCompiler.Add(Util.Fst.Util.ToIntsRef(text, scratchTerm), meta);
            numTerms++;
        }

        public void Finish(long sumTotalTermFreq, long sumDocFreq, int docCount)
        {
            // save FST dict
            if (numTerms > 0)
            {
                FST<FSTTermOutputs.TermData> fst = FST<FSTTermOutputs.TermData>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                this.pclass.fields.Add(new FieldMetaData(fieldInfo, numTerms, sumTotalTermFreq, sumDocFreq, docCount, fst));
            }
        }
        private readonly FSTTermsWriter pclass;
    }
}
