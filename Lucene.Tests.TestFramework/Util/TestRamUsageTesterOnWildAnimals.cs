using J2N;

namespace Lucene.Tests.Util;

public class TestRamUsageTesterOnWildAnimals : LuceneTestCase
{
    public class ListElement
    {
        internal ListElement next;
    }

    public virtual void TestOverflowMaxChainLength()
    {
        int UPPERLIMIT = AtLeast(10000);
        int lower = 0;
        int upper = UPPERLIMIT;
        while (lower + 1 < upper)
        {
            int mid = (lower + upper) / 2;
            try
            {
                ListElement first = new ListElement();
                ListElement last = first;
                for (int i = 0; i < mid; i++)
                {
                    last = (last.next = new ListElement());
                }

                // cause SOE or pass.
                RamUsageTester.RamUsed(first);
                lower = mid;
            }
            catch (StackOverflowException _)
            {
                upper = mid;
            }
        }

        if (lower + 1 < UPPERLIMIT)
        {
            DummyAssert.Fail("Max object chain length till stack overflow: " + lower);
        }
    }
}
