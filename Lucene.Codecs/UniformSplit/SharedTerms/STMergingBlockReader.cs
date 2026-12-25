using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// <para>
/// <c>Lucene.Index.TermsEnum</c> used when merging segments, to enumerate the terms of
/// an input segment and get all the fields <see cref="TermState"/>s of each term.
/// </para>
/// <para>
/// It only supports calls to <c>Next()</c> and no seek method.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STMergingBlockReader : STBlockReader
{
    public STMergingBlockReader(IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos)
    {
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
    {
        throw new NotSupportedException();
    }

    public override bool SeekExact(BytesRef searchedTerm)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    protected override BlockTermState ReadTermStateIfNotRead()
    {
        throw new NotSupportedException();
    }

    public override BytesRef Next()
    {
        return NextTerm();
    }

    /// <summary>
    /// Creates a new <see cref="PostingsEnum"/> for the provided field and <see cref="Lucene.Codecs.BlockTermState"/>.
    /// </summary>
    /// <param name="reuse">Previous <see cref="PostingsEnum"/> to reuse; or null to create a new one.</param>
    /// <param name="flags">Postings flags.</param>
    public virtual PostingsEnum Postings(string fieldName, BlockTermState termState, PostingsEnum reuse, int flags)
    {
        return postingsReader.Postings(fieldInfos.FieldInfo(fieldName), termState, reuse, flags);
    }

    /// <summary>
    /// Reads all the fields <see cref="Lucene.Index.TermState"/>s of the current term and put them in the provided map.
    /// Clears the map first, before putting <see cref="Lucene.Index.TermState"/>s.
    /// </summary>
    public virtual void ReadFieldTermStatesMap(Dictionary<string, BlockTermState> fieldTermStatesMap)
    {
        if (Term() != null)
        {
            termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
            ((STBlockLine.Serializer)blockLineReader).ReadFieldTermStatesMap(termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, fieldTermStatesMap);
        }
    }
}
