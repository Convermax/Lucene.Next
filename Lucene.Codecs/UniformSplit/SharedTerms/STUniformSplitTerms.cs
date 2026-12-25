using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// Extends <see cref="Lucene.Codecs.UniformSplit.UniformSplitTerms"/> for a shared-terms dictionary, with all the fields of a term in
/// the same block line.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STUniformSplitTerms : UniformSplitTerms
{
    protected readonly FieldMetadata unionFieldMetadata;
    protected readonly FieldInfos fieldInfos;
    internal STUniformSplitTerms(IndexInput blockInput, FieldMetadata fieldMetadata, FieldMetadata unionFieldMetadata, PostingsReaderBase postingsReader, BlockDecoder blockDecoder, FieldInfos fieldInfos, IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier) : base(blockInput, fieldMetadata, postingsReader, blockDecoder, dictionaryBrowserSupplier)
    {
        this.unionFieldMetadata = unionFieldMetadata;
        this.fieldInfos = fieldInfos;
    }

    public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        CheckIntersectAutomatonType(compiled);
        return new STIntersectBlockReader(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    public override TermsEnum GetEnumerator()
    {
        return new STBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    internal virtual STMergingBlockReader CreateMergingBlockReader()
    {
        return new STMergingBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, unionFieldMetadata, blockDecoder, fieldInfos);
    }
}
