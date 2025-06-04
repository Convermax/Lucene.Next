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

namespace Lucene.Analysis.Hunspell;
[RunWith(typeof(Parameterized))]
public class TestHunspellRepositoryTestCases
{
    private static readonly HashSet<string> EXPECTED_FAILURES = Set.Of("hu", "morph", "opentaal_keepcase", "nepali", "utf8_nonbmp", "phone");
    private readonly string testName;
    private readonly System.IO.DirectoryInfo pathPrefix;
    public TestHunspellRepositoryTestCases(string testName, System.IO.DirectoryInfo pathPrefix)
    {
        this.testName = testName;
        this.pathPrefix = pathPrefix;
    }

    [Parameterized.Parameters(name: "{0}")]
    public static Collection<object[]> Data()
    {
        string hunspellRepo = System.GetProperty("hunspell.repo.path");
        if (hunspellRepo == null)
        {
            throw new AssumptionViolatedException("hunspell.repo.path property not specified.");
        }

        HashSet<string> names = new TreeSet();
        System.IO.DirectoryInfo tests = Path.Of(hunspellRepo).Resolve("tests");
        using (DirectoryStream<System.IO.DirectoryInfo> files = Files.NewDirectoryStream(tests))
        {
            foreach (System.IO.DirectoryInfo file in files)
            {
                string name = file.GetFileName().ToString();
                if (name.EndsWith(".aff"))
                {
                    names.Add(name.Substring(0, name.Length() - 4));
                }
            }
        }

        return names.Stream().Map(((s) => new object[] { s, tests.Resolve(s) })).ToList();
    }

    [Test]
    public virtual void Test()
    {
        ThrowingRunnable test = (() => TestSpellChecking.CheckSpellCheckerExpectations(pathPrefix));
        if (EXPECTED_FAILURES.Contains(testName))
        {
            DummyAssert.AssertThrows(typeof(Exception), test);
        }
        else
        {
            test.Run();
        }
    }
}