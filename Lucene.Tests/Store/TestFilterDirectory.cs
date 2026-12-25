using System.Reflection;
using Lucene.Tests.Store;

namespace Lucene.Store;

public class TestFilterDirectory : BaseDirectoryTestCase
{
    protected override Directory GetDirectory(FileSystemInfo path)
    {
        return new AnonymousFilterDirectory(new ByteBuffersDirectory());
    }

    class AnonymousFilterDirectory : FilterDirectory
    {
        public AnonymousFilterDirectory(Directory @in) : base(@in)
        {
        }
    }

    public virtual void TestOverrides()
    {
        // verify that all methods of Directory are overridden by FilterDirectory,
        // except those under the 'exclude' list
        HashSet<MethodInfo> exclude = new HashSet<MethodInfo>();
        exclude.Add(typeof(Directory).GetMethod("OpenChecksumInput", typeof(string)));
        AssertFalse(exclude.Contains(null));
        foreach (MethodInfo m in typeof(FilterDirectory).GetMethods())
        {
            if (m.DeclaringType == typeof(Directory))
            {
                AssertTrue("method " + m.Name + " not overridden!", exclude.Any(e => e.HasSameMetadataDefinitionAs(m)));
            }
        }
    }

    public virtual void TestCopyFromRoutesThroughCreateOutput()
    {
        using (Directory srcDir = new ByteBuffersDirectory())
        using (Directory destDir = new ByteBuffersDirectory())
        {
            using (IndexOutput @out = srcDir.CreateOutput("test.txt", IOContext.Default))
            {
                @out.WriteString("hello");
            }

            HashSet<string> created = new HashSet<string>();
            FilterDirectory filterDestDir = new AnonymousFilterDirectory4(created, destDir);
            filterDestDir.CopyFrom(srcDir, "test.txt", "copied.txt", IOContext.Default);
            AssertTrue("copyFrom should route through the wrapper's createOutput", created.Contains("copied.txt"));
            AssertTrue(SlowFileExists(destDir, "copied.txt"));
            using (IndexInput @in = destDir.OpenInput("copied.txt", IOContext.Default))
            {
                AssertEquals("hello", @in.ReadString());
            }
        }
    }

    private sealed class AnonymousFilterDirectory4(HashSet<string> created, Directory destDir) : FilterDirectory(destDir)
    {
        public override IndexOutput CreateOutput(string name, IOContext context)
        {
            created.Add(name);
            return @in.CreateOutput(name, context);
        }
    }

    public virtual void TestUnwrap()
    {
        Directory dir = FSDirectory.Open(CreateTempDir());
        FilterDirectory dir2 = new AnonymousFilterDirectory(dir);
        AssertEquals(dir, dir2.GetDelegate());
        AssertEquals(dir, FilterDirectory.Unwrap(dir2));
        dir2.Dispose();
    }
}
