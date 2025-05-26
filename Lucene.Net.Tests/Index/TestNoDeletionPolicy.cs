using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestNoDeletionPolicy : LuceneTestCase
{
    public virtual void TestNoDeletionPolicy()
    {
        IndexDeletionPolicy idp = NoDeletionPolicy.INSTANCE;
        idp.OnInit(null);
        idp.OnCommit(null);
    }

    public virtual void TestFinalSingleton()
    {
        AssertTrue(Modifier.IsFinal(typeof(NoDeletionPolicy).GetModifiers()));
        Constructor<object>[] ctors = typeof(NoDeletionPolicy).GetDeclaredConstructors();
        AssertEquals("expected 1 private ctor only: " + DummyArrays.ToString(ctors), 1, ctors.Length);
        AssertTrue("that 1 should be private: " + ctors[0], Modifier.IsPrivate(ctors[0].GetModifiers()));
    }

    public virtual void TestMethodsOverridden()
    {
        // Ensures that all methods of IndexDeletionPolicy are
        // overridden/implemented. That's important to ensure that NoDeletionPolicy
        // overrides everything, so that no unexpected behavior/error occurs.
        // NOTE: even though IndexDeletionPolicy is an interface today, and so all
        // methods must be implemented by NoDeletionPolicy, this test is important
        // in case one day IDP becomes an abstract class.
        foreach (Method m in typeof(NoDeletionPolicy).GetMethods())
        {
            // getDeclaredMethods() returns just those methods that are declared on
            // NoDeletionPolicy. getMethods() returns those that are visible in that
            // context, including ones from Object. So just filter out Object. If in
            // the future IndexDeletionPolicy will become a class that extends a
            // different class than Object, this will need to change.
            if (m.GetDeclaringClass() != typeof(object))
            {
                AssertTrue(m + " is not overridden !", m.GetDeclaringClass() == typeof(NoDeletionPolicy));
            }
        }
    }

    public virtual void TestAllCommitsRemain()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE));
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField("c", "a" + i, Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            AssertEquals("wrong number of commits !", i + 1, DirectoryReader.ListCommits(dir).Count);
        }

        writer.Dispose();
        dir.Dispose();
    }
}