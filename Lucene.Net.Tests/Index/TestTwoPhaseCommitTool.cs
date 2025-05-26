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

namespace Org.Apache.Lucene.Index;
public class TestTwoPhaseCommitTool : LuceneTestCase
{
    private class TwoPhaseCommitImpl : TwoPhaseCommit
    {
        internal static bool commitCalled = false;
        internal readonly bool failOnPrepare;
        internal readonly bool failOnCommit;
        internal readonly bool failOnRollback;
        internal bool rollbackCalled = false;
        public TwoPhaseCommitImpl(bool failOnPrepare, bool failOnCommit, bool failOnRollback)
        {
            this.failOnPrepare = failOnPrepare;
            this.failOnCommit = failOnCommit;
            this.failOnRollback = failOnRollback;
        }

        public virtual long PrepareCommit()
        {
            return PrepareCommit(null);
        }

        public virtual long PrepareCommit(Dictionary<string, string> commitData)
        {
            AssertFalse("commit should not have been called before all prepareCommit were", commitCalled);
            if (failOnPrepare)
            {
                throw new System.IO.IOException("failOnPrepare");
            }

            return 1;
        }

        public virtual long Commit()
        {
            return Commit(null);
        }

        public virtual long Commit(Dictionary<string, string> commitData)
        {
            commitCalled = true;
            if (failOnCommit)
            {
                throw new Exception("failOnCommit");
            }

            return 1;
        }

        public virtual void Rollback()
        {
            rollbackCalled = true;
            if (failOnRollback)
            {
                throw new Exception("failOnRollback");
            }
        }
    }

    public override void SetUp()
    {
        base.SetUp();
        // reset count before every test
        TwoPhaseCommitImpl.commitCalled = false;
    }

    public virtual void TestPrepareThenCommit()
    {
        // tests that prepareCommit() is called on all objects before commit()
        TwoPhaseCommitImpl[] objects = new TwoPhaseCommitImpl[2];
        for (int i = 0; i < objects.Length; i++)
        {
            objects[i] = new TwoPhaseCommitImpl(false, false, false);
        }

        // following call will fail if commit() is called before all prepare() were
        TwoPhaseCommitTool.Execute(objects);
    }

    public virtual void TestRollback()
    {
        // tests that rollback is called if failure occurs at any stage
        // between [3, 10]
        int numObjects = Random().NextInt(8) + 3;
        TwoPhaseCommitImpl[] objects = new TwoPhaseCommitImpl[numObjects];
        for (int i = 0; i < objects.Length; i++)
        {
            bool failOnPrepare = Random().NextBoolean();
            // we should not hit failures on commit usually
            bool failOnCommit = Random().NextDouble() < 0.05;
            bool railOnRollback = Random().NextBoolean();
            objects[i] = new TwoPhaseCommitImpl(failOnPrepare, failOnCommit, railOnRollback);
        }

        bool anyFailure = false;
        try
        {
            TwoPhaseCommitTool.Execute(objects);
        }
        catch (Exception t)
        {
            anyFailure = true;
        }

        if (anyFailure)
        {
            // if any failure happened, ensure that rollback was called on all.
            foreach (TwoPhaseCommitImpl tpc in objects)
            {
                AssertTrue("rollback was not called while a failure occurred during the 2-phase commit", tpc.rollbackCalled);
            }
        }
    }

    public virtual void TestNullTPCs()
    {
        // between [3, 6]
        int numObjects = Random().NextInt(4) + 3;
        TwoPhaseCommit[] tpcs = new TwoPhaseCommit[numObjects];
        bool setNull = false;
        for (int i = 0; i < tpcs.Length; i++)
        {
            bool isNull = Random().NextDouble() < 0.3;
            if (isNull)
            {
                setNull = true;
                tpcs[i] = null;
            }
            else
            {
                tpcs[i] = new TwoPhaseCommitImpl(false, false, false);
            }
        }

        if (!setNull)
        {
            // none of the TPCs were picked to be null, pick one at random
            int idx = Random().NextInt(numObjects);
            tpcs[idx] = null;
        }

        // following call would fail if TPCTool won't handle null TPCs properly
        TwoPhaseCommitTool.Execute(tpcs);
    }
}