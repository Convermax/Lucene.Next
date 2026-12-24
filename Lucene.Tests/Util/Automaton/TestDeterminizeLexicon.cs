using System.Text;
using J2N.Text;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;

namespace Lucene.Util.Automaton;

public class TestDeterminizeLexicon : LuceneTestCase
{
    private IList<Lucene.Util.Automaton.Automaton> automata = new List<Lucene.Util.Automaton.Automaton>();
    private IList<string> terms = new List<string>();
    public virtual void TestLexicon()
    {
        int num = AtLeast(1);
        for (int i = 0; i < num; i++)
        {
            automata.Clear();
            terms.Clear();
            for (int j = 0; j < 5000; j++)
            {
                string randomString = TestUtil.RandomUnicodeString(Random());
                terms.Add(randomString);
                automata.Add(Automata.MakeString(randomString));
            }

            AssertLexicon();
        }
    }

    public virtual void AssertLexicon()
    {
        Collections.Shuffle(automata, Random());
        Lucene.Util.Automaton.Automaton lex = Operations.Union(automata);
        lex = Operations.Determinize(lex, 1000000);
        AssertTrue(AutomatonTestUtil.IsFinite(lex));
        foreach (string s in terms)
        {
            AssertTrue(Operations.Run(lex, s));
        }

        if (TEST_NIGHTLY)
        {
            // TODO: very wasteful of RAM to do this without minimizing first.
            ByteRunAutomaton lexByte = new ByteRunAutomaton(lex, false);
            foreach (string s in terms)
            {
                byte[] bytes = s.GetBytes(Encoding.UTF8);
                AssertTrue(((ByteRunnable)lexByte).Run(bytes, 0, bytes.Length));
            }
        }
    }
}
