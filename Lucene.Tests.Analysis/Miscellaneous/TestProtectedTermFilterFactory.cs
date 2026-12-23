using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestProtectedTermFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        ProtectedTermFilterFactory factory = (ProtectedTermFilterFactory)(TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "ignoreCase", "true", "wrappedFilters", "lowercase"));
        CharArraySet protectedTerms = factory.GetProtectedTerms();
        AssertTrue("protectedTerms is null and it shouldn't be", protectedTerms != null);
        AssertTrue("protectedTerms Size: " + protectedTerms.Count() + " is not: " + 2, protectedTerms.Count() == 2);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (ProtectedTermFilterFactory)(TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt, protected-2.txt", "ignoreCase", "true", "wrappedFilters", "lowercase"));
        protectedTerms = factory.GetProtectedTerms();
        AssertTrue("protectedTerms is null and it shouldn't be", protectedTerms != null);
        AssertTrue("protectedTerms Size: " + protectedTerms.Count() + " is not: " + 4, protectedTerms.Count() == 4);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        // defaults
        factory = (ProtectedTermFilterFactory)(TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt"));
        AssertEquals(false, factory.IsIgnoreCase());
    }

    public virtual void TestBasic()
    {
        string str = "Foo Clara Bar David";
        TokenStream stream = WhitespaceMockTokenizer(str);
        stream = TokenFilterFactory("ProtectedTerm", "ignoreCase", "true", "protected", "protected-1.txt", "wrappedFilters", "lowercase").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Foo", "clara", "Bar", "david" });
    }

    public virtual void TestMultipleWrappedFiltersWithParams()
    {
        string str = "Foo Clara Bar David";
        TokenStream stream = WhitespaceMockTokenizer(str);
        stream = TokenFilterFactory("ProtectedTerm", "ignoreCase", "true", "protected", "protected-1.txt", "wrappedFilters", "lowercase, truncate", "truncate.truncateAfterChars", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Foo", "cl", "Bar", "da" });
    }

    public virtual void TestMultipleSameNamedFiltersWithParams()
    {
        string str = "Foo Clara Bar David";
        TokenStream stream = WhitespaceMockTokenizer(str);
        stream = TokenFilterFactory("ProtectedTerm", "ignoreCase", "true", "protected", "protected-1.txt", "wrappedFilters", "truncate-A, reversestring, truncate-B", "truncate-A.truncateAfterChars", "3", "truncate-B.truncateAfterChars", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Foo", "al", "Bar", "va" });
        // same-named wrapped filters, one with an ID and another without
        stream = WhitespaceMockTokenizer(str);
        stream = TokenFilterFactory("ProtectedTerm", "ignoreCase", "true", "protected", "protected-1.txt", "wrappedFilters", "truncate, reversestring, truncate-A", "truncate.truncateAfterChars", "3", "truncate-A.truncateAfterChars", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Foo", "al", "Bar", "va" });
        // Case-insensitive wrapped "filter-id"
        stream = WhitespaceMockTokenizer(str);
        stream = TokenFilterFactory("ProtectedTerm", "ignoreCase", "true", "protected", "protected-1.txt", "wrappedFilters", "TRUNCATE-a, reversestring, truncate-b", "truncate-A.truncateAfterChars", "3", "TRUNCATE-B.truncateAfterChars", "2").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Foo", "al", "Bar", "va" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "bogusArg", "bogusValue")));
        AssertTrue(exception.GetMessage().Contains("Unknown parameters"));
        // same-named wrapped filters
        exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "wrappedFilters", "truncate, truncate")));
        AssertTrue(exception.GetMessage().Contains("wrappedFilters contains duplicate"));
        // case-insensitive same-named wrapped filters
        exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "wrappedFilters", "TRUNCATE, truncate")));
        AssertTrue(exception.GetMessage().Contains("wrappedFilters contains duplicate"));
        // case-insensitive same-named wrapped filter IDs
        exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "wrappedFilters", "truncate-ABC, truncate-abc")));
        AssertTrue(exception.GetMessage().Contains("wrappedFilters contains duplicate"));
        // mismatched wrapped filter and associated args
        exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "wrappedFilters", "truncate-A, reversestring, truncate-B", "truncate.truncateAfterChars", "3", "truncate-A.truncateAfterChars", "2")));
        AssertTrue(exception.GetMessage().Contains("Unknown parameters: {truncate.truncateAfterChars=3}"));
        // missing required arg(s) for wrapped filter
        string str = "Foo Clara Bar David";
        TokenStream stream = WhitespaceMockTokenizer(str);
        exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => TokenFilterFactory("ProtectedTerm", "protected", "protected-1.txt", "wrappedFilters", "length").Create(stream)));
        AssertTrue(exception.GetMessage().Contains("Configuration Error: missing parameter"));
    }
}
