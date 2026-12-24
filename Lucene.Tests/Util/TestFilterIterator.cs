using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestFilterIterator : LuceneTestCase
{
    private static readonly ISet<string> set = Collections.UnmodifiableSet(new TreeSet<string>(DummyArrays.AsList("a", "b", "c")));
    private static void AssertNoMore<T>(IPeekableEnumerator<T> it)
    {
        AssertFalse(it.HasNext());
        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
        AssertFalse(it.HasNext());
    }

    public virtual void TestEmpty()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator(set.GetEnumerator());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator : FilterIterator<string, string>
    {
        public AnonymousFilterIterator(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return false;
        }
    }

    public virtual void TestA1()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator1(set.GetEnumerator());
        AssertTrue(it.HasNext());
        AssertEquals("a", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator1 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator1(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return "a".Equals(s);
        }
    }

    public virtual void TestA2()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator2(set.GetEnumerator());
        // this time without check: assertTrue(it.hasNext());
        AssertEquals("a", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator2 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator2(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return "a".Equals(s);
        }
    }

    public virtual void TestB1()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator3(set.GetEnumerator());
        AssertTrue(it.MoveNext());
        AssertEquals("b", it.Current);
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator3 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator3(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return "b".Equals(s);
        }
    }

    public virtual void TestB2()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator4(set.GetEnumerator());
        // this time without check: assertTrue(it.hasNext());
        AssertEquals("b", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator4 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator4(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return "b".Equals(s);
        }
    }

    public virtual void TestAll1()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator5(set.GetEnumerator());
        AssertTrue(it.MoveNext());
        AssertEquals("a", it.Current);
        AssertTrue(it.MoveNext());
        AssertEquals("b", it.Current);
        AssertTrue(it.MoveNext());
        AssertEquals("c", it.Current);
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator5 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator5(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return true;
        }
    }

    public virtual void TestAll2()
    {
        IPeekableEnumerator<string> it = new AnonymousFilterIterator6(set.GetEnumerator());
        AssertEquals("a", it.Next());
        AssertEquals("b", it.Next());
        AssertEquals("c", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator6 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator6(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return true;
        }
    }

    public virtual void TestUnmodifiable()
    {
        AnonymousFilterIterator7 it = new AnonymousFilterIterator7(set.GetEnumerator());
        AssertEquals("a", it.Next());
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            it.Remove();
        }));
    }

    private sealed class AnonymousFilterIterator7 : FilterIterator<string, string>
    {
        public AnonymousFilterIterator7(IEnumerator<string> baseIterator) : base(baseIterator)
        {
        }

        protected override bool PredicateFunction(string s)
        {
            return true;
        }
    }
}
