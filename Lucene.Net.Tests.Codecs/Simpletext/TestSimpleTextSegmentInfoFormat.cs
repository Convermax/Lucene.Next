using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class TestSimpleTextSegmentInfoFormat : BaseSegmentInfoFormatTestCase
{
    private readonly Codec codec = new SimpleTextCodec();
    protected override Org.Apache.Lucene.Util.Version[] GetVersions()
    {
        return new Org.Apache.Lucene.Util.Version[]
        {
            Version.LATEST
        };
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestFileIsUTF8()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        string segFileName = IndexFileNames.SegmentFileName("_123", "", SimpleTextSegmentInfoFormat.SI_EXTENSION);
        using (Org.Apache.Lucene.Store.ChecksumIndexInput input = dir.OpenChecksumInput(segFileName))
        {
            long length = input.Length();
            if (length > 5000)
            {
                // Avoid allocating a huge array if the length is wrong
                Fail("SegmentInfos should not be this large");
            }

            byte[] bytes = new byte[(int)(length)];
            BytesRef bytesRef = new BytesRef(bytes);
            // If the following are equal, it means the bytes were not well-formed UTF8.
            AssertNotEquals(bytesRef.ToString(), Term.ToString(bytesRef));
        }

        dir.Dispose();
    }
}