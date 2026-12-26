using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Highlight;

// LUCENE-2874

/// <summary>
/// Tests <see cref="Lucene.Search.Highlight.TokenSources"/> and <see cref="Lucene.Search.Highlight.TokenStreamFromTermVector"/> indirectly from that.
/// </summary>
public class TestTokenSources : BaseTokenStreamTestCase
{
    private static readonly string field = "text";

    private sealed class OverlappingTokenStream : TokenStream
    {
        private Token[] tokens;

        private int i = -1;

        private readonly ICharTermAttribute termAttribute;
        private readonly IOffsetAttribute offsetAttribute;
        private readonly IPositionIncrementAttribute positionIncrementAttribute;

        internal OverlappingTokenStream()
        {
            termAttribute = AddAttribute<ICharTermAttribute>();
            offsetAttribute = AddAttribute<IOffsetAttribute>();
            positionIncrementAttribute = AddAttribute<IPositionIncrementAttribute>();
        }

        public override bool IncrementToken()
        {
            this.i++;
            if (this.i >= this.tokens.Length)
            {
                return false;
            }

            ClearAttributes();
            termAttribute.SetEmpty().Append(this.tokens[i]);
            offsetAttribute.SetOffset(this.tokens[i].StartOffset, this.tokens[i].EndOffset);
            positionIncrementAttribute.PositionIncrement = this.tokens[i].PositionIncrement;
            return true;
        }

        public override void Reset()
        {
            this.i = -1;
            this.tokens = new Token[] { new Token("the", 0, 3), new Token("{fox}", 0, 7), new Token("fox", 4, 7), new Token("did", 8, 11), new Token("not", 12, 15), new Token("jump", 16, 20) };
            this.tokens[1].PositionIncrement = 0;
        }
    }

