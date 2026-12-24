using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestCloseableThreadLocal : LuceneTestCase
{
    public static readonly string TEST_VALUE = "initvaluetest";
    public virtual void TestInitValue()
    {
        InitValueThreadLocal tl = new InitValueThreadLocal();
        string str = (string)(tl.Get());
        AssertEquals(TEST_VALUE, str);
    }

    public virtual void TestNullValue()
    {
        // Tests that null can be set as a valid value (LUCENE-1805). This
        // previously failed in get().
        CloseableThreadLocal<object> ctl = new CloseableThreadLocal<object>();
        ctl.Set(null);
        AssertNull(ctl.Get());
    }

    public virtual void TestDefaultValueWithoutSetting()
    {
        // LUCENE-1805: make sure default get returns null,
        // twice in a row
        CloseableThreadLocal<object> ctl = new CloseableThreadLocal<object>();
        AssertNull(ctl.Get());
    }

    public class InitValueThreadLocal : CloseableThreadLocal<object>
    {
        protected override object InitialValue()
        {
            return TEST_VALUE;
        }
    }
}
