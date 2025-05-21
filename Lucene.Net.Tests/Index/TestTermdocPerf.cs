using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
internal class RepeatingTokenizer : Tokenizer
{
    private readonly Random random;
    private readonly float percentDocs;
    private readonly int maxTF;
    private int num;
    internal CharTermAttribute termAtt;
    internal string value;
    public RepeatingTokenizer(string val, Random random, float percentDocs, int maxTF) : base()
    {
        this.value = val;
        this.random = random;
        this.percentDocs = percentDocs;
        this.maxTF = maxTF;
        this.termAtt = AddAttribute(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        num--;
        if (num >= 0)
        {
            ClearAttributes();
            termAtt.Append(value);
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        if (random.NextFloat() < percentDocs)
        {
            num = random.NextInt(maxTF) + 1;
        }
        else
        {
            num = 0;
        }
    }
}

public class TestTermdocPerf : LuceneTestCase
{
    internal virtual void AddDocs(Random random, Org.Apache.Lucene.Store.Directory dir, int ndocs, string field, string val, int maxTF, float percentDocs)
    {
        Analyzer analyzer = new AnonymousAnalyzer(val, random, percentDocs, maxTF);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField(field, val, Field.Store.NO));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(100).SetMergePolicy(NewLogMergePolicy(100)));
        for (int i = 0; i < ndocs; i++)
        {
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new RepeatingTokenizer(val, random, percentDocs, maxTF));
        }

        private readonly string val;
        private readonly Random random;
        private readonly float percentDocs;
        private readonly int maxTF;
        public AnonymousAnalyzer(string val, Random random, float percentDocs, int maxTF)
        {
            this.val = val;
            this.random = random;
            this.percentDocs = percentDocs;
            this.maxTF = maxTF;
        }
    }

    public virtual int DoTest(int iter, int ndocs, int maxTF, float percentDocs)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        long start = System.NanoTime();
        AddDocs(Random(), dir, ndocs, "foo", "val", maxTF, percentDocs);
        long end = System.NanoTime();
        if (VERBOSE)
            System.@out.Println("milliseconds for creation of " + ndocs + " docs = " + TimeUnit.NANOSECONDS.ToMillis(end - start));
        IndexReader reader = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum tenum = MultiTerms.GetTerms(reader, "foo").GetEnumerator();
        start = System.NanoTime();
        int ret = 0;
        PostingsEnum tdocs = null;
        Random random = new Random(Random().NextLong());
        for (int i = 0; i < iter; i++)
        {
            tenum.SeekCeil(new BytesRef("val"));
            tdocs = TestUtil.Docs(random, tenum, tdocs, PostingsEnum.NONE);
            while (tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                ret += tdocs.DocID();
            }
        }

        end = System.NanoTime();
        if (VERBOSE)
            System.@out.Println("milliseconds for " + iter + " TermDocs iteration: " + TimeUnit.NANOSECONDS.ToMillis(end - start));
        return ret;
    }

    public virtual void TestTermDocPerf()
    {
    }
}