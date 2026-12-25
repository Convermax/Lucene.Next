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
using static Lucene.Support.MatcherAssert.Matchers;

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
                TriggerOn(SorePoint.BeforeClass);
            }
        }

        public TestRule rule = ((@base, _) => new AnonymousStatement());
        private sealed class AnonymousStatement : Statement
        {
            public override void Evaluate()
            {
                TriggerOn(SorePoint.Rule);
                base.Evaluate();
            }
        }

        /// <summary>
        /// Class initializer block/ default constructor.
        /// </summary>
        public Nested()
        {
            TriggerOn(SorePoint.Initializer);
        }

        [Before]
        public virtual void Before()
        {
            TriggerOn(SorePoint.Before);
        }

        [Fact]
        public virtual void Test()
        {
            TriggerOn(SorePoint.Test);
        }

        [After]
        public virtual void After()
        {
            TriggerOn(SorePoint.After);
        }

        [AfterClass]
        public static void AfterClass()
        {
            if (IsRunningNested())
            {
                TriggerOn(SorePoint.AfterClass);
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
                    case SoreType.Assumption:
                        LuceneTestCase.AssumeTrue(pt.Name(), false);
                        throw new Exception("unreachable");
                    case SoreType.Error:
                        throw new Exception(pt.Name());
                    case SoreType.Failure:
                        Fail(pt.Name());
                        throw new Exception("unreachable");
                }
            }
        }
    }

    public TestReproduceMessage() : base(true)
    {
    }

    [Fact]
    public virtual void TestAssumeBeforeClass()
    {
        type = SoreType.Assumption;
        where = SorePoint.BeforeClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeInitializer()
    {
        type = SoreType.Assumption;
        where = SorePoint.Initializer;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeRule()
    {
        type = SoreType.Assumption;
        where = SorePoint.Rule;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeBefore()
    {
        type = SoreType.Assumption;
        where = SorePoint.Before;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeTest()
    {
        type = SoreType.Assumption;
        where = SorePoint.Test;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeAfter()
    {
        type = SoreType.Assumption;
        where = SorePoint.After;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestAssumeAfterClass()
    {
        type = SoreType.Assumption;
        where = SorePoint.AfterClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), Is(EmptyString()));
    }

    [Fact]
    public virtual void TestFailureBeforeClass()
    {
        type = SoreType.Failure;
        where = SorePoint.BeforeClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Fact]
    public virtual void TestFailureInitializer()
    {
        type = SoreType.Failure;
        where = SorePoint.Initializer;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    internal static void CheckTestName(string syserr, string expectedName)
    {
        MatcherAssert.AssertThat(syserr, ContainsString("NOTE: reproduce with:"));
        MatcherAssert.AssertThat(syserr, ContainsString(" --tests " + expectedName));
    }

    [Fact]
    public virtual void TestFailureRule()
    {
        type = SoreType.Failure;
        where = SorePoint.Rule;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestFailureBefore()
    {
        type = SoreType.Failure;
        where = SorePoint.Before;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestFailureTest()
    {
        type = SoreType.Failure;
        where = SorePoint.Test;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestFailureAfter()
    {
        type = SoreType.Failure;
        where = SorePoint.After;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestFailureAfterClass()
    {
        type = SoreType.Failure;
        where = SorePoint.AfterClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Fact]
    public virtual void TestErrorBeforeClass()
    {
        type = SoreType.Error;
        where = SorePoint.BeforeClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Fact]
    public virtual void TestErrorInitializer()
    {
        type = SoreType.Error;
        where = SorePoint.Initializer;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    [Fact]
    public virtual void TestErrorRule()
    {
        type = SoreType.Error;
        where = SorePoint.Rule;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestErrorBefore()
    {
        type = SoreType.Error;
        where = SorePoint.Before;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestErrorTest()
    {
        type = SoreType.Error;
        where = SorePoint.Test;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestErrorAfter()
    {
        type = SoreType.Error;
        where = SorePoint.After;
        CheckTestName(RunAndReturnSyserr(), typeof(Nested).GetSimpleName() + ".test");
    }

    [Fact]
    public virtual void TestErrorAfterClass()
    {
        type = SoreType.Error;
        where = SorePoint.AfterClass;
        MatcherAssert.AssertThat(RunAndReturnSyserr(), ContainsString("NOTE: reproduce with:"));
    }

    private string RunAndReturnSyserr()
    {
        JUnitCore.RunClasses(typeof(Nested));
        return GetSysErr();
    }
}
