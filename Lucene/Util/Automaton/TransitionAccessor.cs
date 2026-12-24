namespace Lucene.Util.Automaton;

public interface TransitionAccessor
{
    /// <summary>
    /// Initialize the provided Transition to iterate through all transitions leaving the specified
    /// state. You must call {@link #getNextTransition} to get each transition. Returns the number of
    /// transitions leaving this state.
    /// </summary>
    int InitTransition(int state, Transition t);
    /// <summary>
    /// Iterate to the next transition after the provided one
    /// </summary>
    void GetNextTransition(Transition t);
    /// <summary>
    /// How many transitions this state has.
    /// </summary>
    int GetNumTransitions(int state);
    /// <summary>
    /// Fill the provided {@link Transition} with the index'th transition leaving the specified state.
    /// </summary>
    void GetTransition(int state, int index, Transition t);
}
