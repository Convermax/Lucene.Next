using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Matches a character array
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface ICharArrayMatcher
{
    /// <summary>
    /// Return <c>true</c> if the passed-in character array matches
    /// </summary>
    bool Match(char[] s, int offset, int length);

    /// <summary>
    /// Return <c>true</c> if the passed-in CharsRef matches
    /// </summary>
    bool Match(CharsRef chars)
    {
        return Match(chars.Chars, chars.Offset, chars.Length);
    }

    static ICharArrayMatcher FromTerms(IList<BytesRef> terms)
    {
        CharacterRunAutomaton a = new CharacterRunAutomaton(Automata.MakeStringUnion(terms));
        return new AutomatonCharArrayMatcher(a);
    }

    private sealed class AutomatonCharArrayMatcher(CharacterRunAutomaton a) : ICharArrayMatcher
    {
        public bool Match(char[] s, int offset, int length) => a.Run(s, offset, length);
    }
}
