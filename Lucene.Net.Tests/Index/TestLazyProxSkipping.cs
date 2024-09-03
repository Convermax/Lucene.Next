using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestLazyProxSkipping : LuceneTestCase
{
    private IndexSearcher searcher;
    private int seeksCounter = 0;
    private string field = "tokens";
    private string term1 = "xx";
    private string term2 = "yy";
    private string term3 = "zz";
    private class SeekCountingDirectory : MockDirectoryWrapper
    {
        public SeekCountingDirectory(Org.Apache.Lucene.Store.Directory @delegate) : base(Random(), @delegate)
        {
        }

        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            IndexInput ii = base.OpenInput(name, context);
            if (name.EndsWith(".prx") || name.EndsWith(".pos"))
            {
                // of seek()
                ii = new SeeksCountingStream(ii);
            }

            return ii;
        }
    }

    private void CreateIndex(int numHits)
    {
        int numDocs = 500;
        Analyzer analyzer = new AnonymousAnalyzer();
        Org.Apache.Lucene.Store.Directory directory = new SeekCountingDirectory(new ByteBuffersDirectory());
        // note: test explicitly disables payloads
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(false)));
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string content;
            if (i % (numDocs / numHits) == 0)
            {
                // add a document that matches the query "term1 term2"
                content = this.term1 + " " + this.term2;
            }
            else if (i % 15 == 0)
            {
                // add a document that only contains term1
                content = this.term1 + " " + this.term1;
            }
            else
            {
                // add a document that contains term2 but not term 1
                content = this.term3 + " " + this.term2;
            }

            doc.Add(NewTextField(this.field, content, Field.Store.YES));
            writer.AddDocument(doc);
        }

        // make sure the index has only a single segment
        writer.ForceMerge(1);
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(directory));
        this.searcher = NewSearcher(reader);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    private ScoreDoc[] Search()
    {
        // create PhraseQuery "term1 term2" and search
        PhraseQuery pq = new PhraseQuery(field, term1, term2);
        return this.searcher.Search(pq, 1000).scoreDocs;
    }

    private void PerformTest(int numHits)
    {
        CreateIndex(numHits);
        this.seeksCounter = 0;
        ScoreDoc[] hits = Search();
        // verify that the right number of docs was found
        AssertEquals(numHits, hits.Length);
        // check if the number of calls of seek() does not exceed the number of hits
        AssertTrue(this.seeksCounter > 0);
        AssertTrue("seeksCounter=" + this.seeksCounter + " numHits=" + numHits, this.seeksCounter <= numHits + 1);
        searcher.GetIndexReader().Dispose();
    }

    public virtual void TestLazySkipping()
    {
        string fieldFormat = TestUtil.GetPostingsFormat(this.field);
        AssumeFalse("This test cannot run with Direct postings format", fieldFormat.Equals("Direct"));
        AssumeFalse("This test cannot run with SimpleText postings format", fieldFormat.Equals("SimpleText"));
        // are performed
        PerformTest(5);
        PerformTest(10);
    }

    public virtual void TestSeek()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(this.field, "a b", Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        PostingsEnum tp = MultiTerms.GetTermPostingsEnum(reader, this.field, new BytesRef("b"));
        for (int i = 0; i < 10; i++)
        {
            tp.NextDoc();
            AssertEquals(tp.DocID(), i);
            AssertEquals(tp.NextPosition(), 1);
        }

        tp = MultiTerms.GetTermPostingsEnum(reader, this.field, new BytesRef("a"));
        for (int i = 0; i < 10; i++)
        {
            tp.NextDoc();
            AssertEquals(tp.DocID(), i);
            AssertEquals(tp.NextPosition(), 0);
        }

        reader.Dispose();
        directory.Dispose();
    }

    // of invocations of seek()
    internal class SeeksCountingStream : FilterIndexInput
    {
        internal SeeksCountingStream(IndexInput input) : base("SeekCountingStream(" + input + ")", input)
        {
        }

        public override void Seek(long pos)
        {
            this.seeksCounter++;
            @in.Seek(pos);
        }

        public override SeeksCountingStream Clone()
        {
            return new SeeksCountingStream(@in.Clone());
        }
    }
}