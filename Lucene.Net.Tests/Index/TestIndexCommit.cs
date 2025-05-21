using Org.Apache.Lucene.Store;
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
public class TestIndexCommit : LuceneTestCase
{
    public virtual void TestEqualsHashCode()
    {
        // LUCENE-2417: equals and hashCode() impl was inconsistent
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        IndexCommit ic1 = new AnonymousIndexCommit(dir);
        IndexCommit ic2 = new AnonymousIndexCommit1(dir);
        AssertEquals(ic1, ic2);
        AssertEquals("hash codes are not equals", ic1.GetHashCode(), ic2.GetHashCode());
        dir.Dispose();
    }

    private sealed class AnonymousIndexCommit : IndexCommit
    {
        public override string GetSegmentsFileName()
        {
            return "a";
        }

        public override Org.Apache.Lucene.Store.Directory GetDirectory()
        {
            return dir;
        }

        public override Collection<string> GetFileNames()
        {
            return null;
        }

        public override void Delete()
        {
        }

        public override long GetGeneration()
        {
            return 0;
        }

        public override Dictionary<string, string> GetUserData()
        {
            return null;
        }

        public override bool IsDeleted()
        {
            return false;
        }

        public override int GetSegmentCount()
        {
            return 2;
        }

        private readonly // LUCENE-2417: equals and hashCode() impl was inconsistent
        Org.Apache.Lucene.Store.Directory dir;
        public AnonymousIndexCommit(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Org.Apache.Lucene.Store.Directory dir)
        {
            this.dir = dir;
        }
    }

    private sealed class AnonymousIndexCommit1 : IndexCommit
    {
        public override string GetSegmentsFileName()
        {
            return "b";
        }

        public override Org.Apache.Lucene.Store.Directory GetDirectory()
        {
            return dir;
        }

        public override Collection<string> GetFileNames()
        {
            return null;
        }

        public override void Delete()
        {
        }

        public override long GetGeneration()
        {
            return 0;
        }

        public override Dictionary<string, string> GetUserData()
        {
            return null;
        }

        public override bool IsDeleted()
        {
            return false;
        }

        public override int GetSegmentCount()
        {
            return 2;
        }

        private readonly // LUCENE-2417: equals and hashCode() impl was inconsistent
        Org.Apache.Lucene.Store.Directory dir;
        public AnonymousIndexCommit1(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Org.Apache.Lucene.Store.Directory dir)
        {
            this.dir = dir;
        }
    }
}