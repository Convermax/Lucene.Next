using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Ultimately returns an <see cref="OffsetsEnum"/> yielding potentially highlightable words in the text.
/// Needs information about the query up front.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class FieldOffsetStrategy
{
    protected readonly UHComponents components;

    public FieldOffsetStrategy(UHComponents components)
    {
        this.components = components;
    }

    public virtual string Field => components.Field;

    public abstract UnifiedHighlighter.OffsetSource OffsetSource { get; }

    /// <summary>
    /// <para>
    /// The primary method -- return offsets for highlightable words in the specified document.
    /// </para>
    /// <para>
    /// Callers are expected to close the returned OffsetsEnum when it has been finished with
    /// </para>
    /// </summary>
    public abstract OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content);

    protected virtual OffsetsEnum CreateOffsetsEnumFromReader(LeafReader leafReader, int doc)
    {
        Terms termsIndex = leafReader.GetTerms(Field);
        if (termsIndex == null)
        {
            return OffsetsEnum.Empty;
        }

        IList<OffsetsEnum> offsetsEnums = new List<OffsetsEnum>();

        // Handle Weight.matches approach
        if (components.HighlightFlags.Contains(UnifiedHighlighter.HighlightFlag.WeightMatches))
        {
            CreateOffsetsEnumsWeightMatcher(leafReader, doc, offsetsEnums);
        }
        else
        { // classic approach

            // Handle position insensitive terms (a subset of this.terms field):
            BytesRef[] insensitiveTerms;
            PhraseHelper phraseHelper = components.PhraseHelper;
            BytesRef[] terms = components.Terms;
            if (phraseHelper.HasPositionSensitivity())
            {
                insensitiveTerms = phraseHelper.AllPositionInsensitiveTerms;
                if (Asserts.Enabled && !(insensitiveTerms.Length <= terms.Length))
                    throw new InvalidOperationException("insensitive terms should be smaller set of all terms");
            }
            else
            {
                insensitiveTerms = terms;
            }

            if (insensitiveTerms.Length > 0)
            {
                CreateOffsetsEnumsForTerms(insensitiveTerms, termsIndex, doc, offsetsEnums);
            }

            // Handle spans
            if (phraseHelper.HasPositionSensitivity())
            {
                phraseHelper.CreateOffsetsEnumsForSpans(leafReader, doc, offsetsEnums);
            }

            // Handle automata
            if (components.Automata.Length > 0)
            {
                CreateOffsetsEnumsForAutomata(termsIndex, doc, offsetsEnums);
            }
        }

        switch (offsetsEnums.Count)
        {
            case 0:
                return OffsetsEnum.Empty;
            case 1:
                return offsetsEnums[0];
            default:
                return new OffsetsEnum.MultiOffsetsEnum(offsetsEnums);
        }
    }

    protected virtual void CreateOffsetsEnumsWeightMatcher(LeafReader leafReader, int docId, IList<OffsetsEnum> results)
    {
        // remap fieldMatcher/requireFieldMatch fields to the field we are highlighting
        LeafReader wrappedReader = new AnonymousFilterLeafReader(this, leafReader);
        IndexSearcher indexSearcher = new IndexSearcher(wrappedReader);
        indexSearcher.QueryCache = null;
        IMatches matches = indexSearcher.Rewrite(components.Query).CreateWeight(indexSearcher, ScoreMode.CompleteNoScores, 1.0F).GetMatches(wrappedReader.Context, docId);
        if (matches == null)
        {
            return; // doc doesn't match
        }

        foreach (string field in matches)
        {
            if (components.FieldMatcher(field))
            {
                IMatchesIterator iterator = matches.GetMatches(field);
                if (iterator == null)
                {
                    continue;
                }

                results.Add(new OffsetsEnum.OfMatchesIteratorWithSubs(iterator));
            }
        }
    }

    private sealed class AnonymousFilterLeafReader(FieldOffsetStrategy pclass, LeafReader leafReader) : FilterLeafReader(leafReader)
    {
        public override Terms GetTerms(string field)
        {
            if (pclass.components.FieldMatcher(field))
            {
                return base.GetTerms(pclass.components.Field);
            }
            else
            {
                return base.GetTerms(field);
            }
        }

        //  So many subclasses do this!
        // these ought to be a default or added via some intermediary like
        // "FilterTransientLeafReader" (exception on close).
        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;
    }

    protected virtual void CreateOffsetsEnumsForTerms(BytesRef[] sourceTerms, Terms termsIndex, int doc, IList<OffsetsEnum> results)
    {
        TermsEnum termsEnum = termsIndex.GetIterator(); // does not return null
        foreach (BytesRef term in sourceTerms)
        {
            if (termsEnum.SeekExact(term))
            {
                PostingsEnum postingsEnum = termsEnum.GetPostings(null, PostingsEnum.Offsets);
                if (postingsEnum == null)
                {
                    // no offsets or positions available
                    throw new ArgumentException("field '" + Field + "' was indexed without offsets, cannot highlight");
                }

                if (doc == postingsEnum.Advance(doc))
                { // now it's positioned, although may be exhausted
                    results.Add(new OffsetsEnum.OfPostings(term, postingsEnum));
                }
            }
        }
    }

    protected virtual void CreateOffsetsEnumsForAutomata(Terms termsIndex, int doc, IList<OffsetsEnum> results)
    {
        ILabelledCharArrayMatcher[] automata = components.Automata;
        IList<IList<PostingsEnum>> automataPostings = new List<IList<PostingsEnum>>(automata.Length);
        for (int i = 0; i < automata.Length; i++)
        {
            automataPostings.Add(new List<PostingsEnum>());
        }

        TermsEnum termsEnum = termsIndex.GetIterator();
        BytesRef term;

        CharsRefBuilder refBuilder = new CharsRefBuilder();
        while ((term = termsEnum.Next()) != null)
        {
            refBuilder.CopyUTF8Bytes(term);
            for (int i = 0; i < automata.Length; i++)
            {
                ICharArrayMatcher automaton = automata[i];
                if (automaton.Match(refBuilder.Get()))
                {
                    PostingsEnum postings = termsEnum.GetPostings(null, PostingsEnum.Offsets);
                    if (doc == postings.Advance(doc))
                    {
                        automataPostings[i].Add(postings);
                    }
                }
            }
        }

        for (int i = 0; i < automata.Length; i++)
        {
            ILabelledCharArrayMatcher automaton = automata[i];
            IList<PostingsEnum> postingsEnums = automataPostings[i];
            if (postingsEnums.IsEmpty())
            {
                continue;
            }
            // Build one OffsetsEnum exposing the automaton label as the term, and the sum of freq
            BytesRef wildcardTerm = new BytesRef(automaton.Label);
            int sumFreq = 0;
            foreach (PostingsEnum postingsEnum in postingsEnums)
            {
                sumFreq += postingsEnum.Freq;
            }

            foreach (PostingsEnum postingsEnum in postingsEnums)
            {
                results.Add(new OffsetsEnum.OfPostings(wildcardTerm, sumFreq, postingsEnum));
            }
        }
    }
}
