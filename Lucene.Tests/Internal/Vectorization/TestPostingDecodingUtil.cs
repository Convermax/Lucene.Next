using J2N;
using Lucene.Codecs.Lucene104;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Internal.Vectorization;

public class TestPostingDecodingUtil : LuceneTestCase
{
    public virtual void TestDuelSplitInts()
    {
        int iterations = AtLeast(100);
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir()))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("tests.bin", IOContext.DEFAULT))
            {
                @out.WriteInt(Random().NextInt());
                for (int i = 0; i < ForUtil.BLOCK_SIZE; ++i)
                {
                    @out.WriteLong(Random().NextInt());
                }
            }

            VectorizationProvider vectorizationProvider = VectorizationProvider.Lookup(true);
            using (IndexInput @in = dir.OpenInput("tests.bin", IOContext.DEFAULT))
            {
                int[] expectedB = new int[ForUtil.BLOCK_SIZE];
                int[] expectedC = new int[ForUtil.BLOCK_SIZE];
                int[] actualB = new int[ForUtil.BLOCK_SIZE];
                int[] actualC = new int[ForUtil.BLOCK_SIZE];
                for (int iter = 0; iter < iterations; ++iter)
                {
                    // Initialize arrays with random content.
                    for (int i = 0; i < expectedB.Length; ++i)
                    {
                        expectedB[i] = Random().NextInt();
                        actualB[i] = expectedB[i];
                        expectedC[i] = Random().NextInt();
                        actualC[i] = expectedC[i];
                    }

                    int bShift = TestUtil.NextInt(Random(), 1, 31);
                    int dec = TestUtil.NextInt(Random(), 1, bShift);
                    int numIters = (bShift + dec - 1) / dec;
                    int count = TestUtil.NextInt(Random(), 1, 64 / numIters);
                    int bMask = Random().NextInt();
                    int cIndex = Random().NextInt(64);
                    int cMask = Random().NextInt();
                    long startFP = Random().NextInt(4);
                    // Work on a slice that has just the right number of bytes to make the test fail with an
                    // index-out-of-bounds in case the implementation reads more than the allowed number of
                    // padding bytes.
                    IndexInput slice = @in.Slice("test", 0, startFP + count * sizeof(long));
                    PostingDecodingUtil defaultUtil = new PostingDecodingUtil(slice);
                    PostingDecodingUtil optimizedUtil = vectorizationProvider.NewPostingDecodingUtil(slice);
                    slice.Seek(startFP);
                    defaultUtil.SplitInts(count, expectedB, bShift, dec, bMask, expectedC, cIndex, cMask);
                    long expectedEndFP = slice.GetFilePointer();
                    slice.Seek(startFP);
                    optimizedUtil.SplitInts(count, actualB, bShift, dec, bMask, actualC, cIndex, cMask);
                    AssertEquals(expectedEndFP, slice.GetFilePointer());
                    AssertArrayEquals(expectedB, actualB);
                    AssertArrayEquals(expectedC, actualC);
                }
            }
        }
    }
}
