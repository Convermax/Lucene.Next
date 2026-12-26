using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Search.UHighlight;

/// <summary>
/// <para>
/// Tests highlighting for matters *expressly* relating to term vectors.
/// </para>
/// <para>
/// This test DOES NOT represent all testing for highlighting when term vectors are used. Other
/// tests pick the offset source at random (to include term vectors) and in-effect test term vectors
/// generally.
/// </para>
/// </summary>
public class TestUnifiedHighlighterTermVec : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighterTermVec() : base(RandomFieldType(Random()))
    {
    }

    public virtual void TestTermVecButNoPositions1()
    {
        TestTermVecButNoPositions("x", "y", "y x", "<b>y</b> <b>x</b>");
    }

    public virtual void TestTermVecButNoPositions2()
    {
        TestTermVecButNoPositions("y", "x", "y x", "<b>y</b> <b>x</b>");
    }

    public virtual void TestTermVecButNoPositions3()
    {
        TestTermVecButNoPositions("zzz", "yyy", "zzz yyy", "<b>zzz</b> <b>yyy</b>");
    }

    public virtual void TestTermVecButNoPositions4()
    {
        TestTermVecButNoPositions("zzz", "yyy", "yyy zzz", "<b>yyy</b> <b>zzz</b>");
    }

    public virtual void TestTermVecButNoPositions(string aaa, string bbb, string indexed, string expected)
    {
        FieldType tvNoPosType = new FieldType(TextField.TypeStored);
        tvNoPosType.StoreTermVectors = true;
        tvNoPosType.StoreTermVectorOffsets = true;
        tvNoPosType.Freeze();

        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, indexAnalyzer);

        Field body = new Field("body", indexed, tvNoPosType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        using (IndexReader ir = iw.GetReader())
        {
            iw.Dispose();
            IndexSearcher searcher = NewSearcher(ir);
            BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", aaa)), Occur.Must).Add(new TermQuery(new Term("body", bbb)), Occur.Must).Build();
            TopDocs topDocs = searcher.Search(query, 10);
            AssertEquals(1, topDocs.TotalHits.Value);
            UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
            string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
            AssertEquals(1, snippets.Length);
            AssertTrue(snippets[0], snippets[0].Contains(expected));
        }
    }

    public virtual void TestFetchTermVecsOncePerDoc()
    {
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, indexAnalyzer);

        // Declare some number of fields with random field type; but at least one will have term
        // vectors.
        int numTvFields = 1 + Random().NextInt(3);
        IList<string> fields = new List<string>(numTvFields);
        IList<FieldType> fieldTypes = new List<FieldType>(numTvFields);
        for (int i = 0; i < numTvFields; i++)
        {
            fields.Add("body" + i);
            fieldTypes.Add(RandomFieldType(Random()));
        }
        // ensure at least one has TVs by setting one randomly to it:
        fieldTypes[Random().NextInt(fieldTypes.Count)] = tvType;
        int numDocs = 1 + Random().NextInt(3);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            foreach (string field in fields)
            {
                doc.Add(new Field(field, "some test text", tvType));
            }

            iw.AddDocument(doc);
        }

        // Wrap the reader to ensure we only fetch TVs once per doc
        DirectoryReader originalReader = iw.GetReader();
        IndexReader ir = new AssertOnceTermVecDirectoryReader(originalReader);
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir, false); // wrapping the reader messes up our counting logic
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
        foreach (string field in fields)
        {
            queryBuilder.Add(new TermQuery(new Term(field, "test")), Occur.Must);
        }

        BooleanQuery query = queryBuilder.Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(numDocs, topDocs.TotalHits.Value);
        Dictionary<string, string[]> fieldToSnippets = highlighter.HighlightFields(fields.ToArray(), query, topDocs);
        string[] expectedSnippetsByDoc = new string[numDocs];
        Arrays.Fill(expectedSnippetsByDoc, "some <b>test</b> text");
        foreach (string field in fields)
        {
            AssertArrayEquals(expectedSnippetsByDoc, fieldToSnippets.GetValueOrDefault(field));
        }

        ir.GetStoredFields().GetDocument(0); // ensure this works because the ir hasn't been closed
        ir.Dispose();
    }

    private class AssertOnceTermVecDirectoryReader : FilterDirectoryReader
    {
        internal static readonly new SubReaderWrapper SubReaderWrapper = new AnonymousSubReaderWrapper();

        private sealed class AnonymousSubReaderWrapper() : SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new AnonymousFilterLeafReader(reader);
            }

            private sealed class AnonymousFilterLeafReader(LeafReader reader) : FilterLeafReader(reader)
            {
                internal readonly System.Collections.BitArray seenDocIDs = new System.Collections.BitArray(16);

                public override TermVectors GetTermVectors()
                {
                    TermVectors orig = @in.GetTermVectors();
                    return new AnonymousTermVectors(this, orig);
                }

                private sealed class AnonymousTermVectors(AnonymousFilterLeafReader pclass, TermVectors orig) : TermVectors
                {
                    public override Fields Get(int docID)
                    {
                        if (docID >= pclass.seenDocIDs.Length)
                        {
                            pclass.seenDocIDs.Length = docID + 1;
                        }

                        AssertFalse("Should not request TVs for doc more than once.", pclass.seenDocIDs.Get(docID));
                        pclass.seenDocIDs.Set(docID, true);
                        return orig.Get(docID);
                    }
                }

                public override ICacheHelper CoreCacheHelper => null;

                public override ICacheHelper ReaderCacheHelper => null;
            }
        }

        internal AssertOnceTermVecDirectoryReader(DirectoryReader @in) : base(@in, SubReaderWrapper)
        {
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new AssertOnceTermVecDirectoryReader(@in);
        }

        public override ICacheHelper ReaderCacheHelper => null;
    }

    public virtual void TestUserFailedToIndexOffsets()
    {
        FieldType fieldType = new FieldType(tvType); // note: it's indexed too
        fieldType.StoreTermVectorPositions = Random().NextBoolean();
        fieldType.StoreTermVectorOffsets = false;

        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, indexAnalyzer);
        Document doc = new Document();
        doc.Add(new Field("body", "term vectors", fieldType));
        iw.AddDocument(doc);

        using (IndexReader ir = iw.GetReader())
        {
            iw.Dispose();

            IndexSearcher searcher = NewSearcher(ir);
            UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
            UnifiedHighlighter highlighter = new AnonymousUnifiedHighlighter(uhBuilder);
            TermQuery query = new TermQuery(new Term("body", "vectors"));
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => highlighter.Highlight("body", query, topDocs, 1));
        }
    }

    private sealed class AnonymousUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected internal override HashSet<HighlightFlag> GetFlags(string field)
        {
            return new HashSet<HighlightFlag>(); // no WEIGHT_MATCHES
        }
    }
}
