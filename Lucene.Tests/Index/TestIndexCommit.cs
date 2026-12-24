using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexCommit : LuceneTestCase
{
    public virtual void TestEqualsHashCode()
    {
        // LUCENE-2417: equals and hashCode() impl was inconsistent
        Lucene.Store.Directory dir = NewDirectory();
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

        public override Lucene.Store.Directory GetDirectory()
        {
            return dir;
        }

        public override ICollection<string> GetFileNames()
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
        Lucene.Store.Directory dir;
        public AnonymousIndexCommit(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Lucene.Store.Directory dir)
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

        public override Lucene.Store.Directory GetDirectory()
        {
            return dir;
        }

        public override ICollection<string> GetFileNames()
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
        Lucene.Store.Directory dir;
        public AnonymousIndexCommit1(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Lucene.Store.Directory dir)
        {
            this.dir = dir;
        }
    }
}
