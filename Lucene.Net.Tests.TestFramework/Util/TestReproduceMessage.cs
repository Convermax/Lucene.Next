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
using static System.MatcherAssert.AssertMethods;

namespace Lucene.Tests.Util;
public class TestReproduceMessage : WithNestedTests
{
    public static SorePoint where;
    public static SoreType type;
    public class Nested : AbstractNestedTest
    {
        [BeforeClass]
        public static void BeforeClass()
        {
            if (IsRunningNested())
            {
                TriggerOn(SorePoint.BEFORE_CLASS);
            }
        }

        public TestRule rule = ((@base, _) => new AnonymousStatement());
        private sealed class AnonymousStatement : Statement
        {
            public override void Evaluate()
            {
                TriggerOn(SorePoint.RULE);
                base.Evaluate();
            }
        }

        /// <summary>
        /// Class initializer block/ default constructor.
        /// </summary>
        public Nested()
        {
            TriggerOn(SorePoint.INITIALIZER);
        }

        [Before]
        public virtual void Before()
        {
            TriggerOn(SorePoint.BEFORE);
        }

        [Test]
        public virtual void Test()
        {
            TriggerOn(SorePoint.TEST);
        }

        [After]
        public virtual void After()
        {
            TriggerOn(SorePoint.AFTER);
        }

        [AfterClass]
        public static void AfterClass()
        {
            if (IsRunningNested())
            {
                TriggerOn(SorePoint.AFTER_CLASS);
            }
        }

        /// <summary>
        /// </summary>
        private static void TriggerOn(SorePoint pt)
        {
            if (pt == where)
            {
                switch (type)
                {
                    case SoreType.ASSUMPTION:
                        LuceneTestCase.AssumeTrue(pt.ToString(), false);
                        throw new Exception("unreachable");
                    case SoreType.ERROR:
                        throw new Exception(pt.ToString());
                    case SoreType.FAILURE:
                        Fail(pt.ToString());
                        throw new Exception("unreachable");
                }
            }
        }
    }

    public TestReproduceMessage() : base(true)
    {
    }

    [Test]
    public virtual void TestAssumeBeforeClass()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.BEFORE_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeInitializer()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.INITIALIZER;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeRule()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.RULE;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeBefore()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.BEFORE;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeTest()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.TEST;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeAfter()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.AFTER;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestAssumeAfterClass()
    {
        type = SoreType.ASSUMPTION;
        where = SorePoint.AFTER_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Test]
    public virtual void TestFailureBeforeClass()
    {
        type = SoreType.FAILURE;
        where = SorePoint.BEFORE_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Test]
    public virtual void TestFailureInitializer()
    {
        type = SoreType.FAILURE;
        where = SorePoint.INITIALIZER;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    internal static void CheckTestName(string syserr, string expectedName)
    {
        MatcherAssert.AssertThat(syserr, ContainsString("NOTE: reproduce with:"));
        MatcherAssert.AssertThat(syserr, ContainsString(" --tests " + expectedName));
    }

    [Test]
    public virtual void TestFailureRule()
    {
        type = SoreType.FAILURE;
        where = SorePoint.RULE;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestFailureBefore()
    {
        type = SoreType.FAILURE;
        where = SorePoint.BEFORE;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestFailureTest()
    {
        type = SoreType.FAILURE;
        where = SorePoint.TEST;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestFailureAfter()
    {
        type = SoreType.FAILURE;
        where = SorePoint.AFTER;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestFailureAfterClass()
    {
        type = SoreType.FAILURE;
        where = SorePoint.AFTER_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Test]
    public virtual void TestErrorBeforeClass()
    {
        type = SoreType.ERROR;
        where = SorePoint.BEFORE_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Test]
    public virtual void TestErrorInitializer()
    {
        type = SoreType.ERROR;
        where = SorePoint.INITIALIZER;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Test]
    public virtual void TestErrorRule()
    {
        type = SoreType.ERROR;
        where = SorePoint.RULE;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestErrorBefore()
    {
        type = SoreType.ERROR;
        where = SorePoint.BEFORE;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestErrorTest()
    {
        type = SoreType.ERROR;
        where = SorePoint.TEST;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestErrorAfter()
    {
        type = SoreType.ERROR;
        where = SorePoint.AFTER;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Test]
    public virtual void TestErrorAfterClass()
    {
        type = SoreType.ERROR;
        where = SorePoint.AFTER_CLASS;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    private string RunAndReturnSyserr()
    {
        JUnitCore.RunClasses(typeof(Nested));
        return GetSysErr();
    }
}