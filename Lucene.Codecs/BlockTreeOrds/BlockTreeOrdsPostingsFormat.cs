using Lucene.Codecs.Lucene103.BlockTree;
using Lucene.Codecs.Lucene104;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.BlockTreeOrds;

/// <summary>
/// Uses <see cref="OrdsBlockTreeTermsWriter"/> with <see cref="Lucene104PostingsWriter"/>.
/// </summary>
public class BlockTreeOrdsPostingsFormat : PostingsFormat
{
    private readonly int minTermBlockSize;
    private readonly int maxTermBlockSize;
    // NOTE: must be multiple of 64 because of PackedInts long-aligned encoding/decoding
    /// <summary>
    /// Fixed packed block size, number of integers encoded in a single packed block.
    /// </summary>
    public static readonly int BLOCK_SIZE = 128;
    /// <summary>
    /// Creates <c>Lucene41PostingsFormat</c> with default settings.
    /// </summary>
    public BlockTreeOrdsPostingsFormat() : this(OrdsBlockTreeTermsWriter.DEFAULT_MIN_BLOCK_SIZE, OrdsBlockTreeTermsWriter.DEFAULT_MAX_BLOCK_SIZE)
    {
    }

    /// <summary>
    /// Creates <c>Lucene41PostingsFormat</c> with custom values for <c>minBlockSize</c> and <c>maxBlockSize</c> passed to block terms dictionary.
    /// </summary>
    /// <remarks>See <c>OrdsBlockTreeTermsWriter.OrdsBlockTreeTermsWriter(SegmentWriteState, PostingsWriterBase, int, int)</c></remarks>
    public BlockTreeOrdsPostingsFormat(int minTermBlockSize, int maxTermBlockSize) : base("BlockTreeOrds")
    {
        this.minTermBlockSize = minTermBlockSize;
        this.maxTermBlockSize = maxTermBlockSize;
        Lucene103BlockTreeTermsWriter.ValidateSettings(minTermBlockSize, maxTermBlockSize);
    }

    public override string ToString()
    {
        return GetName() + "(blocksize=" + BLOCK_SIZE + ")";
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state);
        try
        {
            return new OrdsBlockTreeTermsWriter(state, postingsWriter, minTermBlockSize, maxTermBlockSize);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsWriter);
            throw;
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        try
        {
            return new OrdsBlockTreeTermsReader(postingsReader, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsReader);
            throw;
        }
    }
}
