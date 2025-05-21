using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90CompoundFormat : BaseCompoundFormatTestCase
{
    private readonly Codec codec = TestUtil.GetDefaultCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestFileLengthOrdering()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Setup the test segment
        string segment = "_123";
        // internal buffer size used by the stream
        int chunk = 1024;
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, segment);
        byte[] segId = si.GetId();
        IList<string> orderedFiles = new List();
        int randomFileSize = Random().NextInt(0, chunk);
        for (int i = 0; i < 10; i++)
        {
            string filename = segment + "." + i;
            CreateRandomFile(dir, filename, randomFileSize, segId);
            // increase the next files size by a random amount
            randomFileSize += Random().NextInt(1, 100);
            orderedFiles.Add(filename);
        }

        IList<string> shuffledFiles = new List(orderedFiles);
        Collections.Shuffle(shuffledFiles, Random());
        si.SetFiles(shuffledFiles);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        // entries file should contain files ordered by their size
        string entriesFileName = IndexFileNames.SegmentFileName(si.name, "", Lucene90CompoundFormat.ENTRIES_EXTENSION);
        using (Org.Apache.Lucene.Store.ChecksumIndexInput entriesStream = dir.OpenChecksumInput(entriesFileName))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(entriesStream, Lucene90CompoundFormat.ENTRY_CODEC, Lucene90CompoundFormat.VERSION_START, Lucene90CompoundFormat.VERSION_CURRENT, si.GetId(), "");
                int numEntries = entriesStream.ReadVInt();
                long lastOffset = 0;
                long lastLength = 0;
                for (int i = 0; i < numEntries; i++)
                {
                    string id = entriesStream.ReadString();
                    AssertEquals(orderedFiles[i], segment + id);
                    long offset = entriesStream.ReadLong();
                    AssertTrue(offset > lastOffset);
                    lastOffset = offset;
                    long length = entriesStream.ReadLong();
                    AssertTrue(length >= lastLength);
                    lastLength = length;
                }
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(entriesStream, priorE);
            }
        }

        dir.Dispose();
    }
}