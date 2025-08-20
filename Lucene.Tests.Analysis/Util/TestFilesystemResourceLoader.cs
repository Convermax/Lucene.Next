using Lucene.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Analysis.Util;
public class TestFilesystemResourceLoader : LuceneTestCase
{
    private void AssertNotFound(ResourceLoader rl)
    {
        // the resource does not exist, should fail!
        ExpectThrows<IOException>(typeof(System.IO.IOException), (() =>
        {
            IOUtils.CloseWhileHandlingException(rl.OpenResource("this-directory-really-really-really-should-not-exist/foo/bar.txt"));
        }));
        // the class does not exist, should fail!
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            rl.NewInstance<TokenFilterFactory>("org.apache.lucene.analysis.FooBarFilterFactory", typeof(TokenFilterFactory));
        }));
    }

    private void AssertClasspathDelegation(ResourceLoader rl)
    {
        // try a stopwords file from classpath
        CharArraySet set = WordlistLoader.GetSnowballWordSet(new System.IO.StreamReader(rl.OpenResource("org/apache/lucene/analysis/snowball/english_stop.txt"), Encoding.UTF8));
        AssertTrue(set.Contains("you"));
        // try to load a class; we use string comparison because classloader may be different...
        AssertEquals("org.apache.lucene.analysis.util.RollingCharBuffer", rl.NewInstance<object>("org.apache.lucene.analysis.util.RollingCharBuffer", typeof(object)).GetType().GetName());
    }

    public virtual void TestBaseDir()
    {
        System.IO.FileSystemInfo @base = CreateTempDir("fsResourceLoaderBase");
        TextWriter os = Files.NewBufferedWriter(@base.Resolve("template.txt"), Encoding.UTF8);
        try
        {
            os.Write("foobar\n");
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(os);
        }

        ResourceLoader rl = new FilesystemResourceLoader(@base, typeof(TestFilesystemResourceLoader).GetClassLoader());
        AssertEquals("foobar", WordlistLoader.GetLines(rl.OpenResource("template.txt"), Encoding.UTF8)[0]);
        // Same with full path name:
        string fullPath = @base.Resolve("template.txt").ToAbsolutePath().ToString();
        AssertEquals("foobar", WordlistLoader.GetLines(rl.OpenResource(fullPath), Encoding.UTF8)[0]);
        AssertClasspathDelegation(rl);
        AssertNotFound(rl);
    }

    public virtual void TestDelegation()
    {
        ResourceLoader rl = new FilesystemResourceLoader(CreateTempDir("empty"), new StringMockResourceLoader("foobar\n"));
        AssertEquals("foobar", WordlistLoader.GetLines(rl.OpenResource("template.txt"), Encoding.UTF8)[0]);
    }
}