    public virtual void TestOverlapWithOffset()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig());
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            // no positions!
            customType.StoreTermVectorOffsets = true;
            document.Add(new Field(field, new OverlappingTokenStream(), customType));
            indexWriter.AddDocument(document);
        }
        finally
        {
            indexWriter.Dispose();
        }

        IndexReader indexReader = DirectoryReader.Open(directory);
        AssertEquals(1, indexReader.NumDocs);
        IndexSearcher indexSearcher = NewSearcher(indexReader);
        try
        {
            DisjunctionMaxQuery query = new DisjunctionMaxQuery(Arrays.AsList(new SpanTermQuery(new Term(field, "{fox}")), new SpanTermQuery(new Term(field, "fox"))), 1);
            // final Query phraseQuery = new SpanNearQuery(new SpanQuery[] {
            // new SpanTermQuery(new Term(FIELD, "{fox}")),
            // new SpanTermQuery(new Term(FIELD, "fox")) }, 0, true);
            TopDocs hits = indexSearcher.Search(query, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(query));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals("<B>the fox</B> did not jump", highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestOverlapWithPositionsAndOffset()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig());
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectorPositions = true;
            document.Add(new Field(field, new OverlappingTokenStream(), customType));
            indexWriter.AddDocument(document);
        }
        finally
        {
            indexWriter.Dispose();
        }

        IndexReader indexReader = DirectoryReader.Open(directory);
        try
        {
            AssertEquals(1, indexReader.NumDocs);
            IndexSearcher indexSearcher = NewSearcher(indexReader);
            DisjunctionMaxQuery query = new DisjunctionMaxQuery(Arrays.AsList(new SpanTermQuery(new Term(field, "{fox}")), new SpanTermQuery(new Term(field, "fox"))), 1);
            // final Query phraseQuery = new SpanNearQuery(new SpanQuery[] {
            // new SpanTermQuery(new Term(FIELD, "{fox}")),
            // new SpanTermQuery(new Term(FIELD, "fox")) }, 0, true);
            TopDocs hits = indexSearcher.Search(query, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(query));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals("<B>the fox</B> did not jump", highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestOverlapWithOffsetExactPhrase()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig());
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            // no positions!
            customType.StoreTermVectorOffsets = true;
            document.Add(new Field(field, new OverlappingTokenStream(), customType));
            indexWriter.AddDocument(document);
        }
        finally
        {
            indexWriter.Dispose();
        }

        IndexReader indexReader = DirectoryReader.Open(directory);
        try
        {
            AssertEquals(1, indexReader.NumDocs);
            IndexSearcher indexSearcher = NewSearcher(indexReader);
            // final DisjunctionMaxQuery query = new DisjunctionMaxQuery(1);
            // query.add(new SpanTermQuery(new Term(FIELD, "{fox}")));
            // query.add(new SpanTermQuery(new Term(FIELD, "fox")));
            Query phraseQuery = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(field, "the")), new SpanTermQuery(new Term(field, "fox")) }, 0, true);

            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals("<B>the fox</B> did not jump", highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestOverlapWithPositionsAndOffsetExactPhrase()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig());
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectorOffsets = true;
            document.Add(new Field(field, new OverlappingTokenStream(), customType));
            indexWriter.AddDocument(document);
        }
        finally
        {
            indexWriter.Dispose();
        }

        IndexReader indexReader = DirectoryReader.Open(directory);
        try
        {
            AssertEquals(1, indexReader.NumDocs);
            IndexSearcher indexSearcher = NewSearcher(indexReader);
            // final DisjunctionMaxQuery query = new DisjunctionMaxQuery(1);
            // query.add(new SpanTermQuery(new Term(FIELD, "the")));
            // query.add(new SpanTermQuery(new Term(FIELD, "fox")));
            Query phraseQuery = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(field, "the")), new SpanTermQuery(new Term(field, "fox")) }, 0, true);

            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals("<B>the fox</B> did not jump", highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestTermVectorWithoutOffsetsDoesntWork()
    {
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig());
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            customType.StoreTermVectorOffsets = false;
            customType.StoreTermVectorPositions = true;
            document.Add(new Field(field, new OverlappingTokenStream(), customType));
            indexWriter.AddDocument(document);
        }
        finally
        {
            indexWriter.Dispose();
        }

        IndexReader indexReader = DirectoryReader.Open(directory);
        try
        {
            AssertEquals(1, indexReader.NumDocs);
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertNull(tokenStream);
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    internal int curOffset;

    /// <summary>
    /// Just make a token with the text, and set the payload to the text as well. Offsets increment
    /// "naturally".
    /// </summary>
    private Token GetToken(string text)
    {
        Token t = new Token(text, curOffset, curOffset + text.Length);
        t.Payload = new BytesRef(text);
        curOffset++;
        return t;
    }

    // LUCENE-5294
    public virtual void TestPayloads()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FieldType myFieldType = new FieldType(TextField.TypeNotStored);
        myFieldType.StoreTermVectors = true;
        myFieldType.StoreTermVectorOffsets = true;
        myFieldType.StoreTermVectorPositions = true;
        myFieldType.StoreTermVectorPayloads = true;

        curOffset = 0;

        Token[] tokens = new Token[] { GetToken("foxes"), GetToken("can"), GetToken("jump"), GetToken("high") };

        Document doc = new Document();
        doc.Add(new Field("field", new CannedTokenStream(tokens), myFieldType));
        writer.AddDocument(doc);

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, reader.NumDocs);

        TokenStream ts = TokenSources.GetTermVectorTokenStreamOrNull("field", reader.GetTermVectors().Get(0), -1);

        ICharTermAttribute termAtt = ts.GetAttribute<ICharTermAttribute>();
        IPositionIncrementAttribute posIncAtt = ts.GetAttribute<IPositionIncrementAttribute>();
        IOffsetAttribute offsetAtt = ts.GetAttribute<IOffsetAttribute>();
        IPayloadAttribute payloadAtt = ts.AddAttribute<IPayloadAttribute>();

        ts.Reset();
        foreach (Token token in tokens)
        {
            AssertTrue(ts.IncrementToken());
            AssertEquals(token.ToString(), termAtt.ToString());
            AssertEquals(token.PositionIncrement, posIncAtt.PositionIncrement);
            AssertEquals(token.Payload, payloadAtt.Payload);
            AssertEquals(token.StartOffset, offsetAtt.StartOffset);
            AssertEquals(token.EndOffset, offsetAtt.EndOffset);
        }

        AssertFalse(ts.IncrementToken());

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomizedRoundTrip()
    {
        int distinct = TestUtil.NextInt(Random(), 1, 10);

        string[] terms = new string[distinct];
        BytesRef[] termBytes = new BytesRef[distinct];
        for (int i = 0; i < distinct; ++i)
        {
            terms[i] = TestUtil.RandomRealisticUnicodeString(Random());
            termBytes[i] = new BytesRef(terms[i]);
        }

        BaseTermVectorsFormatTestCase.RandomTokenStream rTokenStream = new BaseTermVectorsFormatTestCase.RandomTokenStream(TestUtil.NextInt(Random(), 1, 10), terms, termBytes);
        // check to see if the token streams might have non-deterministic testable result
        bool storeTermVectorPositions = Random().NextBoolean();
        int[] startOffsets = rTokenStream.GetStartOffsets();
        int[] positionsIncrements = rTokenStream.GetPositionsIncrements();
        for (int i = 1; i < positionsIncrements.Length; i++)
        {
            if (storeTermVectorPositions && positionsIncrements[i] != 0)
            {
                continue;
            }
            // TODO should RandomTokenStream ensure endOffsets for tokens at same position and same
            // startOffset are greater
            // than previous token's endOffset?  That would increase the testable possibilities.
            if (startOffsets[i] == startOffsets[i - 1])
            {
                if (Verbose)
                    JavaSystem.Out.Println("Skipping test because can't easily validate random token-stream is correct.");
                rTokenStream.Dispose();
                return;
            }
        }

        // sanity check itself
        AssertTokenStreamContents(rTokenStream, rTokenStream.GetTerms(), rTokenStream.GetStartOffsets(), rTokenStream.GetEndOffsets(), rTokenStream.GetPositionsIncrements());

        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        FieldType myFieldType = new FieldType(TextField.TypeNotStored);
        myFieldType.StoreTermVectors = true;
        myFieldType.StoreTermVectorOffsets = true;
        myFieldType.StoreTermVectorPositions = storeTermVectorPositions;
        // payloads require positions; it will throw an error otherwise
        myFieldType.StoreTermVectorPayloads = storeTermVectorPositions && Random().NextBoolean();

        Document doc = new Document();
        doc.Add(new Field("field", rTokenStream, myFieldType));
        writer.AddDocument(doc);

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        AssertEquals(1, reader.NumDocs);

        TokenStream vectorTokenStream = TokenSources.GetTermVectorTokenStreamOrNull("field", reader.GetTermVectors().Get(0), -1);

        // sometimes check payloads
        IPayloadAttribute payloadAttribute = null;
        if (myFieldType.StoreTermVectorPayloads && Usually())
        {
            payloadAttribute = vectorTokenStream.AddAttribute<IPayloadAttribute>();
        }

        AssertTokenStreamContents(vectorTokenStream, rTokenStream.GetTerms(), rTokenStream.GetStartOffsets(), rTokenStream.GetEndOffsets(), myFieldType.StoreTermVectorPositions ? rTokenStream.GetPositionsIncrements() : null);
        // test payloads
        if (payloadAttribute != null)
        {
            vectorTokenStream.Reset();
            for (int i = 0; vectorTokenStream.IncrementToken(); i++)
            {
                AssertEquals(rTokenStream.GetPayloads()[i], payloadAttribute.Payload);
            }
        }

        reader.Dispose();
        dir.Dispose();
        rTokenStream.Dispose();
    }

    public virtual void TestMaxStartOffsetConsistency()
    {
        FieldType tvFieldType = new FieldType(TextField.TypeNotStored);
        tvFieldType.StoreTermVectors = true;
        tvFieldType.StoreTermVectorOffsets = true;
        tvFieldType.StoreTermVectorPositions = true;

        Directory dir = NewDirectory();

        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetEnableChecks(false); // we don't necessarily consume the whole stream because of limiting by startOffset
        Document doc = new Document();
        string TEXT = " f gg h";
        doc.Add(new Field("fld_tv", analyzer.GetTokenStream("fooFld", TEXT), tvFieldType));
        doc.Add(new TextField("fld_notv", analyzer.GetTokenStream("barFld", TEXT)));

        IndexReader reader;
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            writer.AddDocument(doc);
            reader = writer.GetReader();
        }

        try
        {
            Fields tvFields = reader.GetTermVectors().Get(0);
            for (int maxStartOffset = -1; maxStartOffset <= TEXT.Length; maxStartOffset++)
            {
                TokenStream tvStream = TokenSources.GetTokenStream("fld_tv", tvFields, TEXT, analyzer, maxStartOffset);
                TokenStream anaStream = TokenSources.GetTokenStream("fld_notv", tvFields, TEXT, analyzer, maxStartOffset);

                // assert have same tokens, none of which has a start offset > maxStartOffset
                IOffsetAttribute tvOffAtt = tvStream.AddAttribute<IOffsetAttribute>();
                IOffsetAttribute anaOffAtt = anaStream.AddAttribute<IOffsetAttribute>();
                tvStream.Reset();
                anaStream.Reset();
                while (tvStream.IncrementToken())
                {
                    AssertTrue(anaStream.IncrementToken());
                    AssertEquals(tvOffAtt.StartOffset, anaOffAtt.StartOffset);
                    if (maxStartOffset >= 0)
                        AssertTrue(tvOffAtt.StartOffset <= maxStartOffset);
                }

                AssertTrue(anaStream.IncrementToken() == false);
                tvStream.End();
                anaStream.End();
                tvStream.Dispose();
                anaStream.Dispose();
            }
        }
        finally
        {
            reader.Dispose();
        }

        dir.Dispose();
    }
}
