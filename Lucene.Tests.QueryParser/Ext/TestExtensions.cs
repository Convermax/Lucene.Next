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

namespace Lucene.Queryparser.Ext;
public class TestExtensions : LuceneTestCase
{
    private Extensions ext;
    public override void SetUp()
    {
        base.SetUp();
        this.ext = new Extensions();
    }

    public virtual void TestBuildExtensionField()
    {
        AssertEquals("field\\:key", ext.BuildExtensionField("key", "field"));
        AssertEquals("\\:key", ext.BuildExtensionField("key"));
        ext = new Extensions('.');
        AssertEquals("field.key", ext.BuildExtensionField("key", "field"));
        AssertEquals(".key", ext.BuildExtensionField("key"));
    }

    public virtual void TestSplitExtensionField()
    {
        AssertEquals("field\\:key", ext.BuildExtensionField("key", "field"));
        AssertEquals("\\:key", ext.BuildExtensionField("key"));
        ext = new Extensions('.');
        AssertEquals("field.key", ext.BuildExtensionField("key", "field"));
        AssertEquals(".key", ext.BuildExtensionField("key"));
    }

    public virtual void TestAddGetExtension()
    {
        ParserExtension extension = new ExtensionStub();
        AssertNull(ext.GetExtension("foo"));
        ext.Add("foo", extension);
        AssertSame(extension, ext.GetExtension("foo"));
        ext.Add("foo", null);
        AssertNull(ext.GetExtension("foo"));
    }

    public virtual void TestGetExtDelimiter()
    {
        AssertEquals(Extensions.DEFAULT_EXTENSION_FIELD_DELIMITER, this.ext.GetExtensionFieldDelimiter());
        ext = new Extensions('?');
        AssertEquals('?', this.ext.GetExtensionFieldDelimiter());
    }

    public virtual void TestEscapeExtension()
    {
        AssertEquals("abc\\:\\?\\{\\}\\[\\]\\\\\\(\\)\\+\\-\\!\\~", ext.EscapeExtensionField("abc:?{}[]\\()+-!~"));
        // should throw NPE - escape string is null
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            ext.EscapeExtensionField(null);
        }));
    }
}