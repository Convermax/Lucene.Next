using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestStressAdvance : LuceneTestCase
{
    public virtual void DoTestStressAdvance()
    {
        int numIters = TestNightly ? 3 : 1;
        for (int iter = 0; iter < numIters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter);
            }

            Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            HashSet<int> aDocs = new HashSet<int>();
            Document doc = new Document();
            Field f = NewStringField("field", "", Field.Store.No);
            doc.Add(f);
            Field idField = NewStringField("id", "", Field.Store.Yes);
            doc.Add(idField);
            int num = AtLeast(4097);
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: numDocs=" + num);
            }

            for (int id = 0; id < num; id++)
            {
                if (Random().NextInt(4) == 3)
                {
                    f.SetStringValue("a");
                    aDocs.Add(id);
                }
                else
                {
                    f.SetStringValue("b");
                }

                idField.SetStringValue("" + id);
                w.AddDocument(doc);
                if (Verbose)
                {
                    JavaSystem.Out.Println("\nTEST: doc upto " + id);
                }
            }

            w.ForceMerge(1);
            IList<int> aDocIDs = new List<int>();
            IList<int> bDocIDs = new List<int>();
            DirectoryReader r = w.GetReader();
            StoredFields storedFields = r.GetStoredFields();
            int[] idToDocID = new int[r.MaxDoc];
            for (int docID = 0; docID < idToDocID.Length; docID++)
            {
                int id = int.Parse(storedFields.GetDocument(docID)["id"]);
                if (aDocs.Contains(id))
                {
                    aDocIDs.Add(docID);
                }
                else
                {
                    bDocIDs.Add(docID);
                }
            }

            TermsEnum te = GetOnlyLeafReader(r).GetTerms("field").GetIterator();
            PostingsEnum de = null;
            for (int iter2 = 0; iter2 < 10; iter2++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("\nTEST: iter=" + iter + " iter2=" + iter2);
                }

                AssertEquals(TermsEnum.SeekStatus.Found, te.SeekCeil(new BytesRef("a")));
                de = TestUtil.Docs(Random(), te, de, PostingsEnum.None);
                TestOne(de, aDocIDs);
                AssertEquals(TermsEnum.SeekStatus.Found, te.SeekCeil(new BytesRef("b")));
                de = TestUtil.Docs(Random(), te, de, PostingsEnum.None);
                TestOne(de, bDocIDs);
            }

            w.Dispose();
            r.Dispose();
            dir.Dispose();
        }
    }

    private void TestOne(PostingsEnum docs, IList<int> expected)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("test");
        }

        int upto = -1;
        while (upto < expected.Count)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("  cycle upto=" + upto + " of " + expected.Count);
            }

            int docID;
            if (Random().NextInt(4) == 1 || upto == expected.Count - 1)
            {
                // test nextDoc()
                if (Verbose)
                {
                    JavaSystem.Out.Println("    do nextDoc");
                }

                upto++;
                docID = docs.NextDoc();
            }
            else
            {
                // test advance()
                int inc = TestUtil.NextInt(Random(), 1, expected.Count - 1 - upto);
                if (Verbose)
                {
                    JavaSystem.Out.Println("    do advance inc=" + inc);
                }

                upto += inc;
                docID = docs.Advance(expected[upto]);
            }

            if (upto == expected.Count)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  expect docID=" + DocIdSetIterator.NoMoreDocs + " actual=" + docID);
                }

                AssertEquals(DocIdSetIterator.NoMoreDocs, docID);
            }
            else
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  expect docID=" + expected[upto] + " actual=" + docID);
                }

                AssertTrue(docID != DocIdSetIterator.NoMoreDocs);
                AssertEquals(expected[upto], docID);
            }
        }
    }
}
