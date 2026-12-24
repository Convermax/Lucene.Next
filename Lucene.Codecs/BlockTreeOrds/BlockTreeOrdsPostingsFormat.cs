using Lucene.Codecs.Lucene103.BlockTree;
using Lucene.Codecs.Lucene104;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.BlockTreeOrds;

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
