using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexCommit : LuceneTestCase
{
    public virtual void TestEqualsHashCode()
    {
        // LUCENE-2417: equals and hashCode() impl was inconsistent
        Directory dir = NewDirectory();
        IndexCommit ic1 = new AnonymousIndexCommit(dir);
        IndexCommit ic2 = new AnonymousIndexCommit1(dir);
        AssertEquals(ic1, ic2);
        AssertEquals("hash codes are not equals", ic1.GetHashCode(), ic2.GetHashCode());
        dir.Dispose();
    }

    private sealed class AnonymousIndexCommit : IndexCommit
    {
        public override string SegmentsFileName => "a";

        public override Directory Directory => dir;

        public override ICollection<string> FileNames => null;

        public override void Delete()
        {
        }

        public override long Generation => 0;

        public override Dictionary<string, string> UserData => null;

        public override bool IsDeleted => false;

        public override int SegmentCount => 2;

        private readonly // LUCENE-2417: equals and hashCode() impl was inconsistent
        Directory dir;
        public AnonymousIndexCommit(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Directory dir)
        {
            this.dir = dir;
        }
    }

    private sealed class AnonymousIndexCommit1 : IndexCommit
    {
        public override string SegmentsFileName => "b";

        public override Directory Directory => dir;

        public override ICollection<string> FileNames => null;

        public override void Delete()
        {
        }

        public override long Generation => 0;

        public override Dictionary<string, string> UserData => null;

        public override bool IsDeleted => false;

        public override int SegmentCount => 2;

        private readonly // LUCENE-2417: equals and hashCode() impl was inconsistent
        Directory dir;
        public AnonymousIndexCommit1(// LUCENE-2417: equals and hashCode() impl was inconsistent
        Directory dir)
        {
            this.dir = dir;
        }
    }
}
