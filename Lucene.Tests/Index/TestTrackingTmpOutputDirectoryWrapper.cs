using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Tests.Mockfile;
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
public class TestTrackingTmpOutputDirectoryWrapper : LuceneTestCase
{
    public virtual void TestCopyFromTracksLogicalNameInTemporaryFiles()
    {
        using (Lucene.Store.Directory source = NewDirectory())
        using (Lucene.Store.Directory backing = NewDirectory())
        {
            using (Lucene.Store.IndexOutput @out = source.CreateOutput("src", IOContext.DEFAULT))
            {
                @out.WriteBytes(new byte[] { 1, 2, 3 }, 3);
            }

            TrackingTmpOutputDirectoryWrapper wrapper = new TrackingTmpOutputDirectoryWrapper(backing);
            wrapper.CopyFrom(source, "src", "dest", IOContext.DEFAULT);

            AssertTrue("copyFrom must register dest in getTemporaryFiles() via createOutput()", wrapper.GetTemporaryFiles().ContainsKey("dest"));
            string tmpName = wrapper.GetTemporaryFiles().GetValueOrDefault("dest");
            AssertNotEquals("temp file name must differ from logical name", "dest", tmpName);
            using (IndexInput @in = wrapper.OpenInput("dest", IOContext.DEFAULT))
            {
                AssertEquals(3L, @in.Length());
            }
        }
    }

    public virtual void TestCopyFromCleansUpOnFailure()
    {
        using (Lucene.Store.Directory source = NewDirectory())
        using (Lucene.Store.Directory backing = NewDirectory())
        {
            using (Lucene.Store.IndexOutput @out = source.CreateOutput("src", IOContext.DEFAULT))
            {
                @out.WriteBytes(new byte[] { 1, 2, 3 }, 3);
            }
            // Source whose reads always throw, so copyBytes fails after createOutput succeeds.
            Lucene.Store.Directory failingSource = new AnonymousFilterDirectory(source);

            TrackingTmpOutputDirectoryWrapper wrapper = new TrackingTmpOutputDirectoryWrapper(backing);
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => wrapper.CopyFrom(failingSource, "src", "dest", IOContext.DEFAULT));

            AssertFalse("dest must not remain in getTemporaryFiles() after failed copyFrom", wrapper.GetTemporaryFiles().ContainsKey("dest"));
            AssertEquals("temp file must be deleted from backing dir after failed copyFrom", ListUtils.Of<string>(), DummyArrays.Stream(backing.ListAll()).Filter(f => ExtrasFS.IsExtra(f) == false).ToList());
        }
    }

    private sealed class AnonymousFilterDirectory(Lucene.Store.Directory source) : FilterDirectory(source)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            return new AnonymousFilterIndexInput(name, base.OpenInput(name, context));
        }

        private sealed class AnonymousFilterIndexInput(string name, IndexInput @in) : FilterIndexInput("failing:" + name, @in)
        {
            public override void ReadBytes(byte[] b, int offset, int len)
            {
                throw new System.IO.IOException("simulated read failure");
            }
        }
    }
}
