using Lucene.Index;
using Lucene.Search.Spell;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

using IDictionary = Lucene.Search.Spell.IDictionary;

namespace Lucene.Search.Suggest;

public class TestHighFrequencyDictionary : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.Commit();
        writer.Dispose();
        IndexReader ir = DirectoryReader.Open(dir);
        IDictionary dictionary = new HighFrequencyDictionary(ir, "bogus", 0.1F);
        IBytesRefIterator tf = dictionary.GetEntryIterator();
        AssertNull(tf.Next());
        dir.Dispose();
    }
}
