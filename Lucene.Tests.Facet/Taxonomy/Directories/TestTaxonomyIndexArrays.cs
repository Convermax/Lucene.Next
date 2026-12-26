using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Facet.Taxonomy.Directories;

public class TestTaxonomyIndexArrays : LuceneTestCase
{
    private void CheckIntArraysEquals(TaxonomyIndexArrays.ChunkedIntArray expected, TaxonomyIndexArrays.ChunkedIntArray actual)
    {
        for (int i = 0; i < expected.values.Length - 1; i++)
        {
            AssertSame(expected.values[i], actual.values[i]);
        }

        int lastOldChunk = expected.values.Length - 1;
        for (int i = 0; i < expected.values[lastOldChunk].Length; i++)
        {
            AssertEquals(expected.values[lastOldChunk][i], actual.values[lastOldChunk][i]);
        }
    }

    private void CheckInvariants(TaxonomyIndexArrays oldArray, TaxonomyIndexArrays newArray)
    {
        TaxonomyIndexArrays.ChunkedIntArray oldParents = oldArray.Parents();
        TaxonomyIndexArrays.ChunkedIntArray newParents = newArray.Parents();
        CheckIntArraysEquals(oldParents, newParents);
        TaxonomyIndexArrays.ChunkedIntArray oldSiblings = oldArray.Siblings();
        TaxonomyIndexArrays.ChunkedIntArray newSiblings = newArray.Siblings();
        CheckIntArraysEquals(oldSiblings, newSiblings);
    }

    public virtual void TestRandom()
    {
        TaxonomyIndexArrays oldArray = new TaxonomyIndexArrays(new int[][] { new int[] { TaxonomyReader.InvalidOrdinal } });
        int numIterations = 100;
        int ordinal = 1;
        for (int i = 0; i < numIterations; i++)
        {
            int newOrdinal = ordinal + Random().NextInt(TaxonomyIndexArrays.ChunkSize);
            TaxonomyIndexArrays newArray = oldArray.Add(newOrdinal, ordinal);
            CheckInvariants(oldArray, newArray);
            ordinal = newOrdinal;
        }
    }

    public virtual void TestMultiplesOfChunkSize()
    {
        TaxonomyIndexArrays oldArray = new TaxonomyIndexArrays(new int[][] { new int[] { TaxonomyReader.InvalidOrdinal } });
        int numIterations = 20;
        int ordinal = TaxonomyIndexArrays.ChunkSize;
        for (int i = 0; i < numIterations; i++)
        {
            int newOrdinal = ordinal + TaxonomyIndexArrays.ChunkSize;
            TaxonomyIndexArrays newArray = oldArray.Add(newOrdinal, ordinal);
            CheckInvariants(oldArray, newArray);
            ordinal = newOrdinal;
        }
    }

