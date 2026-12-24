using Lucene.Tests.Util;

namespace Lucene.Analysis;

public class TestCharFilter : LuceneTestCase
{
    public virtual void TestCharFilter1()
    {
        CharFilter cs = new CharFilter1(new System.IO.StringReader(""));
        AssertEquals("corrected offset is invalid", 1, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter2()
    {
        CharFilter cs = new CharFilter2(new System.IO.StringReader(""));
        AssertEquals("corrected offset is invalid", 2, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter12()
    {
        CharFilter cs = new CharFilter2(new CharFilter1(new System.IO.StringReader("")));
        AssertEquals("corrected offset is invalid", 3, cs.CorrectOffset(0));
    }

    public virtual void TestCharFilter11()
    {
        CharFilter cs = new CharFilter1(new CharFilter1(new System.IO.StringReader("")));
        AssertEquals("corrected offset is invalid", 2, cs.CorrectOffset(0));
    }

    internal class CharFilter1 : CharFilter
    {
        public CharFilter1(System.IO.TextReader @in) : base(@in)
        {
        }

        public override int Read(char[] cbuf, int off, int len)
        {
            return input.Read(cbuf, off, len);
        }

        protected override int Correct(int currentOff)
        {
            return currentOff + 1;
        }
    }

    internal class CharFilter2 : CharFilter
    {
        public CharFilter2(System.IO.TextReader @in) : base(@in)
        {
        }

        public override int Read(char[] cbuf, int off, int len)
        {
            return input.Read(cbuf, off, len);
        }

        protected override int Correct(int currentOff)
        {
            return currentOff + 2;
        }
    }
}
