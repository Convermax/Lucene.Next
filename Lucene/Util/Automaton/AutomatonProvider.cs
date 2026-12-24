namespace Lucene.Util.Automaton;

/// <summary>
/// Returns automaton of the given name.
/// </summary>
/// <param name = "name">automaton name</param>
/// <returns>automaton</returns>
/// <exception cref = "IOException">if errors occur</exception>
public delegate Lucene.Util.Automaton.Automaton AutomatonProvider(string name);
