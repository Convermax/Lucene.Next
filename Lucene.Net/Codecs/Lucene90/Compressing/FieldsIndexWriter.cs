using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Compressing;
public sealed class FieldsIndexWriter : IDisposable
{
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = 0;
    private readonly Org.Apache.Lucene.Store.Directory dir;
    private readonly string name;
    private readonly string suffix;
    private readonly string extension;
    private readonly string codecName;
    private readonly byte[] id;
    private readonly int blockShift;
    private readonly Org.Apache.Lucene.Store.IOContext ioContext;
    private Org.Apache.Lucene.Store.IndexOutput docsOut;
    private Org.Apache.Lucene.Store.IndexOutput filePointersOut;
    private int totalDocs;
    private int totalChunks;
    private long previousFP;
    internal FieldsIndexWriter(Org.Apache.Lucene.Store.Directory dir, string name, string suffix, string extension, string codecName, byte[] id, int blockShift, Org.Apache.Lucene.Store.IOContext ioContext)
    {
        this.dir = dir;
        this.name = name;
        this.suffix = suffix;
        this.extension = extension;
        this.codecName = codecName;
        this.id = id;
        this.blockShift = blockShift;
        this.ioContext = ioContext;
        this.docsOut = dir.CreateTempOutput(name, codecName + "-doc_ids", ioContext);
        bool success = false;
        try
        {
            CodecUtil.WriteHeader(docsOut, codecName + "Docs", VERSION_CURRENT);
            filePointersOut = dir.CreateTempOutput(name, codecName + "file_pointers", ioContext);
            CodecUtil.WriteHeader(filePointersOut, codecName + "FilePointers", VERSION_CURRENT);
            success = true;
        }
        finally
        {
            if (success == false)
            {
                Dispose();
            }
        }
    }

    internal void WriteIndex(int numDocs, long startPointer)
    {
        if (!(startPointer >= previousFP))
            Debug.Fail("startPointer>=previousFP");
        docsOut.WriteVInt(numDocs);
        filePointersOut.WriteVLong(startPointer - previousFP);
        previousFP = startPointer;
        totalDocs += numDocs;
        totalChunks++;
    }

    internal void Finish(int numDocs, long maxPointer, Org.Apache.Lucene.Store.IndexOutput metaOut)
    {
        if (numDocs != totalDocs)
        {
            throw new InvalidOperationException("Expected " + numDocs + " docs, but got " + totalDocs);
        }

        CodecUtil.WriteFooter(docsOut);
        CodecUtil.WriteFooter(filePointersOut);
        IOUtils.Dispose(docsOut, filePointersOut);
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput(IndexFileNames.SegmentFileName(name, suffix, extension), ioContext))
        {
            CodecUtil.WriteIndexHeader(dataOut, codecName + "Idx", VERSION_CURRENT, id, suffix);
            metaOut.WriteInt(numDocs);
            metaOut.WriteInt(blockShift);
            metaOut.WriteInt(totalChunks + 1);
            metaOut.WriteLong(dataOut.GetFilePointer());
            using (Org.Apache.Lucene.Store.ChecksumIndexInput docsIn = dir.OpenChecksumInput(docsOut.GetName()))
            {
                CodecUtil.CheckHeader(docsIn, codecName + "Docs", VERSION_CURRENT, VERSION_CURRENT);
                Exception priorE = null;
                try
                {
                    DirectMonotonicWriter docs = DirectMonotonicWriter.GetInstance(metaOut, dataOut, totalChunks + 1, blockShift);
                    long doc = 0;
                    docs.Add(doc);
                    for (int i = 0; i < totalChunks; ++i)
                    {
                        doc += docsIn.ReadVInt();
                        docs.Add(doc);
                    }

                    docs.Finish();
                    if (doc != totalDocs)
                    {
                        throw new Org.Apache.Lucene.Index.CorruptIndexException("Docs don't add up", docsIn);
                    }
                }
                catch (Exception e)
                {
                    priorE = e;
                }
                finally
                {
                    CodecUtil.CheckFooter(docsIn, priorE);
                }
            }

            dir.DeleteFile(docsOut.GetName());
            docsOut = null;
            metaOut.WriteLong(dataOut.GetFilePointer());
            using (Org.Apache.Lucene.Store.ChecksumIndexInput filePointersIn = dir.OpenChecksumInput(filePointersOut.GetName()))
            {
                CodecUtil.CheckHeader(filePointersIn, codecName + "FilePointers", VERSION_CURRENT, VERSION_CURRENT);
                Exception priorE = null;
                try
                {
                    DirectMonotonicWriter filePointers = DirectMonotonicWriter.GetInstance(metaOut, dataOut, totalChunks + 1, blockShift);
                    long fp = 0;
                    for (int i = 0; i < totalChunks; ++i)
                    {
                        fp += filePointersIn.ReadVLong();
                        filePointers.Add(fp);
                    }

                    if (maxPointer < fp)
                    {
                        throw new Org.Apache.Lucene.Index.CorruptIndexException("File pointers don't add up", filePointersIn);
                    }

                    filePointers.Add(maxPointer);
                    filePointers.Finish();
                }
                catch (Exception e)
                {
                    priorE = e;
                }
                finally
                {
                    CodecUtil.CheckFooter(filePointersIn, priorE);
                }
            }

            dir.DeleteFile(filePointersOut.GetName());
            filePointersOut = null;
            metaOut.WriteLong(dataOut.GetFilePointer());
            metaOut.WriteLong(maxPointer);
            CodecUtil.WriteFooter(dataOut);
        }
    }

    public void Dispose()
    {
        try
        {
            IOUtils.Dispose(docsOut, filePointersOut);
        }
        finally
        {
            IList<string> fileNames = new List();
            if (docsOut != null)
            {
                fileNames.Add(docsOut.GetName());
            }

            if (filePointersOut != null)
            {
                fileNames.Add(filePointersOut.GetName());
            }

            try
            {
                IOUtils.DeleteFiles(dir, fileNames);
            }
            finally
            {
                docsOut = filePointersOut = null;
            }
        }
    }
}