using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestPendingDeletes : LuceneTestCase
{
    protected virtual PendingDeletes NewPendingDeletes(SegmentCommitInfo commitInfo)
    {
        return new PendingDeletes(commitInfo);
    }

    public virtual void TestDeleteDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "test", 10, false, false, Codec.GetDefault(), Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        PendingDeletes deletes = NewPendingDeletes(commitInfo);
        AssertNull(deletes.GetLiveDocs());
        int docToDelete = TestUtil.NextInt(Random(), 0, 7);
        AssertTrue(deletes.Delete(docToDelete));
        AssertNotNull(deletes.GetLiveDocs());
        AssertEquals(1, deletes.NumPendingDeletes());
        Bits liveDocs = deletes.GetLiveDocs();
        AssertFalse(liveDocs[docToDelete]);
        // delete again
        AssertFalse(deletes.Delete(docToDelete));
        AssertTrue(liveDocs[8]);
        AssertTrue(deletes.Delete(8));
        // we have a snapshot
        AssertTrue(liveDocs[8]);
        AssertEquals(2, deletes.NumPendingDeletes());
        AssertTrue(liveDocs[9]);
        AssertTrue(deletes.Delete(9));
        AssertTrue(liveDocs[9]);
        // now make sure new live docs see the deletions
        liveDocs = deletes.GetLiveDocs();
        AssertFalse(liveDocs[9]);
        AssertFalse(liveDocs[8]);
        AssertFalse(liveDocs[docToDelete]);
        AssertEquals(3, deletes.NumPendingDeletes());
        dir.Dispose();
    }

    public virtual void TestWriteLiveDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "test", 6, false, false, Codec.GetDefault(), Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        PendingDeletes deletes = NewPendingDeletes(commitInfo);
        AssertFalse(deletes.WriteLiveDocs(dir));
        AssertEquals(0, dir.ListAll().Length);
        bool secondDocDeletes = Random().NextBoolean();
        deletes.Delete(5);
        if (secondDocDeletes)
        {
            deletes.GetLiveDocs();
            deletes.Delete(2);
        }

        AssertEquals(-1, commitInfo.GetDelGen());
        AssertEquals(0, commitInfo.GetDelCount());
        AssertEquals(secondDocDeletes ? 2 : 1, deletes.NumPendingDeletes());
        AssertTrue(deletes.WriteLiveDocs(dir));
        AssertEquals(1, dir.ListAll().Length);
        Bits liveDocs = Codec.GetDefault().LiveDocsFormat().ReadLiveDocs(dir, commitInfo, IOContext.DEFAULT);
        AssertFalse(liveDocs[5]);
        if (secondDocDeletes)
        {
            AssertFalse(liveDocs[2]);
        }
        else
        {
            AssertTrue(liveDocs[2]);
        }

        AssertTrue(liveDocs[0]);
        AssertTrue(liveDocs[1]);
        AssertTrue(liveDocs[3]);
        AssertTrue(liveDocs[4]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(secondDocDeletes ? 2 : 1, commitInfo.GetDelCount());
        AssertEquals(1, commitInfo.GetDelGen());
        deletes.Delete(0);
        AssertTrue(deletes.WriteLiveDocs(dir));
        AssertEquals(2, dir.ListAll().Length);
        liveDocs = Codec.GetDefault().LiveDocsFormat().ReadLiveDocs(dir, commitInfo, IOContext.DEFAULT);
        AssertFalse(liveDocs[5]);
        if (secondDocDeletes)
        {
            AssertFalse(liveDocs[2]);
        }
        else
        {
            AssertTrue(liveDocs[2]);
        }

        AssertFalse(liveDocs[0]);
        AssertTrue(liveDocs[1]);
        AssertTrue(liveDocs[3]);
        AssertTrue(liveDocs[4]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(secondDocDeletes ? 3 : 2, commitInfo.GetDelCount());
        AssertEquals(2, commitInfo.GetDelGen());
        dir.Dispose();
    }

    public virtual void TestIsFullyDeleted()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "test", 3, false, false, Codec.GetDefault(), Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        FieldInfos fieldInfos = FieldInfos.EMPTY;
        si.GetCodec().FieldInfosFormat().Write(dir, si, "", fieldInfos, IOContext.DEFAULT);
        PendingDeletes deletes = NewPendingDeletes(commitInfo);
        for (int i = 0; i < 3; i++)
        {
            AssertTrue(deletes.Delete(i));
            if (Random().NextBoolean())
            {
                AssertTrue(deletes.WriteLiveDocs(dir));
            }

            AssertEquals(i == 2, deletes.IsFullyDeleted((() => null)));
        }
    }
}