using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// <see cref="Terms"/> based on the Uniform Split technique.
/// </para>
/// <para>
/// The <see cref="IIndexDictionary">index dictionary</see> is lazy loaded only when <c>TermsEnum.SeekCeil</c> or <c>TermsEnum.SeekExact</c> are called (it is not loaded for a direct
/// terms enumeration).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="UniformSplitTermsWriter"/>
public class UniformSplitTerms : Terms
{
    protected readonly IndexInput blockInput;
    protected readonly FieldMetadata fieldMetadata;
    protected readonly PostingsReaderBase postingsReader;
    protected readonly BlockDecoder blockDecoder;
    protected readonly IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier;
    /// <summary>
    /// </summary>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none. It can be used for
    ///     decompression or decryption.</param>
    protected internal UniformSplitTerms(IndexInput blockInput, FieldMetadata fieldMetadata, PostingsReaderBase postingsReader, BlockDecoder blockDecoder, IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier)
    {
        if (Asserts.Enabled && !(fieldMetadata != null))
            throw new InvalidOperationException("fieldMetadata!=null");
        if (Asserts.Enabled && !(fieldMetadata.FieldInfo != null))
            throw new InvalidOperationException("fieldMetadata.GetFieldInfo()!=null");
        if (Asserts.Enabled && !(fieldMetadata.LastTerm != null))
            throw new InvalidOperationException("fieldMetadata.GetLastTerm()!=null");
        if (Asserts.Enabled && !(dictionaryBrowserSupplier != null))
            throw new InvalidOperationException("dictionaryBrowserSupplier!=null");
        this.blockInput = blockInput;
        this.fieldMetadata = fieldMetadata;
        this.postingsReader = postingsReader;
        this.blockDecoder = blockDecoder;
        this.dictionaryBrowserSupplier = dictionaryBrowserSupplier;
    }

    public override TermsEnum GetIterator()
    {
        return new BlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder);
    }

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        CheckIntersectAutomatonType(compiled);
        return new IntersectBlockReader(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder);
    }

    protected virtual void CheckIntersectAutomatonType(CompiledAutomaton automaton)
    {
        // This check is consistent with other impls and precondition stated in javadoc.
        if (automaton.Type != CompiledAutomaton.AutomatonType.Normal)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }
    }

    public override BytesRef Max => fieldMetadata.LastTerm;

    public override long Count => fieldMetadata.NumTerms;

    public override long SumTotalTermFreq => fieldMetadata.SumTotalTermFreq;

    public override long SumDocFreq => fieldMetadata.SumDocFreq;

    public override int DocCount => fieldMetadata.DocCount;

    public override bool HasFreqs => fieldMetadata.FieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs);

    public override bool HasOffsets => fieldMetadata.FieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);

    public override bool HasPositions => fieldMetadata.FieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);

    public override bool HasPayloads => fieldMetadata.FieldInfo.HasPayloads;
}
