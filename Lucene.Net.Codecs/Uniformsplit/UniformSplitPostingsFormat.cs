using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Index;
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
public class UniformSplitPostingsFormat : PostingsFormat
{
    /// <summary>
    /// Extension of the file containing the terms dictionary (the FST "trie").
    /// </summary>
    public static readonly string TERMS_DICTIONARY_EXTENSION = "ustd";
    /// <summary>
    /// Extension of the file containing the terms blocks for each field and the fields metadata.
    /// </summary>
    public static readonly string TERMS_BLOCKS_EXTENSION = "ustb";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_ENCODABLE_FIELDS_METADATA = 1;
    public static readonly int VERSION_CURRENT = VERSION_ENCODABLE_FIELDS_METADATA;
    public static readonly string NAME = "UniformSplit";
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    protected readonly BlockEncoder blockEncoder;
    protected readonly BlockDecoder blockDecoder;
    protected readonly bool dictionaryOnHeap;
    /// <summary>
    /// Creates a {@link UniformSplitPostingsFormat} with default settings.
    /// </summary>
    public UniformSplitPostingsFormat() : this(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, false)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.
    ///     The parameters can be pre-validated with {@link
    ///     UniformSplitTermsWriter#validateSettings(int, int)}. There is one term per block line, with
    ///     its corresponding details ({@link org.apache.lucene.index.TermState}).</param>
    /// <param name = "deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than {@code targetNumBlockLines}. The block
    ///     size will be {@code targetNumBlockLines}+-{@code deltaNumLines}. The block size must always
    ///     be less than or equal to {@link UniformSplitTermsWriter#MAX_NUM_BLOCK_LINES}.</param>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. If present, it is used to
    ///     encode all terms blocks, as well as the FST dictionary and the fields metadata.</param>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none. If present, it is used to
    ///     decode all terms blocks, as well as the FST dictionary and the fields metadata.</param>
    /// <param name = "dictionaryOnHeap">Whether to force loading the terms dictionary on-heap. By default it is
    ///     kept off-heap without impact on performance. If block encoding/decoding is used, then the
    ///     dictionary is always loaded on-heap whatever this parameter value is.</param>
    public UniformSplitPostingsFormat(int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(NAME, targetNumBlockLines, deltaNumLines, blockEncoder, blockDecoder, dictionaryOnHeap)
    {
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#UniformSplitPostingsFormat(int, int, BlockEncoder, BlockDecoder, boolean)</remarks>
    protected UniformSplitPostingsFormat(string name, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : base(name)
    {
        UniformSplitTermsWriter.ValidateSettings(targetNumBlockLines, deltaNumLines);
        ValidateBlockEncoder(blockEncoder, blockDecoder);
        this.targetNumBlockLines = targetNumBlockLines;
        this.deltaNumLines = deltaNumLines;
        this.blockEncoder = blockEncoder;
        this.blockDecoder = blockDecoder;
        this.dictionaryOnHeap = dictionaryOnHeap;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene912PostingsWriter(state);
        bool success = false;
        try
        {
            FieldsConsumer termsWriter = CreateUniformSplitTermsWriter(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder);
            success = true;
            return termsWriter;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsWriter);
            }
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene912PostingsReader(state);
        bool success = false;
        try
        {
            FieldsProducer termsReader = CreateUniformSplitTermsReader(postingsReader, state, blockDecoder);
            success = true;
            return termsReader;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsReader);
            }
        }
    }

    protected virtual FieldsConsumer CreateUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder)
    {
        return new UniformSplitTermsWriter(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder);
    }

    protected virtual FieldsProducer CreateUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder)
    {
        return new UniformSplitTermsReader(postingsReader, state, blockDecoder, dictionaryOnHeap);
    }

    private static void ValidateBlockEncoder(BlockEncoder blockEncoder, BlockDecoder blockDecoder)
    {
        if (blockEncoder != null && blockDecoder == null || blockEncoder == null && blockDecoder != null)
        {
            throw new ArgumentException("Invalid blockEncoder=" + blockEncoder + " and blockDecoder=" + blockDecoder + ", both must be null or both must be non-null");
        }
    }
}