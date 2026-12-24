using J2N;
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
        const System.Reflection.BindingFlags declared = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
        foreach (System.Reflection.MethodInfo superClassMethod in superClass.GetMethods(declared))
        {
            if (superClassMethod.IsPrivate)
                continue;
            if (!superClassMethod.IsVirtual || superClassMethod.IsFinal)
                continue;
            if (superClassMethod.IsStatic)
                continue;
            System.Reflection.MethodInfo subClassMethod = subClass.GetMethod(superClassMethod.Name, declared, null, superClassMethod.GetParameters().Select(p => p.ParameterType).ToArray(), null);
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
