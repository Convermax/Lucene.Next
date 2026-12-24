using System.Reflection;
using Lucene.Documents;
using Lucene.Tests.Util;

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
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig()))
        {
            w.AddDocument(new Document());
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                FilterCodecReader r = FilterCodecReader.WrapLiveDocs((CodecReader)(reader.GetSequentialSubReaders()[0]), null, 1);
                AssertSame(FilterCodecReader.Unwrap(r), reader.GetSequentialSubReaders()[0]);
                AssertSame(r.GetDelegate(), reader.GetSequentialSubReaders()[0]);
            }
        }
    }

    private void ImplTestDeclaredMethodsOverridden(Type superClass, Type subClass)
    {
        const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (MethodInfo superClassMethod in superClass.GetMethods(declared))
        {
            if (superClassMethod.IsPrivate)
                continue;
            if (!superClassMethod.IsVirtual || superClassMethod.IsFinal)
                continue;
            if (superClassMethod.IsStatic)
                continue;
            MethodInfo subClassMethod = subClass.GetMethod(superClassMethod.Name, declared, null, superClassMethod.GetParameters().Select(p => p.ParameterType).ToArray(), null);
            if (subClassMethod == null)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
            }
            else
            {
                AssertEquals("getReturnType() difference", superClassMethod.ReturnType, subClassMethod.ReturnType);
            }
        }
    }
}
