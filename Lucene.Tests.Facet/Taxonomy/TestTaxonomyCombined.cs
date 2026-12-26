using System.Text;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestTaxonomyCombined : FacetTestCase
{
    /// <summary>
    /// The following categories will be added to the taxonomy by fillTaxonomy(), and tested by all
    /// tests below:
    /// </summary>
    private static readonly string[][] categories = new string[][] { new string[] { "Author", "Tom Clancy" }, new string[] { "Author", "Richard Dawkins" }, new string[] { "Author", "Richard Adams" }, new string[] { "Price", "10", "11" }, new string[] { "Price", "10", "12" }, new string[] { "Price", "20", "27" }, new string[] { "Date", "2006", "05" }, new string[] { "Date", "2005" }, new string[] { "Date", "2006" }, new string[] { "Subject", "Nonfiction", "Children", "Animals" }, new string[] { "Author", "Stephen Jay Gould" }, new string[] { "Author", "\u05e0\u05d3\u05d1\u3042\u0628" } };

    /// <summary>
    /// When adding the above categories with TaxonomyWriter.addCategory(), the following paths are
    /// expected to be returned: (note that currently the full path is not returned, and therefore not
    /// tested - rather, just the last component, the ordinal, is returned and tested.
    /// </summary>
    private static readonly int[][] expectedPaths = new int[][] { new int[] { 1, 2 }, new int[] { 1, 3 }, new int[] { 1, 4 }, new int[] { 5, 6, 7 }, new int[] { 5, 6, 8 }, new int[] { 5, 9, 10 }, new int[] { 11, 12, 13 }, new int[] { 11, 14 }, new int[] { 11, 12 }, new int[] { 15, 16, 17, 18 }, new int[] { 1, 19 }, new int[] { 1, 20 } };

    /// <summary>
    /// The taxonomy index is expected to then contain the following generated categories, with
    /// increasing ordinals (note how parent categories are be added automatically when subcategories
    /// are added).
    /// </summary>
    private static readonly string[][] expectedCategories = new string[][] { new string[] { }, /* the root category */ new[] { "Author" }, new string[] { "Author", "Tom Clancy" }, new string[] { "Author", "Richard Dawkins" }, new string[] { "Author", "Richard Adams" }, new string[] { "Price" }, new string[] { "Price", "10" }, new string[] { "Price", "10", "11" }, new string[] { "Price", "10", "12" }, new string[] { "Price", "20" }, new string[] { "Price", "20", "27" }, new string[] { "Date" }, new string[] { "Date", "2006" }, new string[] { "Date", "2006", "05" }, new string[] { "Date", "2005" }, new string[] { "Subject" }, new string[] { "Subject", "Nonfiction" }, new string[] { "Subject", "Nonfiction", "Children" }, new string[] { "Subject", "Nonfiction", "Children", "Animals" }, new string[] { "Author", "Stephen Jay Gould" }, new string[] { "Author", "\u05e0\u05d3\u05d1\u3042\u0628" } };

    /// <summary>
    /// fillTaxonomy adds the categories in the categories[] array, and asserts that the additions
    /// return exactly the ordinals (in the past - paths) specified in expectedPaths[]. Note that this
    /// assumes that fillTaxonomy() is called on an empty taxonomy index. Calling it after something
    /// else was already added to the taxonomy index will surely have this method fail.
    /// </summary>
    public static void FillTaxonomy(ITaxonomyWriter tw)
    {
        for (int i = 0; i < categories.Length; i++)
        {
            int ordinal = tw.AddCategory(new FacetLabel(categories[i]));
            int expectedOrdinal = expectedPaths[i][expectedPaths[i].Length - 1];
            if (ordinal != expectedOrdinal)
            {
                Fail("For category " + Showcat(categories[i]) + " expected ordinal " + expectedOrdinal + ", but got " + ordinal);
            }
        }
    }

    public static string Showcat(string[] path)
    {
        if (path == null)
        {
            return "<null>";
        }

        if (path.Length == 0)
        {
            return "<empty>";
        }

        if (path.Length == 1 && path[0].Length == 0)
        {
            return "<\"\">";
        }

        StringBuilder sb = new StringBuilder(path[0]);
        for (int i = 1; i < path.Length; i++)
        {
            sb.Append('/');
            sb.Append(path[i]);
        }

        return sb.ToString();
    }

    private string Showcat(FacetLabel path)
    {
        if (path == null)
        {
            return "<null>";
        }

        if (path.Length == 0)
        {
            return "<empty>";
        }

        return "<" + path + ">";
    }

    /// <summary>
    /// Basic tests for TaxonomyWriter. Basically, we test that IndexWriter.addCategory works, i.e.
    /// returns the expected ordinals (this is tested by calling the fillTaxonomy() method above). We
    /// do not test here that after writing the index can be read - this will be done in more tests
    /// below.
    /// </summary>
    public virtual void TestWriter()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        // Also check TaxonomyWriter.getSize() - see that the taxonomy's size
        // is what we expect it to be.
        AssertEquals(expectedCategories.Length, tw.Size);
        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// testWriterTwice is exactly like testWriter, except that after adding all the categories, we add
    /// them again, and see that we get the same old ids again - not new categories.
    /// </summary>
    public virtual void TestWriterTwice()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        // run fillTaxonomy again - this will try to add the same categories
        // again, and check that we see the same ordinal paths again, not
        // different ones.
        FillTaxonomy(tw);
        // Let's check the number of categories again, to see that no
        // extraneous categories were created:
        AssertEquals(expectedCategories.Length, tw.Size);
        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// testWriterTwice2 is similar to testWriterTwice, except that the index is closed and reopened
    /// before attempting to write to it the same categories again. While testWriterTwice can get along
    /// with writing and reading correctly just to the cache, testWriterTwice2 checks also the actual
    /// disk read part of the writer:
    /// </summary>
    public virtual void TestWriterTwice2()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        tw = new DirectoryTaxonomyWriter(indexDir);
        // run fillTaxonomy again - this will try to add the same categories
        // again, and check that we see the same ordinals again, not different
        // ones, and that the number of categories hasn't grown by the new
        // additions
        FillTaxonomy(tw);
        AssertEquals(expectedCategories.Length, tw.Size);
        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// testWriterTwice3 is yet another test which tests creating a taxonomy in two separate writing
    /// sessions. This test used to fail because of a bug involving commit(), explained below, and now
    /// should succeed.
    /// </summary>
    public virtual void TestWriterTwice3()
    {
        Directory indexDir = NewDirectory();
        // First, create and fill the taxonomy
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        // Now, open the same taxonomy and add the same categories again.
        // After a few categories, the LuceneTaxonomyWriter implementation
        // will stop looking for each category on disk, and rather read them
        // all into memory and close its reader. The bug was that it closed
        // the reader, but forgot that it did (because it didn't set the reader
        // reference to null).
        tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        // Add one new category, just to make commit() do something:
        tw.AddCategory(new FacetLabel("hi"));
        // Do a commit(). Here was a bug - if tw had a reader open, it should
        // be reopened after the commit. However, in our case the reader should
        // not be open (as explained above) but because it was not set to null,
        // we forgot that, tried to reopen it, and got an AlreadyClosedException.
        tw.Commit();
        AssertEquals(expectedCategories.Length + 1, tw.Size);
        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// Another set of tests for the writer, which don't use an array and try to distill the different
    /// cases, and therefore may be more helpful for debugging a problem than testWriter() which is
    /// hard to know why or where it failed.
    /// </summary>
    public virtual void TestWriterSimpler()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        AssertEquals(1, tw.Size); // the root only
        // Test that adding a new top-level category works
        AssertEquals(1, tw.AddCategory(new FacetLabel("a")));
        AssertEquals(2, tw.Size);
        // Test that adding the same category again is noticed, and the
        // same ordinal (and not a new one) is returned.
        AssertEquals(1, tw.AddCategory(new FacetLabel("a")));
        AssertEquals(2, tw.Size);
        // Test that adding another top-level category returns a new ordinal,
        // not the same one
        AssertEquals(2, tw.AddCategory(new FacetLabel("b")));
        AssertEquals(3, tw.Size);
        // Test that adding a category inside one of the above adds just one
        // new ordinal:
        AssertEquals(3, tw.AddCategory(new FacetLabel("a", "c")));
        AssertEquals(4, tw.Size);
        // Test that adding the same second-level category doesn't do anything:
        AssertEquals(3, tw.AddCategory(new FacetLabel("a", "c")));
        AssertEquals(4, tw.Size);
        // Test that adding a second-level category with two new components
        // indeed adds two categories
        AssertEquals(5, tw.AddCategory(new FacetLabel("d", "e")));
        AssertEquals(6, tw.Size);
        // Verify that the parents were added above in the order we expected
        AssertEquals(4, tw.AddCategory(new FacetLabel("d")));
        // Similar, but inside a category that already exists:
        AssertEquals(7, tw.AddCategory(new FacetLabel("b", "d", "e")));
        AssertEquals(8, tw.Size);
        // And now inside two levels of categories that already exist:
        AssertEquals(8, tw.AddCategory(new FacetLabel("b", "d", "f")));
        AssertEquals(9, tw.Size);

        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// Test writing an empty index, and seeing that a reader finds in it the root category, and only
    /// it. We check all the methods on that root category return the expected results.
    /// </summary>
    public virtual void TestRootOnly()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        // right after opening the index, it should already contain the
        // root, so have size 1:
        AssertEquals(1, tw.Size);
        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        AssertEquals(1, tr.Size);
        AssertEquals(0, tr.GetPath(0).Length);
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.ParallelTaxonomyArrays.Parents().Get(0));
        AssertEquals(0, tr.GetOrdinal(new FacetLabel()));
        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// The following test is exactly the same as testRootOnly, except we do not close the writer
    /// before opening the reader. We want to see that the root is visible to the reader not only after
    /// the writer is closed, but immediately after it is created.
    /// </summary>
    public virtual void TestRootOnly2()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        tw.Commit();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        AssertEquals(1, tr.Size);
        AssertEquals(0, tr.GetPath(0).Length);
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.ParallelTaxonomyArrays.Parents().Get(0));
        AssertEquals(0, tr.GetOrdinal(new FacetLabel()));
        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// Basic tests for TaxonomyReader's category &lt;=&gt; ordinal transformations (getSize(),
    /// getCategory() and getOrdinal()). We test that after writing the index, it can be read and all
    /// the categories and ordinals are there just as we expected them to be.
    /// </summary>
    public virtual void TestReaderBasic()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        // test TaxonomyReader.getSize():
        AssertEquals(expectedCategories.Length, tr.Size);

        // test round trips of ordinal => category => ordinal
        for (int i = 0; i < tr.Size; i++)
        {
            AssertEquals(i, tr.GetOrdinal(tr.GetPath(i)));
        }

        // test TaxonomyReader.getCategory():
        for (int i = 1; i < tr.Size; i++)
        {
            FacetLabel expectedCategory = new FacetLabel(expectedCategories[i]);
            FacetLabel category = tr.GetPath(i);
            if (!expectedCategory.Equals(category))
            {
                Fail("For ordinal " + i + " expected category " + Showcat(expectedCategory) + ", but got " + Showcat(category));
            }
        }
        //  (also test invalid ordinals:)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => tr.GetPath(-1));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => tr.GetPath(tr.Size));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => tr.GetPath(TaxonomyReader.InvalidOrdinal));

        // test TaxonomyReader.getOrdinal():
        for (int i = 1; i < expectedCategories.Length; i++)
        {
            int expectedOrdinal = i;
            int ordinal = tr.GetOrdinal(new FacetLabel(expectedCategories[i]));
            if (expectedOrdinal != ordinal)
            {
                Fail("For category " + Showcat(expectedCategories[i]) + " expected ordinal " + expectedOrdinal + ", but got " + ordinal);
            }
        }
        // (also test invalid categories:)
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(new FacetLabel("non-existent")));
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(new FacetLabel("Author", "Jules Verne")));

        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// <para>
    /// Tests for TaxonomyReader's getParent() method. We check it by comparing its results to those we
    /// could have gotten by looking at the category string paths (where the parentage is obvious).
    /// Note that after testReaderBasic(), we already know we can trust the ordinal &lt;=&gt; category
    /// conversions.
    /// </para>
    /// <para>
    /// Note: At the moment, the parent methods in the reader are deprecated, but this does not mean
    /// they should not be tested! Until they are removed (*if* they are removed), these tests should
    /// remain to see that they still work correctly.
    /// </para>
    /// </summary>
    public virtual void TestReaderParent()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        // check that the parent of the root ordinal is the invalid ordinal:
        ParallelTaxonomyArrays.IntArray parents = tr.ParallelTaxonomyArrays.Parents();
        AssertEquals(TaxonomyReader.InvalidOrdinal, parents.Get(0));

        // check parent of non-root ordinals:
        for (int ordinal = 1; ordinal < tr.Size; ordinal++)
        {
            FacetLabel me = tr.GetPath(ordinal);
            int parentOrdinal = parents.Get(ordinal);
            FacetLabel parent = tr.GetPath(parentOrdinal);
            if (parent == null)
            {
                Fail("Parent of " + ordinal + " is " + parentOrdinal + ", but this is not a valid category.");
            }
            // verify that the parent is indeed my parent, according to the strings
            if (!me.Subpath(me.Length - 1).Equals(parent))
            {
                Fail("Got parent " + parentOrdinal + " for ordinal " + ordinal + " but categories are " + Showcat(parent) + " and " + Showcat(me) + " respectively.");
            }
        }

        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// <para>
    /// Tests for TaxonomyWriter's getParent() method. We check it by comparing its results to those we
    /// could have gotten by looking at the category string paths using a TaxonomyReader (where the
    /// parentage is obvious). Note that after testReaderBasic(), we already know we can trust the
    /// ordinal &lt;=&gt; category conversions from TaxonomyReader.
    /// </para>
    /// <para>
    /// The difference between testWriterParent1 and testWriterParent2 is that the former closes the
    /// taxonomy writer before reopening it, while the latter does not.
    /// </para>
    /// <para>
    /// This test code is virtually identical to that of testReaderParent().
    /// </para>
    /// </summary>
    public virtual void TestWriterParent1()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        tw = new DirectoryTaxonomyWriter(indexDir);
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        CheckWriterParent(tr, tw);

        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    public virtual void TestWriterParent2()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Commit();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        CheckWriterParent(tr, tw);

        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    private void CheckWriterParent(TaxonomyReader tr, ITaxonomyWriter tw)
    {
        // check that the parent of the root ordinal is the invalid ordinal:
        AssertEquals(TaxonomyReader.InvalidOrdinal, tw.GetParent(0));

        // check parent of non-root ordinals:
        for (int ordinal = 1; ordinal < tr.Size; ordinal++)
        {
            FacetLabel me = tr.GetPath(ordinal);
            int parentOrdinal = tw.GetParent(ordinal);
            FacetLabel parent = tr.GetPath(parentOrdinal);
            if (parent == null)
            {
                Fail("Parent of " + ordinal + " is " + parentOrdinal + ", but this is not a valid category.");
            }
            // verify that the parent is indeed my parent, according to the
            // strings
            if (!me.Subpath(me.Length - 1).Equals(parent))
            {
                Fail("Got parent " + parentOrdinal + " for ordinal " + ordinal + " but categories are " + Showcat(parent) + " and " + Showcat(me) + " respectively.");
            }
        }

        // check parent of of invalid ordinals:
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), () => tw.GetParent(-1));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), () => tw.GetParent(TaxonomyReader.InvalidOrdinal));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), () => tw.GetParent(tr.Size));
    }

    /// <summary>
    /// Test TaxonomyReader's child browsing method, getChildrenArrays() This only tests for
    /// correctness of the data on one example - we have below further tests on data refresh etc.
    /// </summary>
    public virtual void TestChildrenArrays()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        ParallelTaxonomyArrays ca = tr.ParallelTaxonomyArrays;
        ParallelTaxonomyArrays.IntArray youngestChildArray = ca.Children();
        AssertEquals(tr.Size, youngestChildArray.Length());
        ParallelTaxonomyArrays.IntArray olderSiblingArray = ca.Siblings();
        AssertEquals(tr.Size, olderSiblingArray.Length());
        for (int i = 0; i < expectedCategories.Length; i++)
        {
            // find expected children by looking at all expectedCategories
            // for children
            List<int> expectedChildren = new List<int>();
            for (int j = expectedCategories.Length - 1; j >= 0; j--)
            {
                if (expectedCategories[j].Length != expectedCategories[i].Length + 1)
                {
                    continue; // not longer by 1, so can't be a child
                }

                bool ischild = true;
                for (int k = 0; k < expectedCategories[i].Length; k++)
                {
                    if (!expectedCategories[j][k].Equals(expectedCategories[i][k]))
                    {
                        ischild = false;
                        break;
                    }
                }

                if (ischild)
                {
                    expectedChildren.Add(j);
                }
            }
            // check that children and expectedChildren are the same, with the
            // correct reverse (youngest to oldest) order:
            if (expectedChildren.Count == 0)
            {
                AssertEquals(TaxonomyReader.InvalidOrdinal, youngestChildArray.Get(i));
            }
            else
            {
                int child = youngestChildArray.Get(i);
                AssertEquals(expectedChildren[0], child);
                for (int j = 1; j < expectedChildren.Count; j++)
                {
                    child = olderSiblingArray.Get(child);
                    AssertEquals(expectedChildren[j], child);
                    // if child is INVALID_ORDINAL we should stop, but
                    // assertEquals would fail in this case anyway.
                }
                // When we're done comparing, olderSiblingArray should now point
                // to INVALID_ORDINAL, saying there are no more children. If it
                // doesn't, we found too many children...
                AssertEquals(-1, olderSiblingArray.Get(child));
            }
        }

        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// Similar to testChildrenArrays, except rather than look at expected results, we test for several
    /// "invariants" that the results should uphold, e.g., that a child of a category indeed has this
    /// category as its parent. This sort of test can more easily be extended to larger example
    /// taxonomies, because we do not need to build the expected list of categories like we did in the
    /// above test.
    /// </summary>
    public virtual void TestChildrenArraysInvariants()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        ParallelTaxonomyArrays ca = tr.ParallelTaxonomyArrays;
        ParallelTaxonomyArrays.IntArray children = ca.Children();
        AssertEquals(tr.Size, children.Length());
        ParallelTaxonomyArrays.IntArray olderSiblingArray = ca.Siblings();
        AssertEquals(tr.Size, olderSiblingArray.Length());

        // test that the "youngest child" of every category is indeed a child:
        ParallelTaxonomyArrays.IntArray parents = tr.ParallelTaxonomyArrays.Parents();
        for (int i = 0; i < tr.Size; i++)
        {
            int youngestChild = children.Get(i);
            if (youngestChild != TaxonomyReader.InvalidOrdinal)
            {
                AssertEquals(i, parents.Get(youngestChild));
            }
        }

        // test that the "older sibling" of every category is indeed older (lower)
        // (it can also be INVALID_ORDINAL, which is lower than any ordinal)
        for (int i = 0; i < tr.Size; i++)
        {
            AssertTrue("olderSiblingArray[" + i + "] should be <" + i, olderSiblingArray.Get(i) < i);
        }

        // test that the "older sibling" of every category is indeed a sibling
        // (they share the same parent)
        for (int i = 0; i < tr.Size; i++)
        {
            int sibling = olderSiblingArray.Get(i);
            if (sibling == TaxonomyReader.InvalidOrdinal)
            {
                continue;
            }

            AssertEquals(parents.Get(i), parents.Get(sibling));
        }

        // And now for slightly more complex (and less "invariant-like"...)
        // tests:

        // test that the "youngest child" is indeed the youngest (so we don't
        // miss the first children in the chain)
        for (int i = 0; i < tr.Size; i++)
        {
            // Find the really youngest child:
            int j;
            for (j = tr.Size - 1; j > i; j--)
            {
                if (parents.Get(j) == i)
                {
                    break; // found youngest child
                }
            }

            if (j == i)
            { // no child found
                j = TaxonomyReader.InvalidOrdinal;
            }

            AssertEquals(j, children.Get(i));
        }

        // test that the "older sibling" is indeed the least oldest one - and
        // not a too old one or -1 (so we didn't miss some children in the
        // middle or the end of the chain).
        for (int i = 0; i < tr.Size; i++)
        {
            // Find the youngest older sibling:
            int j;
            for (j = i - 1; j >= 0; j--)
            {
                if (parents.Get(j) == parents.Get(i))
                {
                    break; // found youngest older sibling
                }
            }

            if (j < 0)
            { // no sibling found
                j = TaxonomyReader.InvalidOrdinal;
            }

            AssertEquals(j, olderSiblingArray.Get(i));
        }

        tr.Dispose();
        indexDir.Dispose();
    }

    private static void AssertArrayEquals(int[] expected, ParallelTaxonomyArrays.IntArray actual)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(expected[i], actual.Get(i));
        }
    }

    /// <summary>
    /// Test how getChildrenArrays() deals with the taxonomy's growth:
    /// </summary>
    public virtual void TestChildrenArraysGrowth()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        tw.AddCategory(new FacetLabel("hi", "there"));
        tw.Commit();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        ParallelTaxonomyArrays ca = tr.ParallelTaxonomyArrays;
        AssertEquals(3, tr.Size);
        AssertEquals(3, ca.Siblings().Length());
        AssertEquals(3, ca.Children().Length());
        AssertArrayEquals(new int[] { 1, 2, -1 }, ca.Children());
        AssertArrayEquals(new int[] { -1, -1, -1 }, ca.Siblings());
        tw.AddCategory(new FacetLabel("hi", "ho"));
        tw.AddCategory(new FacetLabel("hello"));
        tw.Commit();
        // Before refresh, nothing changed..
        ParallelTaxonomyArrays newca = tr.ParallelTaxonomyArrays;
        AssertSame(newca, ca); // we got exactly the same object
        AssertEquals(3, tr.Size);
        AssertEquals(3, ca.Siblings().Length());
        AssertEquals(3, ca.Children().Length());
        // After the refresh, things change:
        TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(tr);
        AssertNotNull(newtr);
        tr.Dispose();
        tr = newtr;
        ca = tr.ParallelTaxonomyArrays;
        AssertEquals(5, tr.Size);
        AssertEquals(5, ca.Siblings().Length());
        AssertEquals(5, ca.Children().Length());
        AssertArrayEquals(new int[] { 4, 3, -1, -1, -1 }, ca.Children());
        AssertArrayEquals(new int[] { -1, -1, -1, 2, 1 }, ca.Siblings());
        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    // Test that getParentArrays is valid when retrieved during refresh
    public virtual void TestTaxonomyReaderRefreshRaces()
    {
        // compute base child arrays - after first chunk, and after the other
        Directory indexDirBase = NewDirectory();
        ITaxonomyWriter twBase = new DirectoryTaxonomyWriter(indexDirBase);
        twBase.AddCategory(new FacetLabel("a", "0"));
        FacetLabel abPath = new FacetLabel("a", "b");
        twBase.AddCategory(abPath);
        twBase.Commit();
        TaxonomyReader trBase = new DirectoryTaxonomyReader(indexDirBase);
        ParallelTaxonomyArrays ca1 = trBase.ParallelTaxonomyArrays;
        int abOrd = trBase.GetOrdinal(abPath);
        int abYoungChildBase1 = ca1.Children().Get(abOrd);
        int numCategories = AtLeast(200);
        for (int i = 0; i < numCategories; i++)
        {
            twBase.AddCategory(new FacetLabel("a", "b", JavaText.Format(i)));
        }

        twBase.Dispose();

        TaxonomyReader newTaxoReader = TaxonomyReader.OpenIfChanged(trBase);
        AssertNotNull(newTaxoReader);
        trBase.Dispose();
        trBase = newTaxoReader;
        ParallelTaxonomyArrays ca2 = trBase.ParallelTaxonomyArrays;
        int abYoungChildBase2 = ca2.Children().Get(abOrd);

        int numRetries = AtLeast(3);
        for (int retry = 0; retry < numRetries; retry++)
        {
            AssertConsistentYoungestChild(abPath, abOrd, abYoungChildBase1, abYoungChildBase2, retry, numCategories);
        }

        trBase.Dispose();
        indexDirBase.Dispose();
    }

    [SuppressForbidden(reason: "Thread sleep")]
    private void AssertConsistentYoungestChild(FacetLabel abPath, int abOrd, int abYoungChildBase1, int abYoungChildBase2, int retry, int numCategories)
    {
        SlowDirectory indexDir = new SlowDirectory(-1, null); // no slowness for initialization
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        tw.AddCategory(new FacetLabel("a", "0"));
        tw.AddCategory(abPath);
        tw.Commit();
        DirectoryTaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        for (int i = 0; i < numCategories; i++)
        {
            FacetLabel cp = new FacetLabel("a", "b", JavaText.Format(i));
            tw.AddCategory(cp);
            AssertEquals("Ordinal of " + cp + " must be invalid until Taxonomy Reader was refreshed", TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(cp));
        }

        tw.Dispose();
        AtomicBoolean stop = new AtomicBoolean(false);
        Exception[] error = new Exception[] { null };
        int[] retrieval = new int[] { 0 };

        ThreadWrapper thread = new AnonymousThread(stop, tr, error, abOrd, abPath, abYoungChildBase1, abYoungChildBase2, retry, retrieval);
        thread.Start();

        indexDir.SetSleepMillis(1); // some delay for refresh
        TaxonomyReader newTaxoReader = TaxonomyReader.OpenIfChanged(tr);
        if (newTaxoReader != null)
        {
            newTaxoReader.Dispose();
        }

        stop.Set(true);
        thread.Join();
        AssertNull("Unexpected exception at retry " + retry + " retrieval " + retrieval[0] + ": \n" + StackTraceStr(error[0]), error[0]);

        tr.Dispose();
    }

    private sealed class AnonymousThread(AtomicBoolean stop, DirectoryTaxonomyReader tr, Exception[] error, int abOrd, FacetLabel abPath, int abYoungChildBase1, int abYoungChildBase2, int retry, int[] retrieval) : ThreadWrapper("Child Arrays Verifier")
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public override void Run()
        {
            SetPriority(ThreadPriority.AboveNormal);
            try
            {
                while (!stop.Get())
                {
                    int lastOrd = tr.ParallelTaxonomyArrays.Parents().Length() - 1;
                    AssertNotNull("path of last-ord " + lastOrd + " is not found!", tr.GetPath(lastOrd));
                    AssertChildrenArrays(tr.ParallelTaxonomyArrays, retry, retrieval[0]++);
                    Sleep(10); // don't starve refresh()'s CPU, which sleeps every 50 bytes for 1 ms
                }
            }
            catch (Exception e)
            {
                error[0] = e;
                stop.Set(true);
            }
        }

        private void AssertChildrenArrays(ParallelTaxonomyArrays ca, int retry, int retrieval)
        {
            int abYoungChild = ca.Children().Get(abOrd);
            AssertTrue("Retry " + retry + ": retrieval: " + retrieval + ": wrong youngest child for category " + abPath + " (ord=" + abOrd + ") - must be either " + abYoungChildBase1 + " or " + abYoungChildBase2 + " but was: " + abYoungChild, abYoungChildBase1 == abYoungChild || abYoungChildBase2 == ca.Children().Get(abOrd));
        }
    }

    /// <summary>
    /// Grab the stack trace into a string since the exception was thrown in a thread and we want the
    /// assert outside the thread to show the stack trace in case of failure.
    /// </summary>
    private string StackTraceStr(Exception error)
    {
        if (error == null)
        {
            return "";
        }

        return error.StackTrace ?? error.ToString();
    }

    /// <summary>
    /// <para>
    /// Test that if separate reader and writer objects are opened, new categories written into the
    /// writer are available to a reader only after a commit(). Note that this test obviously doesn't
    /// cover all the different concurrency scenarios, all different methods, and so on. We may want to
    /// write more tests of this sort.
    /// </para>
    /// <para>
    /// This test simulates what would happen when there are two separate processes, one doing
    /// indexing, and the other searching, and each opens its own object (with obviously no connection
    /// between the objects) using the same disk files. Note, though, that this test does not test what
    /// happens when the two processes do their actual work at exactly the same time. It also doesn't
    /// test multi-threading.
    /// </para>
    /// </summary>
    public virtual void TestSeparateReaderAndWriter()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        tw.Commit();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        AssertEquals(1, tr.Size); // the empty taxonomy has size 1 (the root)
        tw.AddCategory(new FacetLabel("Author"));
        AssertEquals(1, tr.Size); // still root only...
        AssertNull(TaxonomyReader.OpenIfChanged(tr)); // this is not enough, because tw.commit() hasn't been done yet
        AssertEquals(1, tr.Size); // still root only...
        tw.Commit();
        AssertEquals(1, tr.Size); // still root only...
        TaxonomyReader newTaxoReader = TaxonomyReader.OpenIfChanged(tr);
        AssertNotNull(newTaxoReader);
        tr.Dispose();
        tr = newTaxoReader;

        int author = 1;
        try
        {
            AssertEquals(TaxonomyReader.RootOrdinal, tr.ParallelTaxonomyArrays.Parents().Get(author));
            // ok
        }
        catch (IndexOutOfRangeException)
        {
            Fail("After category addition, commit() and refresh(), getParent for " + author + " should NOT throw exception");
        }

        AssertEquals(2, tr.Size); // finally, see there are two categories

        // now, add another category, and verify that after commit and refresh
        // the parent of this category is correct (this requires the reader
        // to correctly update its prefetched parent vector), and that the
        // old information also wasn't ruined:
        tw.AddCategory(new FacetLabel("Author", "Richard Dawkins"));
        int dawkins = 2;
        tw.Commit();
        newTaxoReader = TaxonomyReader.OpenIfChanged(tr);
        AssertNotNull(newTaxoReader);
        tr.Dispose();
        tr = newTaxoReader;
        ParallelTaxonomyArrays.IntArray parents = tr.ParallelTaxonomyArrays.Parents();
        AssertEquals(author, parents.Get(dawkins));
        AssertEquals(TaxonomyReader.RootOrdinal, parents.Get(author));
        AssertEquals(TaxonomyReader.InvalidOrdinal, parents.Get(TaxonomyReader.RootOrdinal));
        AssertEquals(3, tr.Size);
        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    public virtual void TestSeparateReaderAndWriter2()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        tw.Commit();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);

        // Test getOrdinal():
        FacetLabel author = new FacetLabel("Author");

        AssertEquals(1, tr.Size); // the empty taxonomy has size 1 (the root)
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(author));
        tw.AddCategory(author);
        // before commit and refresh, no change:
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(author));
        AssertEquals(1, tr.Size); // still root only...
        AssertNull(TaxonomyReader.OpenIfChanged(tr)); // this is not enough, because tw.commit() hasn't been done yet
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(author));
        AssertEquals(1, tr.Size); // still root only...
        tw.Commit();
        // still not enough before refresh:
        AssertEquals(TaxonomyReader.InvalidOrdinal, tr.GetOrdinal(author));
        AssertEquals(1, tr.Size); // still root only...
        TaxonomyReader newTaxoReader = TaxonomyReader.OpenIfChanged(tr);
        AssertNotNull(newTaxoReader);
        tr.Dispose();
        tr = newTaxoReader;
        AssertEquals(1, tr.GetOrdinal(author));
        AssertEquals(2, tr.Size);
        tw.Dispose();
        tr.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// fillTaxonomyCheckPaths adds the categories in the categories[] array, and asserts that the
    /// additions return exactly paths specified in expectedPaths[]. This is the same add
    /// fillTaxonomy() but also checks the correctness of getParent(), not just addCategory(). Note
    /// that this assumes that fillTaxonomyCheckPaths() is called on an empty taxonomy index. Calling
    /// it after something else was already added to the taxonomy index will surely have this method
    /// fail.
    /// </summary>
    public static void FillTaxonomyCheckPaths(ITaxonomyWriter tw)
    {
        for (int i = 0; i < categories.Length; i++)
        {
            int ordinal = tw.AddCategory(new FacetLabel(categories[i]));
            int expectedOrdinal = expectedPaths[i][expectedPaths[i].Length - 1];
            if (ordinal != expectedOrdinal)
            {
                Fail("For category " + Showcat(categories[i]) + " expected ordinal " + expectedOrdinal + ", but got " + ordinal);
            }

            for (int j = expectedPaths[i].Length - 2; j >= 0; j--)
            {
                ordinal = tw.GetParent(ordinal);
                expectedOrdinal = expectedPaths[i][j];
                if (ordinal != expectedOrdinal)
                {
                    Fail("For category " + Showcat(categories[i]) + " expected ancestor level " + (expectedPaths[i].Length - 1 - j) + " was " + expectedOrdinal + ", but got " + ordinal);
                }
            }
        }
    }

    // After fillTaxonomy returned successfully, checkPaths() checks that
    // the getParent() calls return as expected, from the table
    public static void CheckPaths(ITaxonomyWriter tw)
    {
        for (int i = 0; i < categories.Length; i++)
        {
            int ordinal = expectedPaths[i][expectedPaths[i].Length - 1];
            for (int j = expectedPaths[i].Length - 2; j >= 0; j--)
            {
                ordinal = tw.GetParent(ordinal);
                int expectedOrdinal = expectedPaths[i][j];
                if (ordinal != expectedOrdinal)
                {
                    Fail("For category " + Showcat(categories[i]) + " expected ancestor level " + (expectedPaths[i].Length - 1 - j) + " was " + expectedOrdinal + ", but got " + ordinal);
                }
            }

            AssertEquals(TaxonomyReader.RootOrdinal, tw.GetParent(expectedPaths[i][0]));
        }

        AssertEquals(TaxonomyReader.InvalidOrdinal, tw.GetParent(TaxonomyReader.RootOrdinal));
    }

    /// <summary>
    /// Basic test for TaxonomyWriter.getParent(). This is similar to testWriter above, except we also
    /// check the parents of the added categories, not just the categories themselves.
    /// </summary>
    public virtual void TestWriterCheckPaths()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomyCheckPaths(tw);
        // Also check TaxonomyWriter.getSize() - see that the taxonomy's size
        // is what we expect it to be.
        AssertEquals(expectedCategories.Length, tw.Size);
        tw.Dispose();
        indexDir.Dispose();
    }

    /// <summary>
    /// testWriterCheckPaths2 is the path-checking variant of testWriterTwice and testWriterTwice2.
    /// After adding all the categories, we add them again, and see that we get the same old ids and
    /// paths. We repeat the path checking yet again after closing and opening the index for writing
    /// again - to see that the reading of existing data from disk works as well.
    /// </summary>
    public virtual void TestWriterCheckPaths2()
    {
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        FillTaxonomy(tw);
        CheckPaths(tw);
        FillTaxonomy(tw);
        CheckPaths(tw);
        tw.Dispose();

        tw = new DirectoryTaxonomyWriter(indexDir);
        CheckPaths(tw);
        FillTaxonomy(tw);
        CheckPaths(tw);
        tw.Dispose();
        indexDir.Dispose();
    }

    public virtual void TestNRT()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter writer = new DirectoryTaxonomyWriter(dir);
        TaxonomyReader reader = new DirectoryTaxonomyReader(writer);

        FacetLabel cp = new FacetLabel("a");
        writer.AddCategory(cp);
        TaxonomyReader newReader = TaxonomyReader.OpenIfChanged(reader);
        AssertNotNull("expected a new instance", newReader);
        AssertEquals(2, newReader.Size);
        AssertNotSame(TaxonomyReader.InvalidOrdinal, newReader.GetOrdinal(cp));
        reader.Dispose();
        reader = newReader;

        writer.Dispose();
        reader.Dispose();

        dir.Dispose();
    }

    private static string[][] ManyCategories(int count, int roundSize)
    {
        string[][] result = new string[count / roundSize + 1][];
        int k = 0;
        do
        {
            k += roundSize;
            IList<string> round = new List<string>();
            for (int i = k - roundSize + 1; i <= k && i < count; i++)
            {
                round.Add(string.Format(Locale.Root, "category {0} of {1}", i, k));
            }

            result[k / roundSize - 1] = round.ToArray();
        }
        while (k <= count);
        return result;
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestThousandsOfCategories()
    {
        int roundSize = Random().NextInt(2, 4);
        int size = Random().NextInt(16384, 32768);
        Directory indexDir = NewDirectory();
        ITaxonomyWriter tw = new DirectoryTaxonomyWriter(indexDir);
        string[][] manyCategories = ManyCategories(size, roundSize);
        foreach (string[] elem in manyCategories)
        {
            if (elem == null)
            {
                throw new InvalidOperationException("Got null array with size = " + size + " and roundSize = " + roundSize);
            }
            else if (elem.Length > 0)
            {
                tw.AddCategory(new FacetLabel(elem));
            }
        }

        tw.Dispose();
        TaxonomyReader tr = new DirectoryTaxonomyReader(indexDir);
        ParallelTaxonomyArrays ca = tr.ParallelTaxonomyArrays;
        ParallelTaxonomyArrays.IntArray parents = ca.Parents();
        ParallelTaxonomyArrays.IntArray children = ca.Children();
        AssertEquals(size, parents.Length());
        AssertEquals(size, children.Length());
        for (int j = 1; j < size - roundSize; j += roundSize)
        {
            // Top level categories all have root as their parent.
            AssertEquals(0, parents.Get(j));
            for (int i = j; i < j + roundSize - 1; i++)
            {
                // Children extend in a chain from the top level category.
                // The parent/child relationships are symmetric.
                AssertEquals(i + 1, children.Get(i));
                if (i > j)
                {
                    AssertEquals(i - 1, parents.Get(i));
                }
            }
        }

        ParallelTaxonomyArrays.IntArray siblings = ca.Siblings();
        AssertEquals(size, siblings.Length());
        for (int i = 1; i < size - roundSize; i += roundSize)
        {
            // Each top-level category (after the first) has the previous top-level category as their
            // older sibling.
            AssertEquals(i, siblings.Get(i + roundSize));
        }

        tr.Dispose();
        indexDir.Dispose();
    }

    //  TODO (Facet): test multiple readers, one writer. Have the multiple readers
    //  using the same object (simulating threads) or different objects
    //  (simulating processes).
}
