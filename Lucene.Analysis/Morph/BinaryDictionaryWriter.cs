using Lucene.Codecs;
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

namespace Lucene.Analysis.Morph;
public abstract class BinaryDictionaryWriter<T>
{
    private readonly Type implClazz;
    private int targetMapEndOffset = 0, lastWordId = -1, lastSourceId = -1;
    private int[] targetMap = new int[8192];
    private int[] targetMapOffsets = new int[8192];
    protected readonly DictionaryEntryWriter entryWriter;
    protected BinaryDictionaryWriter(Type implClazz, DictionaryEntryWriter entryWriter)
    {
        this.implClazz = implClazz;
        this.entryWriter = entryWriter;
    }

    /// <summary>
    /// put the entry in map
    /// </summary>
    /// <returns>current position of buffer, which will be wordId of next entry</returns>
    public virtual int Put(string[] entry)
    {
        return entryWriter.PutEntry(entry);
    }

    /// <summary>
    /// Write whole dictionary in a directory.
    /// </summary>
    /// <exception cref = "IOException">if an I/O error occurs writing the dictionary files</exception>
    public abstract void Write(System.IO.DirectoryInfo baseDir);
    protected virtual void AddMapping(int sourceId, int wordId)
    {
        if (wordId <= lastWordId)
        {
            throw new InvalidOperationException("words out of order: " + wordId + " vs lastID: " + lastWordId);
        }

        if (sourceId > lastSourceId)
        {
            targetMapOffsets = ArrayUtil.Grow(targetMapOffsets, sourceId + 1);
            for (int i = lastSourceId + 1; i <= sourceId; i++)
            {
                targetMapOffsets[i] = targetMapEndOffset;
            }
        }
        else if (sourceId != lastSourceId)
        {
            throw new InvalidOperationException("source ids not in increasing order: lastSourceId=" + lastSourceId + " vs sourceId=" + sourceId);
        }

        targetMap = ArrayUtil.Grow(targetMap, targetMapEndOffset + 1);
        targetMap[targetMapEndOffset] = wordId;
        targetMapEndOffset++;
        lastSourceId = sourceId;
        lastWordId = wordId;
    }

    /// <summary>
    /// Write dictionary in file Dictionary format is: [Size of dictionary(int)], [entry:{left
    /// id(short)}{right id(short)}{word cost(short)}{length of pos info(short)}{pos info(char)}],
    /// [entry...], [entry...].....
    /// </summary>
    /// <exception cref = "IOException">if an I/O error occurs writing the dictionary files</exception>
    protected virtual void Write(System.IO.DirectoryInfo baseDir, string targetMapCodecHeader, string posDictCodecHeader, string dictCodecHeader, int dictCodecVersion)
    {
        string baseName = GetBaseFileName();
        entryWriter.WriteDictionary((DirectoryInfo)baseDir.Resolve(baseName + BinaryDictionary.DICT_FILENAME_SUFFIX), dictCodecHeader, dictCodecVersion);
        entryWriter.WritePosDict((DirectoryInfo)baseDir.Resolve(baseName + BinaryDictionary.POSDICT_FILENAME_SUFFIX), posDictCodecHeader, dictCodecVersion);
        WriteTargetMap((DirectoryInfo)baseDir.Resolve(baseName + BinaryDictionary.TARGETMAP_FILENAME_SUFFIX), targetMapCodecHeader, dictCodecVersion);
    }

    protected string GetBaseFileName()
    {
        return implClazz.GetName().Replace('.', '/');
    }

    // TODO: maybe this int[] should instead be the output to the FST...
    private void WriteTargetMap(System.IO.DirectoryInfo path, string targetMapCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(path.GetParent());
        using (System.IO.Stream os = Files.NewOutputStream(path))
        using (System.IO.Stream bos = new System.IO.BufferedStream(os))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, targetMapCodecHeader, dictCodecVersion);
            int numSourceIds = lastSourceId + 1;
            // <-- size of main array
            @out.WriteVInt(targetMapEndOffset);
            // <-- size of offset array (+ 1 more entry)
            @out.WriteVInt(numSourceIds + 1);
            int prev = 0, sourceId = 0;
            for (int ofs = 0; ofs < targetMapEndOffset; ofs++)
            {
                int val = targetMap[ofs], delta = val - prev;
                if (Asserts.Enabled && !(delta >= 0))
                    throw new InvalidOperationException("delta>=0");
                if (ofs == targetMapOffsets[sourceId])
                {
                    @out.WriteVInt((delta << 1) | 0x01);
                    sourceId++;
                }
                else
                {
                    @out.WriteVInt((delta << 1));
                }

                prev += delta;
            }

            if (sourceId != numSourceIds)
            {
                throw new InvalidOperationException("sourceId:" + sourceId + " != numSourceIds:" + numSourceIds);
            }
        }
    }
}