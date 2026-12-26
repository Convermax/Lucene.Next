using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Analysis;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Highlight;

public class TestHighlighterPhrase : LuceneTestCase
{
    private static readonly string field = "text";

    public virtual void TestConcurrentPhrase()
    {
        string TEXT = "the fox jumped";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectors = true;
            document.Add(new Field(field, new TokenStreamConcurrent(), customType));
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
            PhraseQuery phraseQuery = new PhraseQuery(field, "fox", "jumped");
            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals(highlighter.GetBestFragment(new TokenStreamConcurrent(), TEXT), highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestConcurrentSpan()
    {
        string TEXT = "the fox jumped";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        try
        {
            Document document = new Document();

            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectors = true;
            document.Add(new Field(field, new TokenStreamConcurrent(), customType));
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
            Query phraseQuery = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(field, "fox")), new SpanTermQuery(new Term(field, "jumped")) }, 0, true);
            FixedBitSet bitset = indexSearcher.Search(phraseQuery, FixedBitSetCollector.CreateManager(indexReader.MaxDoc));
            AssertEquals(1, bitset.Cardinality());
            int maxDoc = indexReader.MaxDoc;
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            for (int position = bitset.NextSetBit(0); position < maxDoc - 1; position = bitset.NextSetBit(position + 1))
            {
                AssertEquals(0, position);
                TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(position), -1);
                AssertEquals(highlighter.GetBestFragment(new TokenStreamConcurrent(), TEXT), highlighter.GetBestFragment(tokenStream, TEXT));
            }
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestSparsePhrase()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        try
        {
            Document document = new Document();

            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectors = true;
            document.Add(new Field(field, new TokenStreamSparse(), customType));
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
            PhraseQuery phraseQuery = new PhraseQuery(field, "did", "jump");
            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(0, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals(highlighter.GetBestFragment(new TokenStreamSparse(), TEXT), highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestSparsePhraseWithNoPositions()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        try
        {
            Document document = new Document();

            FieldType customType = new FieldType(TextField.TypeStored);
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectors = true;
            document.Add(new Field(field, TEXT, customType));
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
            PhraseQuery phraseQuery = new PhraseQuery(1, field, "did", "jump");
            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(1, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals("the fox <B>did</B> not <B>jump</B>", highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestSparseSpan()
    {
        string TEXT = "the fox did not jump";
        Directory directory = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        try
        {
            Document document = new Document();
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectorOffsets = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectors = true;
            document.Add(new Field(field, new TokenStreamSparse(), customType));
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
            Query phraseQuery = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(field, "did")), new SpanTermQuery(new Term(field, "jump")) }, 0, true);

            TopDocs hits = indexSearcher.Search(phraseQuery, 1);
            AssertEquals(0, hits.TotalHits.Value);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
            TokenStream tokenStream = TokenSources.GetTermVectorTokenStreamOrNull(field, indexReader.GetTermVectors().Get(0), -1);
            AssertEquals(highlighter.GetBestFragment(new TokenStreamSparse(), TEXT), highlighter.GetBestFragment(tokenStream, TEXT));
        }
        finally
        {
            indexReader.Dispose();
            directory.Dispose();
        }
    }

    // shows the need to sum the increments in WeightedSpanTermExtractor
    public virtual void TestStopWords()
    {
        MockAnalyzer stopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        string TEXT = "the ab the the cd the the the ef the";
        Directory directory = NewDirectory();
        using (IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(stopAnalyzer)))
        {
            Document document = new Document();
            document.Add(NewTextField(field, TEXT, Field.Store.Yes));
            indexWriter.AddDocument(document);
        }

        try
        {
            using (IndexReader indexReader = DirectoryReader.Open(directory))
            {
                AssertEquals(1, indexReader.NumDocs);
                IndexSearcher indexSearcher = NewSearcher(indexReader);
                // equivalent of "ab the the cd the the the ef"
                PhraseQuery phraseQuery = new PhraseQuery.Builder().Add(new Term(field, "ab"), 0).Add(new Term(field, "cd"), 3).Add(new Term(field, "ef"), 7).Build();

                TopDocs hits = indexSearcher.Search(phraseQuery, 100);
                AssertEquals(1, hits.TotalHits.Value);
                Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
                AssertEquals(1, highlighter.GetBestFragments(stopAnalyzer, field, TEXT, 10).Length);
            }
        }
        finally
        {
            directory.Dispose();
        }
    }

    // shows the need to require inOrder if getSlop() == 0, not if final slop == 0
    // in WeightedSpanTermExtractor
    public virtual void TestInOrderWithStopWords()
    {
        MockAnalyzer stopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        string TEXT = "the cd the ab the the the the the the the ab the cd the";
        Directory directory = NewDirectory();
        using (IndexWriter indexWriter = new IndexWriter(directory, NewIndexWriterConfig(stopAnalyzer)))
        {
            Document document = new Document();
            document.Add(NewTextField(field, TEXT, Field.Store.Yes));
            indexWriter.AddDocument(document);
        }

        try
        {
            using (IndexReader indexReader = DirectoryReader.Open(directory))
            {
                AssertEquals(1, indexReader.NumDocs);
                IndexSearcher indexSearcher = NewSearcher(indexReader);
                // equivalent of "ab the cd"
                PhraseQuery phraseQuery = new PhraseQuery.Builder().Add(new Term(field, "ab"), 0).Add(new Term(field, "cd"), 2).Build();

                TopDocs hits = indexSearcher.Search(phraseQuery, 100);
                AssertEquals(1, hits.TotalHits.Value);
                Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new SimpleHTMLEncoder(), new QueryScorer(phraseQuery));
                string[] frags = highlighter.GetBestFragments(stopAnalyzer, field, TEXT, 10);
                AssertEquals(1, frags.Length);
                AssertTrue("contains <B>ab</B> the <B>cd</B>", (frags[0].Contains("<B>ab</B> the <B>cd</B>")));
                AssertTrue("does not contain <B>cd</B> the <B>ab</B>", (!frags[0].Contains("<B>cd</B> the <B>ab</B>")));
            }
        }
        finally
        {
            directory.Dispose();
        }
    }

    private sealed class TokenStreamSparse : TokenStream
    {
        private Token[] tokens;

        private int i = -1;

        private readonly ICharTermAttribute termAttribute;
        private readonly IOffsetAttribute offsetAttribute;
        private readonly IPositionIncrementAttribute positionIncrementAttribute;

        public TokenStreamSparse()
        {
            termAttribute = AddAttribute<ICharTermAttribute>();
            offsetAttribute = AddAttribute<IOffsetAttribute>();
            positionIncrementAttribute = AddAttribute<IPositionIncrementAttribute>();
            Reset();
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
            this.tokens = new Token[] { new Token("the", 0, 3), new Token("fox", 4, 7), new Token("did", 8, 11), new Token("jump", 16, 20) };
            this.tokens[3].PositionIncrement = 2;
        }
    }

    private sealed class TokenStreamConcurrent : TokenStream
    {
        private Token[] tokens;

        private int i = -1;

        private readonly ICharTermAttribute termAttribute;
        private readonly IOffsetAttribute offsetAttribute;
        private readonly IPositionIncrementAttribute positionIncrementAttribute;

        public TokenStreamConcurrent()
        {
            termAttribute = AddAttribute<ICharTermAttribute>();
            offsetAttribute = AddAttribute<IOffsetAttribute>();
            positionIncrementAttribute = AddAttribute<IPositionIncrementAttribute>();
            Reset();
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
            this.tokens = new Token[] { new Token("the", 0, 3), new Token("fox", 4, 7), new Token("jump", 8, 14), new Token("jumped", 8, 14) };
            this.tokens[3].PositionIncrement = 0;
        }
    }
}
