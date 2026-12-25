using Lucene.Store;
using Lucene.Tests.MockFile;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestTrackingTmpOutputDirectoryWrapper : LuceneTestCase
{
    public virtual void TestCopyFromTracksLogicalNameInTemporaryFiles()
    {
        using (Directory source = NewDirectory())
        using (Directory backing = NewDirectory())
        {
            using (IndexOutput @out = source.CreateOutput("src", IOContext.Default))
            {
                @out.WriteBytes(new byte[] { 1, 2, 3 }, 3);
            }

            TrackingTmpOutputDirectoryWrapper wrapper = new TrackingTmpOutputDirectoryWrapper(backing);
            wrapper.CopyFrom(source, "src", "dest", IOContext.Default);

            AssertTrue("copyFrom must register dest in getTemporaryFiles() via createOutput()", wrapper.GetTemporaryFiles().ContainsKey("dest"));
            string tmpName = wrapper.GetTemporaryFiles().GetValueOrDefault("dest");
            AssertNotEquals("temp file name must differ from logical name", "dest", tmpName);
            using (IndexInput @in = wrapper.OpenInput("dest", IOContext.Default))
            {
                AssertEquals(3L, @in.Length());
            }
        }
    }

    public virtual void TestCopyFromCleansUpOnFailure()
    {
        using (Directory source = NewDirectory())
        using (Directory backing = NewDirectory())
        {
            using (IndexOutput @out = source.CreateOutput("src", IOContext.Default))
            {
                @out.WriteBytes(new byte[] { 1, 2, 3 }, 3);
            }
            // Source whose reads always throw, so copyBytes fails after createOutput succeeds.
            Directory failingSource = new AnonymousFilterDirectory(source);

            TrackingTmpOutputDirectoryWrapper wrapper = new TrackingTmpOutputDirectoryWrapper(backing);
            ExpectThrows<IOException>(typeof(IOException), () => wrapper.CopyFrom(failingSource, "src", "dest", IOContext.Default));

            AssertFalse("dest must not remain in getTemporaryFiles() after failed copyFrom", wrapper.GetTemporaryFiles().ContainsKey("dest"));
            AssertEquals("temp file must be deleted from backing dir after failed copyFrom", ListUtils.Of<string>(), Arrays.Stream(backing.ListAll()).Filter(f => ExtrasFS.IsExtra(f) == false).ToList());
        }
    }

    private sealed class AnonymousFilterDirectory(Directory source) : FilterDirectory(source)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            return new AnonymousFilterIndexInput(name, base.OpenInput(name, context));
        }

        private sealed class AnonymousFilterIndexInput(string name, IndexInput @in) : FilterIndexInput("failing:" + name, @in)
        {
            public override void ReadBytes(byte[] b, int offset, int len)
            {
                throw new IOException("simulated read failure");
            }
        }
    }
}
