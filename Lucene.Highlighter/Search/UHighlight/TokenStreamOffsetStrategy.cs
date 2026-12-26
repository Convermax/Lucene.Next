using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Analyzes the text, producing a single <see cref="OffsetsEnum"/> wrapping the <see cref="TokenStream"/>
/// filtered to terms in the query, including wildcards. It can't handle position-sensitive queries
/// (phrases). Passage accuracy suffers because the freq() is unknown -- it's always <see cref="int.MaxValue"/> instead.
/// </summary>
public class TokenStreamOffsetStrategy : AnalysisOffsetStrategy
{
    private readonly ICharArrayMatcher[] combinedAutomata;

    public TokenStreamOffsetStrategy(UHComponents components, Analyzer indexAnalyzer) : base(components, indexAnalyzer)
    {
        if (Asserts.Enabled && !(components.PhraseHelper.HasPositionSensitivity() == false))
            throw new InvalidOperationException("components.PhraseHelper.HasPositionSensitivity()==false");
        combinedAutomata = ConvertTermsToMatchers(components.Terms, components.Automata);
    }

    // TODO this is inefficient; instead build a union automata just for terms part.
    private static ICharArrayMatcher[] ConvertTermsToMatchers(BytesRef[] terms, ICharArrayMatcher[] matchers)
    {
        ICharArrayMatcher[] newAutomata = new ICharArrayMatcher[terms.Length + matchers.Length];
        for (int i = 0; i < terms.Length; i++)
        {
            string termString = terms[i].Utf8ToString();
            CharacterRunAutomaton a = new CharacterRunAutomaton(Automata.MakeString(termString));
            newAutomata[i] = ILabelledCharArrayMatcher.Wrap(termString, new AutomatonCharArrayMatcher(a));
        }
        // Append existing automata (that which is used for MTQs)
        Array.Copy(matchers, 0, newAutomata, terms.Length, matchers.Length);
        return newAutomata;
    }

    private sealed class AutomatonCharArrayMatcher(CharacterRunAutomaton a) : ICharArrayMatcher
    {
        public bool Match(char[] s, int offset, int length) => a.Run(s, offset, length);
    }

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        return new TokenStreamOffsetsEnum(TokenStream(content), combinedAutomata);
    }

    private class TokenStreamOffsetsEnum : OffsetsEnum
    {
        internal TokenStream stream; // becomes null when closed
        internal readonly ICharArrayMatcher[] matchers;
        internal readonly ICharTermAttribute charTermAtt;
        internal readonly IOffsetAttribute offsetAtt;

        internal int currentMatch = -1;

        internal readonly BytesRef[] matchDescriptions;

        internal TokenStreamOffsetsEnum(TokenStream ts, ICharArrayMatcher[] matchers)
        {
            this.stream = ts;
            this.matchers = matchers;
            matchDescriptions = new BytesRef[matchers.Length];
            charTermAtt = ts.AddAttribute<ICharTermAttribute>();
            offsetAtt = ts.AddAttribute<IOffsetAttribute>();
            ts.Reset();
        }

        public override bool NextPosition()
        {
            if (stream != null)
            {
                while (stream.IncrementToken())
                {
                    for (int i = 0; i < matchers.Length; i++)
                    {
                        if (matchers[i].Match(charTermAtt.Buffer, 0, charTermAtt.Length))
                        {
                            currentMatch = i;
                            return true;
                        }
                    }
                }

                stream.End();
                Dispose();
            }
            // exhausted
            return false;
        }

        public override int Freq()
        {
            return int.MaxValue; // lie
        }

        public override int StartOffset()
        {
            return offsetAtt.StartOffset;
        }

        public override int EndOffset()
        {
            return offsetAtt.EndOffset;
        }

        public override BytesRef Term
        {
            get
            {
                if (matchDescriptions[currentMatch] == null)
                { // these CharRunAutomata are subclassed so that toString() returns the query
                    matchDescriptions[currentMatch] = new BytesRef(matchers[currentMatch].ToString());
                }

                return matchDescriptions[currentMatch];
            }
        }

        public override void Dispose()
        {
            if (stream != null)
            {
                stream.Dispose();
                stream = null;
            }
        }
    }
}
