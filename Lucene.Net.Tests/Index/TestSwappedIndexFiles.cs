using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Index;
[SuppressFileSystems("ExtrasFS")]
public class TestSwappedIndexFiles : LuceneTestCase
{
    public virtual void Test()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Store.Directory dir2 = NewDirectory();
        // Disable CFS 80% of the time so we can truncate individual files, but the other 20% of the
        // time we test truncation of .cfs/.cfe too:
        bool useCFS = Random().NextInt(5) == 1;
        // Use LineFileDocs so we (hopefully) get most Lucene features
        // tested, e.g. IntPoint was recently added to it:
        LineFileDocs docs = new LineFileDocs(Random());
        Lucene.Document.Document doc = docs.NextDoc();
        int seed = Random().NextInt();
        IndexOneDoc(seed, dir1, doc, useCFS);
        IndexOneDoc(seed, dir2, doc, useCFS);
        SwapFiles(dir1, dir2);
        dir1.Dispose();
        dir2.Dispose();
    }

    private void IndexOneDoc(int seed, Lucene.Store.Directory dir, Lucene.Document.Document doc, bool useCFS)
    {
        Random random = new Random(seed);
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(random, new MockAnalyzer(random));
        conf.SetCodec(TestUtil.GetDefaultCodec());
        if (useCFS == false)
        {
            conf.SetUseCompoundFile(false);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        }
        else
        {
            conf.SetUseCompoundFile(true);
            conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, conf);
        w.AddDocument(doc);
        w.Dispose();
    }

    private void SwapFiles(Lucene.Store.Directory dir1, Lucene.Store.Directory dir2)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: dir1 files: " + DummyArrays.ToString(dir1.ListAll()));
            DummySystem.@out.Println("TEST: dir2 files: " + DummyArrays.ToString(dir2.ListAll()));
        }

        foreach (string name in dir1.ListAll())
        {
            if (name.Equals(IndexWriter.WRITE_LOCK_NAME))
            {
                continue;
            }

            SwapOneFile(dir1, dir2, name);
        }
    }

    private void SwapOneFile(Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, string victim)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: swap file " + victim);
        }

        using (BaseDirectoryWrapper dirCopy = NewDirectory())
        {
            dirCopy.SetCheckIndexOnClose(false);
            // Copy all files from dir1 to dirCopy, except victim which we copy from dir2:
            foreach (string name in dir1.ListAll())
            {
                if (name.Equals(victim) == false)
                {
                    dirCopy.CopyFrom(dir1, name, name, IOContext.DEFAULT);
                }
                else
                {
                    dirCopy.CopyFrom(dir2, name, name, IOContext.DEFAULT);
                }

                dirCopy.Sync(Collections.Singleton(name));
            }

            // NOTE: we .close so that if the test fails (truncation not detected) we don't also get all
            // these confusing errors about open files:
            ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(Lucene.Index.CorruptIndexException), typeof(System.IO.EndOfStreamException), typeof(IndexFormatTooOldException)), (() => DirectoryReader.Open(dirCopy).Dispose()));
            // CheckIndex should also fail:
            ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(Lucene.Index.CorruptIndexException), typeof(System.IO.EndOfStreamException), typeof(IndexFormatTooOldException), typeof(CheckIndex.CheckIndexException)), (() => TestUtil.CheckIndex(dirCopy, CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS, true, true, null)));
        }
    }
}