using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Highlight;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.VectorHighlight;

public class TestSimpleFragmentsBuilder : AbstractTestCase
{
    public virtual void Test1TermIndex()
    {
        FieldFragList ffl = Ffl(new TermQuery(new Term(F, "a")), "a");
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        AssertEquals("<b>a</b>", sfb.CreateFragment(reader, 0, F, ffl));

        // change tags
        sfb = new SimpleFragmentsBuilder(new string[] { "[" }, new string[] { "]" });
        AssertEquals("[a]", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void Test2Frags()
    {
        FieldFragList ffl = Ffl(new TermQuery(new Term(F, "a")), "a b b b b b b b b b b b a b a b");
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        string[] f = sfb.CreateFragments(reader, 0, F, ffl, 3);
        // 3 snippets requested, but should be 2
        AssertEquals(2, f.Length);
        AssertEquals("<b>a</b> b b b b b b b b b b", f[0]);
        AssertEquals("b b <b>a</b> b <b>a</b> b", f[1]);
    }

    public virtual void Test3Frags()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(F, "a")), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(F, "c")), Occur.Should);

        FieldFragList ffl = Ffl(booleanQuery.Build(), "a b b b b b b b b b b b a b a b b b b b c a a b b");
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        string[] f = sfb.CreateFragments(reader, 0, F, ffl, 3);
        AssertEquals(3, f.Length);
        AssertEquals("<b>a</b> b b b b b b b b b b", f[0]);
        AssertEquals("b b <b>a</b> b <b>a</b> b b b b b c", f[1]);
        AssertEquals("<b>c</b> <b>a</b> <b>a</b> b b", f[2]);
    }

    public virtual void TestTagsAndEncoder()
    {
        FieldFragList ffl = Ffl(new TermQuery(new Term(F, "a")), "<h1> a </h1>");
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        string[] preTags = new string[] { "[" };
        string[] postTags = new string[] { "]" };
        AssertEquals("&lt;h1&gt; [a] &lt;&#x2F;h1&gt;", sfb.CreateFragment(reader, 0, F, ffl, preTags, postTags, new SimpleHTMLEncoder()));
    }

    private FieldFragList Ffl(Query query, string indexValue)
    {
        Make1d1fIndex(indexValue);
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        return new SimpleFragListBuilder().CreateFieldFragList(fpl, 20);
    }

    public virtual void Test1PhraseShortMV()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        // Should we probably be trimming?
        AssertEquals("  a b c  <b>d</b> e", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void Test1PhraseLongMV()
    {
        MakeIndexLongMV();

        FieldQuery fq = new FieldQuery(PqF("search", "engines"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        AssertEquals("customization: The most <b>search engines</b> use only one of these methods. Even the <b>search engines</b> that says they can", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void Test1PhraseLongMVB()
    {
        MakeIndexLongMVB();

        FieldQuery fq = new FieldQuery(PqF("sp", "pe", "ee", "ed"), true, true); // "speed" -(2gram)-> "sp","pe","ee","ed"
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        AssertEquals("additional hardware. \nWhen you talk about processing <b>speed</b>, the", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void TestUnstoredField()
    {
        MakeUnstoredIndex();

        FieldQuery fq = new FieldQuery(Tq("aaa"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        AssertNull(sfb.CreateFragment(reader, 0, F, ffl));
    }

    protected virtual void MakeUnstoredIndex()
    {
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(analyzerW) { OpenMode = OpenMode.Create });
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorOffsets = true;
        customType.StoreTermVectorPositions = true;
        doc.Add(new Field(F, "aaa", customType));
        // doc.add( new Field( F, "aaa", Store.NO, Index.ANALYZED, TermVector.WITH_POSITIONS_OFFSETS )
        // );
        writer.AddDocument(doc);
        writer.Dispose();
        if (reader != null)
            reader.Dispose();
        reader = DirectoryReader.Open(dir);
    }

    public virtual void Test1StrMV()
    {
        MakeIndexStrMV();

        FieldQuery fq = new FieldQuery(Tq("defg"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        sfb.MultiValuedSeparator = '/';
        AssertEquals("abc/<b>defg</b>/hijkl", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void TestMVSeparator()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        sfb.MultiValuedSeparator = '/';
        AssertEquals("//a b c//<b>d</b> e", sfb.CreateFragment(reader, 0, F, ffl));
    }

    public virtual void TestDiscreteMultiValueHighlighting()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
        sfb.IsDiscreteMultiValueHighlighting = true;
        AssertEquals("<b>d</b> e", sfb.CreateFragment(reader, 0, F, ffl));

        Make1dmfIndex("some text to highlight", "highlight other text");
        fq = new FieldQuery(Tq("text"), true, true);
        stack = new FieldTermStack(reader, 0, F, fq);
        fpl = new FieldPhraseList(stack, fq);
        sflb = new SimpleFragListBuilder();
        ffl = sflb.CreateFieldFragList(fpl, 32);
        string[] result = sfb.CreateFragments(reader, 0, F, ffl, 3);
        AssertEquals(2, result.Length);
        AssertEquals("some <b>text</b> to highlight", result[0]);
        AssertEquals("highlight other <b>text</b>", result[1]);

        fq = new FieldQuery(Tq("highlight"), true, true);
        stack = new FieldTermStack(reader, 0, F, fq);
        fpl = new FieldPhraseList(stack, fq);
        sflb = new SimpleFragListBuilder();
        ffl = sflb.CreateFieldFragList(fpl, 32);
        result = sfb.CreateFragments(reader, 0, F, ffl, 3);
        AssertEquals(2, result.Length);
        AssertEquals("text to <b>highlight</b>", result[0]);
        AssertEquals("<b>highlight</b> other text", result[1]);
    }

    public virtual void TestRandomDiscreteMultiValueHighlighting()
    {
        string[] randomValues = new string[3 + Random().NextInt(10 * RandomMultiplier)];
        for (int i = 0; i < randomValues.Length; i++)
        {
            string randomValue;
            do
            {
                randomValue = TestUtil.RandomSimpleString(Random());
            }
            while (randomValue.IsEmpty());
            randomValues[i] = randomValue;
        }

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);

        FieldType customType = new FieldType(TextField.TypeStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorOffsets = true;
        customType.StoreTermVectorPositions = true;

        int numDocs = randomValues.Length * 5;
        int numFields = 2 + Random().NextInt(5);
        int numTerms = 2 + Random().NextInt(3);
        IList<Doc> docs = new List<Doc>(numDocs);
        IList<Document> documents = new List<Document>(numDocs);
        Dictionary<string, HashSet<int>> valueToDocId = new Dictionary<string, HashSet<int>>();
        for (int i = 0; i < numDocs; i++)
        {
            Document document = new Document();
            string[][] fields = new string[numFields][];

            for (int row = 0; row < fields.Length; row++)
            {
                fields[row] = new string[numTerms];
            }

            for (int j = 0; j < numFields; j++)
            {
                string[] fieldValues = new string[numTerms];
                fieldValues[0] = GetRandomValue(randomValues, valueToDocId, i);
                StringBuilder builder = new StringBuilder(fieldValues[0]);
                for (int k = 1; k < numTerms; k++)
                {
                    fieldValues[k] = GetRandomValue(randomValues, valueToDocId, i);
                    builder.Append(' ').Append(fieldValues[k]);
                }

                document.Add(new Field(F, builder.ToString(), customType));
                fields[j] = fieldValues;
            }

            docs.Add(new Doc(fields));
            documents.Add(document);
        }

        writer.AddDocuments(documents);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);

        try
        {
            int highlightIters = 1 + Random().NextInt(120 * RandomMultiplier);
            for (int highlightIter = 0; highlightIter < highlightIters; highlightIter++)
            {
                string queryTerm = randomValues[Random().NextInt(randomValues.Length)];
                int randomHit = valueToDocId.GetValueOrDefault(queryTerm).GetEnumerator().Next();
                IList<StringBuilder> builders = new List<StringBuilder>();
                foreach (string[] fieldValues in docs[randomHit].FieldValues)
                {
                    StringBuilder builder = new StringBuilder();
                    bool hit = false;
                    for (int i = 0; i < fieldValues.Length; i++)
                    {
                        if (queryTerm.Equals(fieldValues[i]))
                        {
                            builder.Append("<b>").Append(queryTerm).Append("</b>");
                            hit = true;
                        }
                        else
                        {
                            builder.Append(fieldValues[i]);
                        }

                        if (i != fieldValues.Length - 1)
                        {
                            builder.Append(' ');
                        }
                    }

                    if (hit)
                    {
                        builders.Add(builder);
                    }
                }

                FieldQuery fq = new FieldQuery(Tq(queryTerm), true, true);
                FieldTermStack stack = new FieldTermStack(reader, randomHit, F, fq);

                FieldPhraseList fpl = new FieldPhraseList(stack, fq);
                SimpleFragListBuilder sflb = new SimpleFragListBuilder(100);
                FieldFragList ffl = sflb.CreateFieldFragList(fpl, 300);

                SimpleFragmentsBuilder sfb = new SimpleFragmentsBuilder();
                sfb.IsDiscreteMultiValueHighlighting = true;
                string[] actualFragments = sfb.CreateFragments(reader, randomHit, F, ffl, numFields);
                AssertEquals(builders.Count, actualFragments.Length);
                for (int i = 0; i < actualFragments.Length; i++)
                {
                    AssertEquals(builders[i].ToString(), actualFragments[i]);
                }
            }
        }
        finally
        {
            reader.Dispose();
            dir.Dispose();
        }
    }

    private string GetRandomValue(string[] randomValues, Dictionary<string, HashSet<int>> valueToDocId, int docId)
    {
        string value = randomValues[Random().NextInt(randomValues.Length)];
        if (!valueToDocId.ContainsKey(value))
        {
            valueToDocId.Put(value, new HashSet<int>());
        }

        valueToDocId.GetValueOrDefault(value).Add(docId);
        return value;
    }

    private record Doc(string[][] FieldValues)
    {
    }
}
