using Lucene.Tests.Analysis;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis;

public class TestAutomatonToTokenStream : BaseTokenStreamTestCase
{
    public virtual void TestSinglePath()
    {
        IList<BytesRef> acceptStrings = new List<BytesRef>();
        acceptStrings.Add(new BytesRef("abc"));
        Lucene.Util.Automaton.Automaton flatPathAutomaton = Automata.MakeStringUnion(acceptStrings);
        TokenStream ts = AutomatonToTokenStream.ToTokenStream(flatPathAutomaton);
        AssertTokenStreamContents(ts, new string[] { "a", "b", "c" }, new int[] { 0, 1, 2 }, new int[] { 1, 2, 3 }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 }, 3);
    }

    public virtual void TestParallelPaths()
    {
        IList<BytesRef> acceptStrings = new List<BytesRef>();
        acceptStrings.Add(new BytesRef("123"));
        acceptStrings.Add(new BytesRef("abc"));
        Lucene.Util.Automaton.Automaton flatPathAutomaton = Automata.MakeStringUnion(acceptStrings);
        TokenStream ts = AutomatonToTokenStream.ToTokenStream(flatPathAutomaton);
        AssertTokenStreamContents(ts, new string[] { "1", "a", "2", "b", "3", "c" }, new int[] { 0, 0, 1, 1, 2, 2 }, new int[] { 1, 1, 2, 2, 3, 3 }, new int[] { 1, 0, 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1, 1, 1 }, 3);
    }

    public virtual void TestForkedPath()
    {
        IList<BytesRef> acceptStrings = new List<BytesRef>();
        acceptStrings.Add(new BytesRef("ab3"));
        acceptStrings.Add(new BytesRef("abc"));
        Lucene.Util.Automaton.Automaton flatPathAutomaton = Automata.MakeStringUnion(acceptStrings);
        TokenStream ts = AutomatonToTokenStream.ToTokenStream(flatPathAutomaton);
        AssertTokenStreamContents(ts, new string[] { "a", "b", "3", "c" }, new int[] { 0, 1, 2, 2 }, new int[] { 1, 2, 3, 3 }, new int[] { 1, 1, 1, 0 }, new int[] { 1, 1, 1, 1 }, 3);
    }

    public virtual void TestNonDeterministicGraph()
    {
        Automaton.Builder builder = new Automaton.Builder();
        int start = builder.CreateState();
        int middle1 = builder.CreateState();
        int middle2 = builder.CreateState();
        int accept = builder.CreateState();
        builder.AddTransition(start, middle1, 'a');
        builder.AddTransition(start, middle2, 'a');
        builder.AddTransition(middle1, accept, 'b');
        builder.AddTransition(middle2, accept, 'c');
        builder.SetAccept(accept, true);
        Lucene.Util.Automaton.Automaton nfa = builder.Finish();
        TokenStream ts = AutomatonToTokenStream.ToTokenStream(nfa);
        AssertTokenStreamContents(ts, new string[] { "a", "a", "b", "c" }, new int[] { 0, 0, 1, 1 }, new int[] { 1, 1, 2, 2 }, new int[] { 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1 }, 2);
    }

    public virtual void TestGraphWithStartNodeCycle()
    {
        Automaton.Builder builder = new Automaton.Builder();
        int start = builder.CreateState();
        int middle = builder.CreateState();
        int accept = builder.CreateState();
        builder.AddTransition(start, middle, 'a');
        builder.AddTransition(middle, accept, 'b');
        builder.AddTransition(middle, start, '1');
        builder.SetAccept(accept, true);
        Lucene.Util.Automaton.Automaton cycleGraph = builder.Finish();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => AutomatonToTokenStream.ToTokenStream(cycleGraph)));
    }

    public virtual void TestGraphWithNonStartCycle()
    {
        Automaton.Builder builder = new Automaton.Builder();
        int start = builder.CreateState();
        int middle = builder.CreateState();
        int accept = builder.CreateState();
        builder.AddTransition(start, middle, 'a');
        builder.AddTransition(middle, accept, 'b');
        builder.AddTransition(accept, middle, 'c');
        builder.SetAccept(accept, true);
        Lucene.Util.Automaton.Automaton cycleGraph = builder.Finish();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => AutomatonToTokenStream.ToTokenStream(cycleGraph)));
    }
}
