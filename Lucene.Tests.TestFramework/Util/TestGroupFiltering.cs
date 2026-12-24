using J2N;

namespace Lucene.Tests.Util;

public class TestGroupFiltering : LuceneTestCase
{
    [TestGroup(enabled: false)]
    public class FooAttribute : System.Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class BarAttribute : System.Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class JiraAttribute : System.Attribute
    {
        public string bug { get; private init; }

        public JiraAttribute(string bug)
        {
            this.bug = bug;
        }
    }

    [Foo]
    public virtual void TestFoo()
    {
    }

    [Foo]
    [Bar]
    public virtual void TestFooBar()
    {
    }

    [Bar]
    public virtual void TestBar()
    {
    }

    [Jira(bug: "JIRA bug reference")]
    public virtual void TestJira()
    {
    }
}
