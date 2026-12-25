using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// The "intersect" <c>Lucene.Index.TermsEnum</c> response to <see cref="STUniformSplitTerms.Intersect(CompiledAutomaton, BytesRef)"/>, intersecting the terms with an
/// automaton.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STIntersectBlockReader : IntersectBlockReader
{
    protected readonly FieldInfos fieldInfos;
    public STIntersectBlockReader(CompiledAutomaton compiled, BytesRef startTerm, IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder)
    {
        this.fieldInfos = fieldInfos;
    }

    public override BytesRef Next()
    {
        BytesRef next;
        do
        {
            next = base.Next();
            if (next == null)
            {
                // No more terms.
                return null;
            } // Check if the term occurs for the searched field.
        }
        while (!TermOccursInField());
        // The term occurs for the searched field.
        return next;
    }

    private bool TermOccursInField()
    {
        ReadTermStateIfNotRead();
        return termState != null;
    }

    protected override STBlockLine.Serializer CreateBlockLineSerializer()
    {
        return new STBlockLine.Serializer();
    }

    /// <summary>
    /// Reads the <see cref="Lucene.Codecs.BlockTermState"/> on the current line for the specific field corresponding to
    /// this reader. Returns null if the term does not occur for the field.
    /// </summary>
    protected override BlockTermState ReadTermState()
    {
        termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
        return ((STBlockLine.Serializer)blockLineReader).ReadTermStateForField(fieldMetadata.GetFieldInfo().number, termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, scratchTermState);
    }
}
