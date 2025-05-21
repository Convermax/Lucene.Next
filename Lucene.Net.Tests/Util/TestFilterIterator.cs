using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
public class TestFilterIterator : LuceneTestCase
{
    private static readonly HashSet<string> set = Collections.UnmodifiableSet(new TreeSet(Arrays.AsList("a", "b", "c")));
    private static void AssertNoMore(IEnumerator<object> it)
    {
        AssertFalse(it.HasNext());
        ExpectThrows(typeof(NoSuchElementException), (() =>
        {
            it.Next();
        }));
        AssertFalse(it.HasNext());
    }

    public virtual void TestEmpty()
    {
        IEnumerator<string> it = new AnonymousFilterIterator(set.GetEnumerator());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return false;
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestA1()
    {
        IEnumerator<string> it = new AnonymousFilterIterator1(set.GetEnumerator());
        AssertTrue(it.HasNext());
        AssertEquals("a", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator1 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return "a".Equals(s);
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestA2()
    {
        IEnumerator<string> it = new AnonymousFilterIterator2(set.GetEnumerator());
        // this time without check: assertTrue(it.hasNext());
        AssertEquals("a", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator2 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return "a".Equals(s);
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestB1()
    {
        IEnumerator<string> it = new AnonymousFilterIterator3(set.GetEnumerator());
        AssertTrue(it.HasNext());
        AssertEquals("b", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator3 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return "b".Equals(s);
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestB2()
    {
        IEnumerator<string> it = new AnonymousFilterIterator4(set.GetEnumerator());
        // this time without check: assertTrue(it.hasNext());
        AssertEquals("b", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator4 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return "b".Equals(s);
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestAll1()
    {
        IEnumerator<string> it = new AnonymousFilterIterator5(set.GetEnumerator());
        AssertTrue(it.HasNext());
        AssertEquals("a", it.Next());
        AssertTrue(it.HasNext());
        AssertEquals("b", it.Next());
        AssertTrue(it.HasNext());
        AssertEquals("c", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator5 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return true;
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestAll2()
    {
        IEnumerator<string> it = new AnonymousFilterIterator6(set.GetEnumerator());
        AssertEquals("a", it.Next());
        AssertEquals("b", it.Next());
        AssertEquals("c", it.Next());
        AssertNoMore(it);
    }

    private sealed class AnonymousFilterIterator6 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return true;
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    public virtual void TestUnmodifiable()
    {
        IEnumerator<string> it = new AnonymousFilterIterator7(set.GetEnumerator());
        AssertEquals("a", it.Next());
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            it.Remove();
        }));
    }

    private sealed class AnonymousFilterIterator7 : FilterIterator<string, string>
    {
        protected override bool PredicateFunction(string s)
        {
            return true;
        }

        public override bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public override void Reset()
        {
            throw new NotImplementedException();
        }

        public override void Dispose()
        {
            throw new NotImplementedException();
        }
    }
}