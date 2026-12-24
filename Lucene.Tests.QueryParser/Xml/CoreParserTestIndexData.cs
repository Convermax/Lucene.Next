using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Xml;

internal class CoreParserTestIndexData : IDisposable
{
    internal readonly Lucene.Store.Directory dir;
    internal readonly IndexReader reader;
    internal readonly IndexSearcher searcher;
    internal CoreParserTestIndexData(Analyzer analyzer)
    {
        System.IO.StreamReader d = new System.IO.StreamReader(new System.IO.StreamReader(typeof(TestCoreParser).GetResourceAsStream("reuters21578.txt"), StandardCharsets.US_ASCII));
        dir = LuceneTestCase.NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, LuceneTestCase.NewIndexWriterConfig(analyzer));
        string line = d.ReadLine();
        while (line != null)
        {
            int endOfDate = line.IndexOf('\t');
            string date = line.Substring(0, endOfDate).Trim();
            string content = line.Substring(endOfDate).Trim();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(LuceneTestCase.NewTextField("date", date, Field.Store.YES));
            doc.Add(LuceneTestCase.NewTextField("contents", content, Field.Store.YES));
            doc.Add(new IntPoint("date3", int.Parse(date)));
            writer.AddDocument(doc);
            line = d.ReadLine();
        }

        d.Dispose();
        writer.Dispose();
        reader = DirectoryReader.Open(dir);
        searcher = LuceneTestCase.NewSearcher(reader, false);
    }

    public virtual void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
    }
}
