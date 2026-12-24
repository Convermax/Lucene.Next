namespace Lucene.Index;

[Nightly]
[SuppressCodecs("Direct")]
public class TestDuelingCodecsAtNight : TestDuelingCodecs
{
    // use a big number of documents
    public virtual void TestBigEquals()
    {
        int numdocs = AtLeast(2000);
        CreateRandomIndex(numdocs, leftWriter, seed);
        CreateRandomIndex(numdocs, rightWriter, seed);
        leftReader = leftWriter.GetReader();
        rightReader = rightWriter.GetReader();
        AssertReaderEquals(info, leftReader, rightReader);
    }
}
