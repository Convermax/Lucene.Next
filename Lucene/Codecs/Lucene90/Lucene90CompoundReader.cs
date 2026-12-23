using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene90;
internal sealed class Lucene90CompoundReader : CompoundDirectory
{
    /// <summary>
    /// Offset/Length for a slice inside of a compound file
    /// </summary>
    public sealed class FileEntry
    {
        internal long offset;
        internal long length;
    }

    private readonly Lucene.Store.Directory directory;
    private readonly string segmentName;
    private readonly string dataFileName;
    private readonly IDictionary<string, FileEntry> entries;
    private readonly IndexInput handle;
    // the mapping merges read through, opened by the first merge open and closed with this reader
    private IndexInput mergeHandle;
    private bool closed;
    private int version;
    /// <summary>
    /// Create a new CompoundFileDirectory.
    /// </summary>
     // TODO: we should just pre-strip "entries" and append segment name up-front like simpletext?
    // this need not be a "general purpose" directory anymore (it only writes index files)
    public Lucene90CompoundReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si)
    {
        this.directory = directory;
        this.segmentName = si.name;
        this.dataFileName = IndexFileNames.SegmentFileName(segmentName, "", Lucene90CompoundFormat.DATA_EXTENSION);
        string entriesFileName = IndexFileNames.SegmentFileName(segmentName, "", Lucene90CompoundFormat.ENTRIES_EXTENSION);
        this.entries = ReadEntries(si.GetId(), directory, entriesFileName);
        // find the last FileEntry in the map (largest offset+length) and add length of codec footer:
        long expectedLength = entries.Values().Stream().MapToLong(((e) => e.offset + e.length)).Max().OrElseGet((() => CodecUtil.IndexHeaderLength(Lucene90CompoundFormat.DATA_CODEC, ""))) + CodecUtil.FooterLength();
        handle = directory.OpenInput(dataFileName, IOContext.DEFAULT);
        try
        {
            CodecUtil.CheckIndexHeader(handle, Lucene90CompoundFormat.DATA_CODEC, version, version, si.GetId(), "");
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(handle);
            // We also validate length, because e.g. if you strip 16 bytes off the .cfs we otherwise
            // would not detect it:
            if (handle.Length() != expectedLength)
            {
                throw new Lucene.Index.CorruptIndexException("length should be " + expectedLength + " bytes, but is " + handle.Length() + " instead", handle);
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, handle);
            throw;
        }
    }

    /// <summary>
    /// Helper method that reads CFS entries from an input stream
    /// </summary>
    private IDictionary<string, FileEntry> ReadEntries(byte[] segmentID, Lucene.Store.Directory dir, string entriesFileName)
    {
        Dictionary<string, FileEntry> mapping = null;
        using (Lucene.Store.ChecksumIndexInput entriesStream = dir.OpenChecksumInput(entriesFileName))
        {
            Exception priorE = null;
            try
            {
                version = CodecUtil.CheckIndexHeader(entriesStream, Lucene90CompoundFormat.ENTRY_CODEC, Lucene90CompoundFormat.VERSION_START, Lucene90CompoundFormat.VERSION_CURRENT, segmentID, "");
                mapping = ReadMapping(entriesStream);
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

        return Collections.UnmodifiableMap(mapping);
    }

    private Dictionary<string, FileEntry> ReadMapping(IndexInput entriesStream)
    {
        int numEntries = entriesStream.ReadVInt();
        Dictionary<string, FileEntry> mapping = CollectionUtil.NewHashMap<string, FileEntry>(numEntries);
        for (int i = 0; i < numEntries; i++)
        {
            FileEntry fileEntry = new FileEntry();
            string id = entriesStream.ReadString();
            FileEntry previous = mapping.Put(id, fileEntry);
            if (previous != null)
            {
                throw new Lucene.Index.CorruptIndexException("Duplicate cfs entry id=" + id + " in CFS ", entriesStream);
            }

            fileEntry.offset = entriesStream.ReadLong();
            fileEntry.length = entriesStream.ReadLong();
        }

        return mapping;
    }

    public override void Dispose()
    {
        IndexInput merge;
        lock (this)
        {
            closed = true;
            merge = mergeHandle == handle ? null : mergeHandle;
            mergeHandle = null;
        }

        IOUtils.Dispose(handle, merge);
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        string id = IndexFileNames.StripSegmentName(name);
        FileEntry? entry = entries.GetOrDefault(id, null);
        if (entry == null)
        {
            string datFileName = IndexFileNames.SegmentFileName(segmentName, "", Lucene90CompoundFormat.DATA_EXTENSION);
            throw new FileNotFoundException("No sub-file with id " + id + " found in compound file \"" + datFileName + "\" (fileName=" + name + " files: " + string.Join(',', entries.KeySet()) + ")");
        }

        IndexInput data = context.DoContext() == IOContext.Context.MERGE ? MergeHandle() : handle;

        return data.Slice(name, entry.offset, entry.length, context);
    }

    /// <summary>
    /// A merge reads through a mapping of its own, so the access it advises does not replace the
    /// advice of searches reading the same inner files. Merges of this segment share it. Like the
    /// search mapping, it is opened without advice: each inner file is advised on its own region.
    /// </summary>
    private IndexInput MergeHandle()
    {
        lock (this)
        {
            if (closed)
            {
                throw new ObjectDisposedException("this Directory is closed");
            }

            if (mergeHandle == null)
            {
                try
                {
                    mergeHandle = directory.OpenInput(dataFileName, IOContext.DEFAULT);
                }
                catch (FileNotFoundException e)
                {
                    // an open reader outlives its files, so fall back to the mapping it already holds
                    mergeHandle = handle;
                }
            }

            return mergeHandle;
        }
    }

    /// <summary>
    /// Returns an array of strings, one for each file in the directory.
    /// </summary>
    public override string[] ListAll()
    {
        EnsureOpen();
        string[] res = entries.KeySet().ToArray();
        // Add the segment name
        for (int i = 0; i < res.Length; i++)
        {
            res[i] = segmentName + res[i];
        }

        return res;
    }

    /// <summary>
    /// Returns the length of a file in the directory.
    /// </summary>
    /// <exception cref = "IOException">if the file does not exist</exception>
    public override long FileLength(string name)
    {
        EnsureOpen();
        FileEntry e = entries.GetOrDefault(IndexFileNames.StripSegmentName(name), null);
        if (e == null)
            throw new FileNotFoundException(name);
        return e.length;
    }

    public override string ToString()
    {
        return "CompoundFileDirectory(segment=\"" + segmentName + "\" in dir=" + directory + ")";
    }

    public override ISet<string> GetPendingDeletions()
    {
        return Collections.EmptySet<string>();
    }

    public override void CheckIntegrity()
    {
        CodecUtil.ChecksumEntireFile(handle);
    }
}