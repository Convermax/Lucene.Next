using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.Uniformsplit.Sharedterms;

public class STUniformSplitTerms : UniformSplitTerms
{
    protected readonly FieldMetadata unionFieldMetadata;
    protected readonly FieldInfos fieldInfos;
    internal STUniformSplitTerms(IndexInput blockInput, FieldMetadata fieldMetadata, FieldMetadata unionFieldMetadata, PostingsReaderBase postingsReader, BlockDecoder blockDecoder, FieldInfos fieldInfos, IndexDictionary.BrowserSupplier dictionaryBrowserSupplier) : base(blockInput, fieldMetadata, postingsReader, blockDecoder, dictionaryBrowserSupplier)
    {
        this.unionFieldMetadata = unionFieldMetadata;
        this.fieldInfos = fieldInfos;
    }

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        CheckIntersectAutomatonType(compiled);
        return new STIntersectBlockReader(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    public override Lucene.Index.TermsEnum GetEnumerator()
    {
        return new STBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    internal virtual STMergingBlockReader CreateMergingBlockReader()
    {
        return new STMergingBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, unionFieldMetadata, blockDecoder, fieldInfos);
    }
}
