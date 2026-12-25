using System.Globalization;
using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Xml;

internal class CoreParserTestIndexData : IDisposable
{
    internal readonly Lucene.Store.Directory dir;
    internal readonly IndexReader reader;
    internal readonly IndexSearcher searcher;

    internal CoreParserTestIndexData(Analyzer analyzer)
    {
        using StreamReader d = new StreamReader(typeof(TestCoreParser).GetResourceAsStream("reuters21578.txt"), Encoding.ASCII);
        dir = LuceneTestCase.NewDirectory();
        using (IndexWriter writer = new IndexWriter(dir, LuceneTestCase.NewIndexWriterConfig(analyzer)))
        {
            string line = d.ReadLine();
            while (line != null)
            {
                int endOfDate = line.IndexOf('\t');
                string date = line.Substring(0, endOfDate).Trim();
                string content = line.Substring(endOfDate).Trim();
                Document doc = new Document();
                doc.Add(LuceneTestCase.NewTextField("date", date, Field.Store.Yes));
                doc.Add(LuceneTestCase.NewTextField("contents", content, Field.Store.Yes));
                doc.Add(new IntPoint("date3", int.Parse(date, CultureInfo.InvariantCulture)));
                writer.AddDocument(doc);
                line = d.ReadLine();
            }
        }

        reader = DirectoryReader.Open(dir);
        searcher = LuceneTestCase.NewSearcher(reader, false);
    }

    public virtual void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
    }
}
