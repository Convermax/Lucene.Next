using static Org.Apache.Lucene.Codecs.Uniformsplit.UniformSplitPostingsFormat;
using Org.Apache.Lucene.Codecs;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class UniformSplitTermsWriter : FieldsConsumer
{
    /// <summary>
    /// Default value for the target block size (number of terms per block).
    /// </summary>
    public static readonly int DEFAULT_TARGET_NUM_BLOCK_LINES = 32;
    /// <summary>
    /// Default value for the maximum allowed delta variation of the block size (delta of the number of
    /// terms per block). The block size will be [target block size]+-[allowed delta].
    /// </summary>
    public static readonly int DEFAULT_DELTA_NUM_LINES = (int)((DEFAULT_TARGET_NUM_BLOCK_LINES * 0.1));
    /// <summary>
    /// Upper limit of the block size (maximum number of terms per block).
    /// </summary>
    protected static readonly int MAX_NUM_BLOCK_LINES = 1000;
    protected readonly FieldInfos fieldInfos;
    protected readonly PostingsWriterBase postingsWriter;
    protected readonly int maxDoc;
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    protected readonly BlockEncoder blockEncoder;
    protected readonly FieldMetadata.Serializer fieldMetadataWriter;
    protected readonly Org.Apache.Lucene.Store.IndexOutput blockOutput;
    protected readonly Org.Apache.Lucene.Store.IndexOutput dictionaryOutput;
    /// <summary>
    /// </summary>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    public UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, BlockEncoder blockEncoder) : this(postingsWriter, state, DEFAULT_TARGET_NUM_BLOCK_LINES, DEFAULT_DELTA_NUM_LINES, blockEncoder)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    public UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder) : this(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder, FieldMetadata.Serializer.INSTANCE, NAME, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.
    ///     The parameters can be pre-validated with {@link #validateSettings(int, int)}. There is one
    ///     term per block line, with its corresponding details ({@link
    ///     org.apache.lucene.index.TermState}).</param>
    /// <param name = "deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than {@code targetNumBlockLines}. The block
    ///     size will be {@code targetNumBlockLines}+-{@code deltaNumLines}. The block size must always
    ///     be less than or equal to {@link #MAX_NUM_BLOCK_LINES}.</param>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    protected UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, FieldMetadata.Serializer fieldMetadataWriter, string codecName, int versionCurrent, string termsBlocksExtension, string dictionaryExtension)
    {
        ValidateSettings(targetNumBlockLines, deltaNumLines);
        Org.Apache.Lucene.Store.IndexOutput blockOutput = null;
        Org.Apache.Lucene.Store.IndexOutput dictionaryOutput = null;
        bool success = false;
        try
        {
            this.fieldInfos = state.fieldInfos;
            this.postingsWriter = postingsWriter;
            this.maxDoc = state.segmentInfo.MaxDoc();
            this.targetNumBlockLines = targetNumBlockLines;
            this.deltaNumLines = deltaNumLines;
            this.blockEncoder = blockEncoder;
            this.fieldMetadataWriter = fieldMetadataWriter;
            string termsName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, termsBlocksExtension);
            blockOutput = state.directory.CreateOutput(termsName, state.context);
            CodecUtil.WriteIndexHeader(blockOutput, codecName, versionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dictionaryExtension);
            dictionaryOutput = state.directory.CreateOutput(indexName, state.context);
            CodecUtil.WriteIndexHeader(dictionaryOutput, codecName, versionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            postingsWriter.Init(blockOutput, state);
            this.blockOutput = blockOutput;
            this.dictionaryOutput = dictionaryOutput;
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(blockOutput, dictionaryOutput);
            }
        }
    }

    /// <summary>
    /// Validates the {@link #UniformSplitTermsWriter(PostingsWriterBase, SegmentWriteState, int, int,
    /// BlockEncoder) constructor} settings.
    /// </summary>
    /// <param name = "targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.</param>
    /// <param name = "deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than {@code targetNumBlockLines}.
    ///     Additionally, {@code targetNumBlockLines} + {@code deltaNumLines} must be less than or
    ///     equal to {@link #MAX_NUM_BLOCK_LINES}.</param>
    protected static void ValidateSettings(int targetNumBlockLines, int deltaNumLines)
    {
        if (targetNumBlockLines <= 0)
        {
            throw new ArgumentException("Invalid negative or nul targetNumBlockLines=" + targetNumBlockLines);
        }

        if (deltaNumLines < 0)
        {
            throw new ArgumentException("Invalid negative deltaNumLines=" + deltaNumLines);
        }

        if (deltaNumLines >= targetNumBlockLines)
        {
            throw new ArgumentException("Invalid too large deltaNumLines=" + deltaNumLines + ", it must be < targetNumBlockLines=" + targetNumBlockLines);
        }

        if (targetNumBlockLines + deltaNumLines > UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES)
        {
            throw new ArgumentException("Invalid (targetNumBlockLines + deltaNumLines)=" + (targetNumBlockLines + deltaNumLines) + ", it must be <= MAX_NUM_BLOCK_LINES=" + UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES);
        }
    }

    public override void Write(Fields fields, NormsProducer normsProducer)
    {
        BlockWriter blockWriter = new BlockWriter(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder);
        ByteBuffersDataOutput fieldsOutput = new ByteBuffersDataOutput();
        int fieldsNumber = 0;
        foreach (string field in fields)
        {
            Terms terms = fields.Terms(field);
            if (terms != null)
            {
                Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
                fieldsNumber += WriteFieldTerms(blockWriter, fieldsOutput, termsEnum, fieldInfo, normsProducer);
            }
        }

        WriteFieldsMetadata(fieldsNumber, fieldsOutput);
        CodecUtil.WriteFooter(dictionaryOutput);
    }

    protected virtual void WriteFieldsMetadata(int fieldsNumber, ByteBuffersDataOutput fieldsOutput)
    {
        long fieldsStartPosition = blockOutput.GetFilePointer();
        blockOutput.WriteVInt(fieldsNumber);
        if (blockEncoder == null)
        {
            WriteUnencodedFieldsMetadata(fieldsOutput);
        }
        else
        {
            WriteEncodedFieldsMetadata(fieldsOutput);
        }

        // Must be a fixed length. Read by UniformSplitTermsReader when seeking fields metadata.
        blockOutput.WriteLong(fieldsStartPosition);
        CodecUtil.WriteFooter(blockOutput);
    }

    protected virtual void WriteUnencodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
    {
        fieldsOutput.CopyTo(blockOutput);
    }

    protected virtual void WriteEncodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
    {
        BlockEncoder.WritableBytes encodedBytes = blockEncoder.Encode(fieldsOutput.ToDataInput(), fieldsOutput.Count);
        blockOutput.WriteVLong(encodedBytes.Count);
        encodedBytes.WriteTo(blockOutput);
    }

    /// <summary>
    /// </summary>
    /// <returns>1 if the field was written; 0 otherwise.</returns>
    protected virtual int WriteFieldTerms(BlockWriter blockWriter, Org.Apache.Lucene.Store.DataOutput fieldsOutput, Org.Apache.Lucene.Index.TermsEnum termsEnum, FieldInfo fieldInfo, NormsProducer normsProducer)
    {
        FieldMetadata fieldMetadata = new FieldMetadata(fieldInfo, maxDoc);
        fieldMetadata.SetDictionaryStartFP(dictionaryOutput.GetFilePointer());
        postingsWriter.SetField(fieldInfo);
        blockWriter.SetField(fieldMetadata);
        IndexDictionary.Builder dictionaryBuilder = new FSTDictionary.Builder();
        BytesRef lastTerm = null;
        while (termsEnum.Next() != null)
        {
            BlockTermState blockTermState = WritePostingLine(termsEnum, fieldMetadata, normsProducer);
            if (blockTermState != null)
            {
                lastTerm = BytesRef.DeepCopyOf(termsEnum.Term());
                blockWriter.AddLine(lastTerm, blockTermState, dictionaryBuilder);
            }
        }

        // Flush remaining terms.
        blockWriter.FinishLastBlock(dictionaryBuilder);
        if (fieldMetadata.GetNumTerms() > 0)
        {
            fieldMetadata.SetLastTerm(lastTerm);
            fieldMetadataWriter.Write(fieldsOutput, fieldMetadata);
            WriteDictionary(dictionaryBuilder);
            return 1;
        }

        return 0;
    }

    /// <summary>
    /// Writes the posting values for the current term in the given {@link TermsEnum} and updates the
    /// {@link FieldMetadata} stats.
    /// </summary>
    /// <returns>the written {@link BlockTermState}; or null if none.</returns>
    protected virtual BlockTermState WritePostingLine(Org.Apache.Lucene.Index.TermsEnum termsEnum, FieldMetadata fieldMetadata, NormsProducer normsProducer)
    {
        BlockTermState state = postingsWriter.WriteTerm(termsEnum.Term(), termsEnum, fieldMetadata.GetDocsSeen(), normsProducer);
        if (state == null)
        {
            // No doc for this term.
            return null;
        }

        fieldMetadata.UpdateStats(state);
        return state;
    }

    /// <summary>
    /// Writes the dictionary index (FST) to disk.
    /// </summary>
    protected virtual void WriteDictionary(IndexDictionary.Builder dictionaryBuilder)
    {
        dictionaryBuilder.Build().Write(dictionaryOutput, blockEncoder);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(blockOutput, dictionaryOutput, postingsWriter);
    }
}