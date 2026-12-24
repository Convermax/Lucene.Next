namespace Lucene.Util.Automaton;

/// <summary>
/// This exception is thrown when determinizing an automaton would require too much work.
/// </summary>
public class TooComplexToDeterminizeException : Exception
{
    private readonly Automaton automaton;
    private readonly RegExp regExp;
    private readonly int determinizeWorkLimit;
    /// <summary>
    /// Use this constructor when the RegExp failed to convert to an automaton.
    /// </summary>
    public TooComplexToDeterminizeException(RegExp regExp, TooComplexToDeterminizeException cause) : base("Determinizing " + regExp.GetOriginalString() + " would require more than " + cause.determinizeWorkLimit + " effort.", cause)
    {
        this.regExp = regExp;
        this.automaton = cause.automaton;
        this.determinizeWorkLimit = cause.determinizeWorkLimit;
    }

    /// <summary>
    /// Use this constructor when the automaton failed to determinize.
    /// </summary>
    public TooComplexToDeterminizeException(Automaton automaton, int determinizeWorkLimit) : base("Determinizing automaton with " + automaton.GetNumStates() + " states and " + automaton.GetNumTransitions() + " transitions would require more than " + determinizeWorkLimit + " effort.")
    {
        this.automaton = automaton;
        this.regExp = null;
        this.determinizeWorkLimit = determinizeWorkLimit;
    }

    /// <summary>
    /// Returns the automaton that caused this exception, if any.
    /// </summary>
    public virtual Automaton GetAutomaton()
    {
        return automaton;
    }

    /// <summary>
    /// Return the RegExp that caused this exception if any.
    /// </summary>
    public virtual RegExp GetRegExp()
    {
        return regExp;
    }

    /// <summary>
    /// Get the maximum allowed determinize effort.
    /// </summary>
    public virtual int GetDeterminizeWorkLimit()
    {
        return determinizeWorkLimit;
    }
}