    public virtual void TestConstructFromEmptyIndex()
    {
        Directory dir = NewDirectory();

        // Produce empty index
        new IndexWriter(dir, NewIndexWriterConfig()).Dispose();

        IndexReader reader = DirectoryReader.Open(dir);

        TaxonomyIndexArrays tia = new TaxonomyIndexArrays(reader);
        AssertEquals(0, tia.Parents().Length());

        tia = new TaxonomyIndexArrays(reader, tia);
        AssertEquals(0, tia.Parents().Length());

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestConstructFromIndex()
    {
        Directory dir = NewDirectory();
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        TaxonomyIndexArrays oldTia, newTia;
        TaxonomyIndexArrays.ChunkedIntArray oldParents, newParents;

        // Test 1
        // Add one category. The first TIA will have a non-zero length incomplete chunk.
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            oldTia = new TaxonomyIndexArrays(reader);
        }

        oldParents = oldTia.Parents();
        AssertEquals(2, oldParents.Length());
        AssertEquals(TaxonomyReader.InvalidOrdinal, oldParents.Get(0));
        AssertEquals(TaxonomyReader.RootOrdinal, oldParents.Get(1));

        // Test 2
        // Add enough categories to fill the first chunk.
        for (int i = 2; i < TaxonomyIndexArrays.ChunkSize; i++)
        {
            taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i)));
        }

        taxoWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            oldTia = new TaxonomyIndexArrays(reader);
        }

        oldParents = oldTia.Parents();
        AssertEquals(TaxonomyIndexArrays.ChunkSize, oldParents.Length());
        AssertEquals(TaxonomyReader.InvalidOrdinal, oldParents.Get(0));
        AssertEquals(TaxonomyReader.RootOrdinal, oldParents.Get(1));
        for (int i = 2; i < oldParents.Length(); i++)
        {
            AssertEquals(1, oldParents.Get(i));
        }

        // Test 3
        // Both TIAs have the same parents and siblings arrays.
        oldTia.Children(); // Initializes children
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            newTia = new TaxonomyIndexArrays(reader, oldTia);
        }

        CheckInvariants(oldTia, newTia);

        // Test 4
        // Add one more category, which will start a new chunk on the new TIA.
        taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(TaxonomyIndexArrays.ChunkSize)));
        taxoWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            newTia = new TaxonomyIndexArrays(reader, oldTia);
        }

        newParents = newTia.Parents();
        AssertEquals(1 + TaxonomyIndexArrays.ChunkSize, newParents.Length());
        AssertEquals(TaxonomyReader.InvalidOrdinal, newParents.Get(0));
        AssertEquals(TaxonomyReader.RootOrdinal, newParents.Get(1));
        for (int i = 2; i < newParents.Length(); i++)
        {
            AssertEquals(1, newParents.Get(i));
        }

        // Test 5
        // Fill the second chunk of the new TIA.
        for (int i = 1; i < TaxonomyIndexArrays.ChunkSize; i++)
        {
            taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i + TaxonomyIndexArrays.ChunkSize)));
        }

        taxoWriter.Commit();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            newTia = new TaxonomyIndexArrays(reader, oldTia);
        }

        newParents = newTia.Parents();
        AssertEquals(2 * TaxonomyIndexArrays.ChunkSize, newParents.Length());
        AssertEquals(TaxonomyReader.InvalidOrdinal, newParents.Get(0));
        AssertEquals(TaxonomyReader.RootOrdinal, newParents.Get(1));
        for (int i = 2; i < newParents.Length(); i++)
        {
            AssertEquals(1, newParents.Get(i));
        }

        taxoWriter.Dispose();
        dir.Dispose();
    }

    public virtual void TestRefresh()
    {
        Directory dir = NewDirectory();

        // Write two chunks worth of ordinals whose parents are ordinals 1 or 2
        ITaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        taxoWriter.AddCategory(new FacetLabel("a")); // ordinal 1
        taxoWriter.AddCategory(new FacetLabel("b")); // ordinal 2
        for (int i = 0; i < 2 * TaxonomyIndexArrays.ChunkSize; i++)
        {
            if (i % 2 == 0)
            {
                taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i)));
            }
            else
            {
                taxoWriter.AddCategory(new FacetLabel("b", JavaText.Format(i)));
            }
        }

        taxoWriter.Commit();

        // Initialize old taxonomy arrays
        IndexReader reader = DirectoryReader.Open(dir);
        TaxonomyIndexArrays oldTia = new TaxonomyIndexArrays(reader);
        reader.Dispose();
        oldTia.Children(); // Init the children

        // Write one more batch of ordinals whose parents are ordinals 1 or 2 again.
        for (int i = 2 * TaxonomyIndexArrays.ChunkSize; i < 3 * TaxonomyIndexArrays.ChunkSize; i++)
        {
            if (i % 2 == 0)
            {
                taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i)));
            }
            else
            {
                taxoWriter.AddCategory(new FacetLabel("b", JavaText.Format(i)));
            }
        }

        taxoWriter.Dispose();

        // Initialize new taxonomy arrays
        reader = DirectoryReader.Open(dir);
        TaxonomyIndexArrays newTia = new TaxonomyIndexArrays(reader, oldTia);
        reader.Dispose();

        // Parents and siblings are unchanged in the old range, children will have changed
        CheckInvariants(oldTia, newTia);

        TaxonomyIndexArrays.ChunkedIntArray oldChildren = oldTia.Children();
        TaxonomyIndexArrays.ChunkedIntArray newChildren = newTia.Children();

        // The first chunk had to be reallocated to rewrite the value for ordinals 1 and 2
        AssertNotSame(oldChildren.values[0], newChildren.values[0]);
        // The second chunk could stay the same, since none of these ordinals have children
        AssertSame(oldChildren.values[1], newChildren.values[1]);
        // The third chunk had to be reallocated to grow
        AssertNotSame(oldChildren.values[2], newChildren.values[2]);

        // Check contents of the first chunk
        for (int i = 0; i < TaxonomyIndexArrays.ChunkSize; i++)
        {
            if (i == 1 || i == 2)
            {
                AssertNotEquals(oldChildren.values[0][i], newChildren.values[0][i]);
            }
            else
            {
                AssertEquals(oldChildren.values[0][i], newChildren.values[0][i]);
            }
        }
        // Check contents of the third chunk
        for (int i = 0; i < oldChildren.values[2].Length; i++)
        {
            AssertEquals(oldChildren.values[2][i], newChildren.values[2][i]);
        }

        dir.Dispose();
    }
}
