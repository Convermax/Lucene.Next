using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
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

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
public class BlockTreeOrdsPostingsFormat : PostingsFormat
{
    private readonly int minTermBlockSize;
    private readonly int maxTermBlockSize;
    /// <summary>
    /// Fixed packed block size, number of integers encoded in a single packed block.
    /// </summary>
     // NOTE: must be multiple of 64 because of PackedInts long-aligned encoding/decoding
    public static readonly int BLOCK_SIZE = 128;
    /// <summary>
    /// Creates {@code Lucene41PostingsFormat} with default settings.
    /// </summary>
    public BlockTreeOrdsPostingsFormat() : this(OrdsBlockTreeTermsWriter.DEFAULT_MIN_BLOCK_SIZE, OrdsBlockTreeTermsWriter.DEFAULT_MAX_BLOCK_SIZE)
    {
    }

    /// <summary>
    /// Creates {@code Lucene41PostingsFormat} with custom values for {@code minBlockSize} and {@code
    /// maxBlockSize} passed to block terms dictionary.
    /// </summary>
    /// <remarks>
    /// @see
    ///     OrdsBlockTreeTermsWriter#OrdsBlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)
    /// </remarks>
    public BlockTreeOrdsPostingsFormat(int minTermBlockSize, int maxTermBlockSize) : base("BlockTreeOrds")
    {
        this.minTermBlockSize = minTermBlockSize;
        this.maxTermBlockSize = maxTermBlockSize;
        Lucene90BlockTreeTermsWriter.ValidateSettings(minTermBlockSize, maxTermBlockSize);
    }

    public override string ToString()
    {
        return GetName() + "(blocksize=" + BLOCK_SIZE + ")";
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene912PostingsWriter(state);
        bool success = false;
        try
        {
            FieldsConsumer ret = new OrdsBlockTreeTermsWriter(state, postingsWriter, minTermBlockSize, maxTermBlockSize);
            success = true;
            return ret;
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
            FieldsProducer ret = new OrdsBlockTreeTermsReader(postingsReader, state);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsReader);
            }
        }
    }
}