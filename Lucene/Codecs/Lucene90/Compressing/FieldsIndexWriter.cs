using Lucene.Store;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// <para>
/// Efficient index format for block-based <see cref="Lucene.Codecs.Codec"/>s.
/// </para>
/// <para>
/// For each block of compressed stored fields, this stores the first document of the block and
/// the start pointer of the block in a <see cref="DirectMonotonicWriter"/>. At read time, the docID is
/// binary-searched in the <see cref="DirectMonotonicReader"/> that records doc IDS, and the returned index
/// is used to look up the start pointer in the <see cref="DirectMonotonicReader"/> that records start
/// pointers.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class FieldsIndexWriter : IDisposable
{
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = 0;
    private readonly Directory dir;
    private readonly string name;
    private readonly string suffix;
    private readonly string extension;
    private readonly string codecName;
    private readonly byte[] id;
    private readonly int blockShift;
    private readonly IOContext ioContext;
    private IndexOutput docsOut;
    private IndexOutput filePointersOut;
    private int totalDocs;
    private int totalChunks;
    private long previousFP;
    internal FieldsIndexWriter(Directory dir, string name, string suffix, string extension, string codecName, byte[] id, int blockShift, IOContext ioContext)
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
        try
        {
            CodecUtil.WriteHeader(docsOut, codecName + "Docs", VERSION_CURRENT);
            filePointersOut = dir.CreateTempOutput(name, codecName + "file_pointers", ioContext);
            CodecUtil.WriteHeader(filePointersOut, codecName + "FilePointers", VERSION_CURRENT);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    internal void WriteIndex(int numDocs, long startPointer)
    {
        if (Asserts.Enabled && !(startPointer >= previousFP))
            throw new InvalidOperationException("startPointer>=previousFP");
        docsOut.WriteVInt(numDocs);
        filePointersOut.WriteVLong(startPointer - previousFP);
        previousFP = startPointer;
        totalDocs += numDocs;
        totalChunks++;
    }

    internal void Finish(int numDocs, long maxPointer, IndexOutput metaOut)
    {
        if (numDocs != totalDocs)
        {
            throw new InvalidOperationException("Expected " + numDocs + " docs, but got " + totalDocs);
        }

        CodecUtil.WriteFooter(docsOut);
        CodecUtil.WriteFooter(filePointersOut);
        IOUtils.Dispose(docsOut, filePointersOut);
        using (IndexOutput dataOut = dir.CreateOutput(IndexFileNames.SegmentFileName(name, suffix, extension), ioContext))
        {
            CodecUtil.WriteIndexHeader(dataOut, codecName + "Idx", VERSION_CURRENT, id, suffix);
            metaOut.WriteInt(numDocs);
            metaOut.WriteInt(blockShift);
            metaOut.WriteInt(totalChunks + 1);
            metaOut.WriteLong(dataOut.GetFilePointer());
            using (ChecksumIndexInput docsIn = dir.OpenChecksumInput(docsOut.GetName()))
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
                        throw new CorruptIndexException("Docs don't add up", docsIn);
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
            using (ChecksumIndexInput filePointersIn = dir.OpenChecksumInput(filePointersOut.GetName()))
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
                        throw new CorruptIndexException("File pointers don't add up", filePointersIn);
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
            IList<string> fileNames = new List<string>();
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
