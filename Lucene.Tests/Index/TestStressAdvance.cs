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
        int numIters = TEST_NIGHTLY ? 3 : 1;
        for (int iter = 0; iter < numIters; iter++)
        {
            if (VERBOSE)
            {
                JavaSystem.@out.Println("\nTEST: iter=" + iter);
            }

            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            HashSet<int> aDocs = new HashSet<int>();
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            Lucene.Documents.Field f = NewStringField("field", "", Field.Store.NO);
            doc.Add(f);
            Lucene.Documents.Field idField = NewStringField("id", "", Field.Store.YES);
            doc.Add(idField);
            int num = AtLeast(4097);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("\nTEST: numDocs=" + num);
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
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("\nTEST: doc upto " + id);
                }
            }

            w.ForceMerge(1);
            IList<int> aDocIDs = new List<int>();
            IList<int> bDocIDs = new List<int>();
            Lucene.Index.DirectoryReader r = w.GetReader();
            StoredFields storedFields = r.StoredFields();
            int[] idToDocID = new int[r.MaxDoc()];
            for (int docID = 0; docID < idToDocID.Length; docID++)
            {
                int id = int.Parse(storedFields.Document(docID)["id"]);
                if (aDocs.Contains(id))
                {
                    aDocIDs.Add(docID);
                }
                else
                {
                    bDocIDs.Add(docID);
                }
            }

            Lucene.Index.TermsEnum te = GetOnlyLeafReader(r).Terms("field").GetEnumerator();
            PostingsEnum de = null;
            for (int iter2 = 0; iter2 < 10; iter2++)
            {
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("\nTEST: iter=" + iter + " iter2=" + iter2);
                }

                AssertEquals(TermsEnum.SeekStatus.FOUND, te.SeekCeil(new BytesRef("a")));
                de = TestUtil.Docs(Random(), te, de, PostingsEnum.NONE);
                TestOne(de, aDocIDs);
                AssertEquals(TermsEnum.SeekStatus.FOUND, te.SeekCeil(new BytesRef("b")));
                de = TestUtil.Docs(Random(), te, de, PostingsEnum.NONE);
                TestOne(de, bDocIDs);
            }

            w.Dispose();
            r.Dispose();
            dir.Dispose();
        }
    }

    private void TestOne(PostingsEnum docs, IList<int> expected)
    {
        if (VERBOSE)
        {
            JavaSystem.@out.Println("test");
        }

        int upto = -1;
        while (upto < expected.Count)
        {
            if (VERBOSE)
            {
                JavaSystem.@out.Println("  cycle upto=" + upto + " of " + expected.Count);
            }

            int docID;
            if (Random().NextInt(4) == 1 || upto == expected.Count - 1)
            {
                // test nextDoc()
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("    do nextDoc");
                }

                upto++;
                docID = docs.NextDoc();
            }
            else
            {
                // test advance()
                int inc = TestUtil.NextInt(Random(), 1, expected.Count - 1 - upto);
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("    do advance inc=" + inc);
                }

                upto += inc;
                docID = docs.Advance(expected[upto]);
            }

            if (upto == expected.Count)
            {
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("  expect docID=" + DocIdSetIterator.NO_MORE_DOCS + " actual=" + docID);
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docID);
            }
            else
            {
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("  expect docID=" + expected[upto] + " actual=" + docID);
                }

                AssertTrue(docID != DocIdSetIterator.NO_MORE_DOCS);
                AssertEquals(expected[upto], docID);
            }
        }
    }
}
