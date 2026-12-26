using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Suggest.Fst;

public class TestBytesRefSorters : LuceneTestCase
{
    public virtual void TestExternalRefSorter()
    {
        Directory tempDir = NewDirectory();
        ExternalRefSorter s = new ExternalRefSorter(new OfflineSorter(tempDir, "temp"));
        Check(s);
        IOUtils.Dispose(s, tempDir);
    }

    public virtual void TestExternalRefSortersIteratorIsCloseable()
    {
        using (Directory tempDir = NewDirectory())
        using (ExternalRefSorter s = new ExternalRefSorter(new OfflineSorter(tempDir, "temp")))
        {
            AppendRandomSequences(s);

            // Sometimes iterate over a subset of the entries in the sequence iterator, then
            // close it before exhausting the iterator.
            using (ExternalRefSorter.ByteSequenceIterator it = s.GetIterator())
            {
                for (int i = 0; i < 5 && it.Next() != null; i++)
                {
                    // Empty.
                }
            }
        }
    }

    public virtual void TestInMemorySorter()
    {
        Check(new InMemorySorter(Comparator.NaturalOrder<BytesRef>()));
    }

    private void Check(IBytesRefSorter sorter)
    {
        AppendRandomSequences(sorter);

        // Create two iterators and check that they're aligned with each other.
        IBytesRefIterator i1 = sorter.GetIterator();
        IBytesRefIterator i2 = sorter.GetIterator();

        // Verify sorter contract.
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            sorter.Add(new BytesRef(new byte[1]));
        });

        while (true)
        {
            BytesRef spare1 = i1.Next();
            BytesRef spare2 = i2.Next();
            AssertEquals(spare1, spare2);
            if (spare1 == null)
            {
                break;
            }
        }
    }

    private void AppendRandomSequences(IBytesRefSorter sorter)
    {
        Random rnd = LuceneTestCase.NonAssertingRandom(LuceneTestCase.Random());
        for (int i = 0; i < RandomNumbers.RandomIntBetween(rnd, 10, 100); i++)
        {
            sorter.Add(new BytesRef(RandomBytes.RandomBytesOfLengthBetween(rnd, 1, 256)));
        }
    }
}
