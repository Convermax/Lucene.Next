namespace Lucene.Tests.Util;

public class TestGroupFiltering : LuceneTestCase
{
    [TestGroup(enabled: false)]
    public class FooAttribute : Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class BarAttribute : Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class JiraAttribute : Attribute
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
