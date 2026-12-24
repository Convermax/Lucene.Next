using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestTerm : LuceneTestCase
{
    public virtual void TestEquals()
    {
        Term @base = new Term("same", "same");
        Term same = new Term("same", "same");
        Term differentField = new Term("different", "same");
        Term differentText = new Term("same", "different");
        string differentType = "AString";
        AssertEquals(@base, @base);
        AssertEquals(@base, same);
        AssertFalse(@base.Equals(differentField));
        AssertFalse(@base.Equals(differentText));
        AssertFalse(@base.Equals(differentType));
    }
}
