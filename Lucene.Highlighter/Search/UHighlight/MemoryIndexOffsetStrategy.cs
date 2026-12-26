using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Index.Memory;
using Lucene.Queries.Spans;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Uses an <see cref="Analyzer"/> on content to get offsets and then populates a <see cref="MemoryIndex"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MemoryIndexOffsetStrategy : AnalysisOffsetStrategy
{
    private readonly MemoryIndex memoryIndex;
    private readonly LeafReader memIndexLeafReader;
    private readonly ICharArrayMatcher preMemIndexFilterAutomaton;

    public MemoryIndexOffsetStrategy(UHComponents components, Analyzer analyzer) : base(components, analyzer)
    {
        bool storePayloads = components.PhraseHelper.HasPositionSensitivity(); // might be needed
        memoryIndex = new MemoryIndex(true, storePayloads); // true==store offsets
        memIndexLeafReader = (LeafReader)memoryIndex.CreateSearcher().IndexReader; // appears to be re-usable
        // preFilter for MemoryIndex
        preMemIndexFilterAutomaton = BuildCombinedAutomaton(components);
    }

    /// <summary>
    /// Build one <see cref="ICharArrayMatcher"/> matching any term the query might match.
    /// </summary>
    private static ICharArrayMatcher BuildCombinedAutomaton(UHComponents components)
    {
        // We don't know enough about the query to do this confidently
        if (components.Terms == null || components.Automata == null)
        {
            return null;
        }

        IList<ICharArrayMatcher> allAutomata = new List<ICharArrayMatcher>();
        if (components.Terms.Length > 0)
        {
            // Filter out any long terms that would otherwise cause exceptions if we tried
            // to build an automaton on them
            IList<BytesRef> filteredTerms = Arrays.Stream(components.Terms).Filter(b => b.Length < Automata.MaxStringUnionTermLength).ToList();
            allAutomata.Add(ICharArrayMatcher.FromTerms(filteredTerms));
        }

        Collections.AddAll(allAutomata, components.Automata);
        foreach (SpanQuery spanQuery in components.PhraseHelper.SpanQueries)
        {
            Collections.AddAll(allAutomata, MultiTermHighlighting.ExtractAutomata(spanQuery, components.FieldMatcher, true)); // true==lookInSpan
        }

        if (allAutomata.Count == 1)
        {
            return allAutomata[0];
        }

        // TODO it'd be nice if we could get at the underlying Automaton in CharacterRunAutomaton so
        // that we
        //  could union them all. But it's not exposed, and sometimes the automaton is byte (not char)
        // oriented

        // Return an aggregate CharArrayMatcher of others
        return new CompositeCharArrayMatcher(allAutomata);
    }

    private sealed class CompositeCharArrayMatcher(IList<ICharArrayMatcher> allAutomata) : ICharArrayMatcher
    {
        public bool Match(char[] chars, int offset, int length)
        {
            for (int i = 0; i < allAutomata.Count; i++)
            {
                // don't use foreach to avoid Iterator allocation
                if (allAutomata[i].Match(chars, offset, length))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        // note: don't need LimitTokenOffsetFilter since content is already truncated to maxLength
        TokenStream tokenStream = TokenStream(content);

        // Filter the tokenStream to applicable terms
        if (preMemIndexFilterAutomaton != null)
        {
            tokenStream = NewKeepWordFilter(tokenStream, preMemIndexFilterAutomaton);
        }

        memoryIndex.Reset();
        memoryIndex.AddField(Field, tokenStream); // note: calls tokenStream.reset() & close()

        if (reader == null)
        {
            return CreateOffsetsEnumFromReader(memIndexLeafReader, 0);
        }
        else
        {
            return CreateOffsetsEnumFromReader(new OverlaySingleDocTermsLeafReader(reader, memIndexLeafReader, Field, docId), docId);
        }
    }

    private static FilteringTokenFilter NewKeepWordFilter(TokenStream tokenStream, ICharArrayMatcher matcher)
    {
        // it'd be nice to use KeepWordFilter but it demands a CharArraySet. TODO File JIRA? Need a new
        // interface?
        return new AnonymousFilteringTokenFilter(matcher, tokenStream);
    }

    private sealed class AnonymousFilteringTokenFilter : FilteringTokenFilter
    {
        private readonly ICharArrayMatcher matcher;
        internal readonly ICharTermAttribute charAtt;

        internal AnonymousFilteringTokenFilter(ICharArrayMatcher matcher, TokenStream tokenStream) : base(tokenStream)
        {
            this.matcher = matcher;
            charAtt = AddAttribute<ICharTermAttribute>();
        }

        protected override bool Accept()
        {
            return matcher.Match(charAtt.Buffer, 0, charAtt.Length);
        }
    }
}
