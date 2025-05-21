using Org.Apache.Lucene.Document;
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
public class TestFilterCodecReader : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        Type subClass = typeof(FilterCodecReader);
        ImplTestDeclaredMethodsOverridden(subClass.GetSuperclass(), subClass);
    }

    public virtual void TestGetDelegate()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            w.AddDocument(new Org.Apache.Lucene.Document.Document());
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                FilterCodecReader r = FilterCodecReader.WrapLiveDocs((CodecReader)(reader.GetSequentialSubReaders()[0]), null, 1);
                AssertSame(FilterCodecReader.Unwrap(r), reader.GetSequentialSubReaders()[0]);
                AssertSame(r.GetDelegate(), reader.GetSequentialSubReaders()[0]);
            }
        }
    }

    private void ImplTestDeclaredMethodsOverridden(Type superClass, Type subClass)
    {
        foreach (Method superClassMethod in superClass.GetDeclaredMethods())
        {
            int modifiers = superClassMethod.GetModifiers();
            if (Modifier.IsPrivate(modifiers))
                continue;
            if (Modifier.IsFinal(modifiers))
                continue;
            if (Modifier.IsStatic(modifiers))
                continue;
            try
            {
                Method subClassMethod = subClass.GetDeclaredMethod(superClassMethod.GetName(), superClassMethod.GetParameterTypes());
                AssertEquals("getReturnType() difference", superClassMethod.GetReturnType(), subClassMethod.GetReturnType());
            }
            catch (NoSuchMethodException e)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
            }
        }
    }
}