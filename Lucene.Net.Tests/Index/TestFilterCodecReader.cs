using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestFilterCodecReader : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        Type subClass = typeof(FilterCodecReader);
        ImplTestDeclaredMethodsOverridden(subClass.GetSuperclass(), subClass);
    }

    public virtual void TestGetDelegate()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            w.AddDocument(new Lucene.Document.Document());
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                FilterCodecReader r = FilterCodecReader.WrapLiveDocs((CodecReader)(reader.GetSequentialSubReaders()[0]), null, 1);
                AssertSame(FilterCodecReader.Unwrap(r), reader.GetSequentialSubReaders()[0]);
                AssertSame(r.GetDelegate(), reader.GetSequentialSubReaders()[0]);
            }
        }
    }

    private void ImplTestDeclaredMethodsOverridden(Type superClass, Type subClass)
    {
        foreach (System.Reflection.MethodInfo superClassMethod in superClass.GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance))
        {
            if (superClassMethod.IsPrivate)
                continue;
            if (superClassMethod.IsFinal)
                continue;
            if (superClassMethod.IsStatic)
                continue;
            try
            {
                System.Reflection.MethodInfo subClassMethod = subClass.GetMethod(superClassMethod.Name, superClassMethod.GetParameters().Select(p=>p.ParameterType).ToArray());
                AssertEquals("getReturnType() difference", superClassMethod.ReturnType, subClassMethod.ReturnType);
            }
            catch (NoSuchMethodException _)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
            }
        }
    }
}