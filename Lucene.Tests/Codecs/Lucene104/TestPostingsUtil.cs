using J2N;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Codecs.Lucene104;

public class TestPostingsUtil : LuceneTestCase
{
    // checks for bug described in https://github.com/apache/lucene/issues/13373
    public virtual void TestIntegerOverflow()
    {
        // Size that writes the first value as a regular vint
        int randomSize1 = Random().NextInt(1, 3);
        // Size that writes the first value as a group vint
        int randomSize2 = Random().NextInt(4, ForUtil.BLOCK_SIZE);
        DoTestIntegerOverflow(randomSize1);
        DoTestIntegerOverflow(randomSize2);
    }

    private void DoTestIntegerOverflow(int size)
    {
        int[] docDeltaBuffer = new int[size];
        int[] freqBuffer = new int[size];
        int delta = 1 << 30;
        docDeltaBuffer[0] = delta;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT))
            {
                // In old implementation, this would cause integer overflow exception.
                PostingsUtil.WriteVIntBlock(@out, docDeltaBuffer, freqBuffer, size, true);
            }

            int[] restoredDocs = new int[size];
            int[] restoredFreqs = new int[size];
            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT))
            {
                PostingsUtil.ReadVIntBlock(@in, restoredDocs, restoredFreqs, size, true, true);
            }

            AssertEquals(delta, restoredDocs[0]);
        }
    }
}
