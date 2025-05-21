using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public class MockUTF16TermAttributeImpl : CharTermAttributeImpl
{
    /// <summary>
    /// Factory that returns an instance of this class for CharTermAttribute
    /// </summary>
    public static readonly AttributeFactory UTF16_TERM_ATTRIBUTE_FACTORY = AttributeFactory.GetStaticImplementation(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, typeof(MockUTF16TermAttributeImpl));
    public override BytesRef GetBytesRef()
    {
        BytesRef @ref = this.builder.Get();
        @ref.bytes = ToString().GetBytes(StandardCharsets.UTF_16LE);
        @ref.offset = 0;
        @ref.length = @ref.bytes.Length;
        return @ref;
    }
}