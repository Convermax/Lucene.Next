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

namespace Lucene.Index;
public class SegmentCommitInfo
{
    /// <summary>
    /// The {@link SegmentInfo} that we wrap.
    /// </summary>
    public readonly Lucene.Index.SegmentInfo info;
    /// <summary>
    /// Id that uniquely identifies this segment commit.
    /// </summary>
    private byte[] id;
    // How many deleted docs in the segment:
    private int delCount;
    // How many soft-deleted docs in the segment that are not also hard-deleted:
    private int softDelCount;
    // Generation number of the live docs file (-1 if there
    // are no deletes yet):
    private long delGen;
    // Normally 1+delGen, unless an exception was hit on last
    // attempt to write:
    private long nextWriteDelGen;
    // Generation number of the FieldInfos (-1 if there are no updates)
    private long fieldInfosGen;
    // Normally 1+fieldInfosGen, unless an exception was hit on last attempt to
    // write
    private long nextWriteFieldInfosGen;
    // Generation number of the DocValues (-1 if there are no updates)
    private long docValuesGen;
    // Normally 1+dvGen, unless an exception was hit on last attempt to
    // write
    private long nextWriteDocValuesGen;
    // Track the per-field DocValues update files
    private readonly Dictionary<int, ISet<string>> dvUpdatesFiles = new Dictionary<int, ISet<string>>();

    // Per-field sparse doc-values overlay: field number -> {baseGen, deltaGenNewestFirst...}, where a
    // baseGen of -1 is a sentinel for the core column. Absent for a field using the classic
    // single-generation column.
    private readonly Dictionary<int, long[]> dvOverlays = new Dictionary<int, long[]>();

    // TODO should we add .files() to FieldInfosFormat, like we have on
    // LiveDocsFormat?
    // track the fieldInfos update files
    private readonly HashSet<string> fieldInfosFiles = new HashSet<string>();
    private /*volatile*/ long sizeInBytes = -1;
    // NOTE: only used in-RAM by IW to track buffered deletes;
    // this is never written to/read from the Directory
    private long bufferedDeletesGen = -1;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "info">{@link SegmentInfo} that we wrap</param>
    /// <param name = "delCount">number of deleted documents in this segment</param>
    /// <param name = "delGen">deletion generation number (used to name deletion files)</param>
    /// <param name = "fieldInfosGen">FieldInfos generation number (used to name field-infos files)</param>
    /// <param name = "docValuesGen">DocValues generation number (used to name doc-values updates files)</param>
    /// <param name = "id">Id that uniquely identifies this segment commit. This id must be 16 bytes long. See
    ///     {@link StringHelper#randomId()}</param>
    public SegmentCommitInfo(Lucene.Index.SegmentInfo info, int delCount, int softDelCount, long delGen, long fieldInfosGen, long docValuesGen, byte[] id)
    {
        this.info = info;
        this.delCount = delCount;
        this.softDelCount = softDelCount;
        this.delGen = delGen;
        this.nextWriteDelGen = delGen == -1 ? 1 : delGen + 1;
        this.fieldInfosGen = fieldInfosGen;
        this.nextWriteFieldInfosGen = fieldInfosGen == -1 ? 1 : fieldInfosGen + 1;
        this.docValuesGen = docValuesGen;
        this.nextWriteDocValuesGen = docValuesGen == -1 ? 1 : docValuesGen + 1;
        this.id = id;
        if (id != null && id.Length != StringHelper.ID_LENGTH)
        {
            throw new ArgumentException("invalid id: " + DummyArrays.ToString(id));
        }
    }

    /// <summary>
    /// Returns the per-field DocValues updates files.
    /// </summary>
    public virtual IDictionary<int, ISet<string>> GetDocValuesUpdatesFiles()
    {
        return Collections.UnmodifiableMap(dvUpdatesFiles);
    }

    /// <summary>
    /// Sets the DocValues updates file names, per field number. Does not deep clone the map.
    /// </summary>
    public virtual void SetDocValuesUpdatesFiles(IDictionary<int, ISet<string>> dvUpdatesFiles)
    {
        this.dvUpdatesFiles.Clear();
        foreach (KeyValuePair<int, ISet<string>> kv in dvUpdatesFiles.EntrySet())
        {
            // rename the set
            HashSet<string> set = new HashSet<string>();
            foreach (string file in kv.GetValue())
            {
                set.Add(info.NamedForThisSegment(file));
            }

            this.dvUpdatesFiles.Put(kv.GetKey(), set);
        }
    }

    /// <summary>
    /// Per-field incremental doc-values overlay, as {@code field number -> {baseGen,
    /// deltaGenNewestFirst...}}. Empty for segments whose doc-values fields all use the classic
    /// single-generation column.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual IDictionary<int, long[]> GetDocValuesOverlays()
    {
        return Collections.UnmodifiableMap(dvOverlays);
    }

    /// <summary>
    /// The {@code {baseGen, deltaGenNewestFirst...}} overlay for a field, or {@code null} if it has
    /// none.
    /// </summary>
    internal virtual long[] GetDocValuesOverlay(int fieldNumber)
    {
        return dvOverlays.GetValueOrDefault(fieldNumber);
    }

    /// <summary>
    /// Records the sparse doc-values overlay generations for a field (newest delta first, over {@code
    /// baseGen}), or clears it when {@code deltaGensNewestFirst} is empty.
    /// </summary>
    internal virtual void SetDocValuesOverlay(int fieldNumber, long baseGen, long[] deltaGensNewestFirst)
    {
        if (deltaGensNewestFirst.Length == 0)
        {
            dvOverlays.Remove(fieldNumber);
            return;
        }

        long[] packed = new long[deltaGensNewestFirst.Length + 1];
        packed[0] = baseGen;
        Array.Copy(deltaGensNewestFirst, 0, packed, 1, deltaGensNewestFirst.Length);
        dvOverlays.Put(fieldNumber, packed);
    }

    /// <summary>
    /// True if any field in this commit carries a sparse doc-values overlay.
    /// </summary>
    public virtual bool HasDocValuesOverlays()
    {
        return dvOverlays.IsEmpty() == false;
    }

    /// <summary>
    /// Returns the FieldInfos file names.
    /// </summary>
    public virtual ISet<string> GetFieldInfosFiles()
    {
        return Collections.UnmodifiableSet(fieldInfosFiles);
    }

    /// <summary>
    /// Sets the FieldInfos file names.
    /// </summary>
    public virtual void SetFieldInfosFiles(ISet<string> fieldInfosFiles)
    {
        this.fieldInfosFiles.Clear();
        foreach (string file in fieldInfosFiles)
        {
            this.fieldInfosFiles.Add(info.NamedForThisSegment(file));
        }
    }

    /// <summary>
    /// Called when we succeed in writing deletes
    /// </summary>
    internal virtual void AdvanceDelGen()
    {
        delGen = nextWriteDelGen;
        nextWriteDelGen = delGen + 1;
        GenerationAdvanced();
    }

    /// <summary>
    /// Called if there was an exception while writing deletes, so that we don't try to write to the
    /// same file more than once.
    /// </summary>
    internal virtual void AdvanceNextWriteDelGen()
    {
        nextWriteDelGen++;
    }

    /// <summary>
    /// Gets the nextWriteDelGen.
    /// </summary>
    internal virtual long GetNextWriteDelGen()
    {
        return nextWriteDelGen;
    }

    /// <summary>
    /// Sets the nextWriteDelGen.
    /// </summary>
    internal virtual void SetNextWriteDelGen(long v)
    {
        nextWriteDelGen = v;
    }

    /// <summary>
    /// Called when we succeed in writing a new FieldInfos generation.
    /// </summary>
    internal virtual void AdvanceFieldInfosGen()
    {
        fieldInfosGen = nextWriteFieldInfosGen;
        nextWriteFieldInfosGen = fieldInfosGen + 1;
        GenerationAdvanced();
    }

    /// <summary>
    /// Called if there was an exception while writing a new generation of FieldInfos, so that we don't
    /// try to write to the same file more than once.
    /// </summary>
    internal virtual void AdvanceNextWriteFieldInfosGen()
    {
        nextWriteFieldInfosGen++;
    }

    /// <summary>
    /// Gets the nextWriteFieldInfosGen.
    /// </summary>
    internal virtual long GetNextWriteFieldInfosGen()
    {
        return nextWriteFieldInfosGen;
    }

    /// <summary>
    /// Sets the nextWriteFieldInfosGen.
    /// </summary>
    internal virtual void SetNextWriteFieldInfosGen(long v)
    {
        nextWriteFieldInfosGen = v;
    }

    /// <summary>
    /// Called when we succeed in writing a new DocValues generation.
    /// </summary>
    internal virtual void AdvanceDocValuesGen()
    {
        docValuesGen = nextWriteDocValuesGen;
        nextWriteDocValuesGen = docValuesGen + 1;
        GenerationAdvanced();
    }

    /// <summary>
    /// Called if there was an exception while writing a new generation of DocValues, so that we don't
    /// try to write to the same file more than once.
    /// </summary>
    internal virtual void AdvanceNextWriteDocValuesGen()
    {
        nextWriteDocValuesGen++;
    }

    /// <summary>
    /// Gets the nextWriteDocValuesGen.
    /// </summary>
    internal virtual long GetNextWriteDocValuesGen()
    {
        return nextWriteDocValuesGen;
    }

    /// <summary>
    /// Sets the nextWriteDocValuesGen.
    /// </summary>
    internal virtual void SetNextWriteDocValuesGen(long v)
    {
        nextWriteDocValuesGen = v;
    }

    /// <summary>
    /// Returns total size in bytes of all files for this segment.
    /// </summary>
    public virtual long SizeInBytes()
    {
        if (Volatile.Read(ref sizeInBytes )== -1)
        {
            long sum = 0;
            foreach (string fileName in Files())
            {
                sum += info.dir.FileLength(fileName);
            }

            Volatile.Write(ref sizeInBytes, sum);
        }

        return Volatile.Read(ref sizeInBytes);
    }

    /// <summary>
    /// Returns all files in use by this segment.
    /// </summary>
    public virtual ICollection<string> Files()
    {
        // Start from the wrapped info's files:
        ICollection<string> files = new HashSet<string>(info.Files());
        // TODO we could rely on TrackingDir.getCreatedFiles() (like we do for
        // updates) and then maybe even be able to remove LiveDocsFormat.files().
        // Must separately add any live docs files:
        if (HasDeletions())
        {
            info.GetCodec().LiveDocsFormat().Files(this, files);
        }

        // must separately add any field updates files
        foreach (HashSet<string> updatefiles in dvUpdatesFiles.Values())
        {
            files.AddAll(updatefiles);
        }

        // must separately add fieldInfos files
        files.AddAll(fieldInfosFiles);
        return files;
    }

    internal virtual long GetBufferedDeletesGen()
    {
        return bufferedDeletesGen;
    }

    internal virtual void SetBufferedDeletesGen(long v)
    {
        if (bufferedDeletesGen == -1)
        {
            bufferedDeletesGen = v;
            GenerationAdvanced();
        }
        else
        {
            throw new InvalidOperationException("buffered deletes gen should only be set once");
        }
    }

    /// <summary>
    /// Returns true if there are any deletions for the segment at this commit.
    /// </summary>
    public virtual bool HasDeletions()
    {
        return delGen != -1;
    }

    /// <summary>
    /// Returns true if there are any field updates for the segment in this commit.
    /// </summary>
    public virtual bool HasFieldUpdates()
    {
        return fieldInfosGen != -1;
    }

    /// <summary>
    /// Returns the next available generation number of the FieldInfos files.
    /// </summary>
    public virtual long GetNextFieldInfosGen()
    {
        return nextWriteFieldInfosGen;
    }

    /// <summary>
    /// Returns the generation number of the field infos file or -1 if there are no field updates yet.
    /// </summary>
    public virtual long GetFieldInfosGen()
    {
        return fieldInfosGen;
    }

    /// <summary>
    /// Returns the next available generation number of the DocValues files.
    /// </summary>
    public virtual long GetNextDocValuesGen()
    {
        return nextWriteDocValuesGen;
    }

    /// <summary>
    /// Returns the generation number of the DocValues file or -1 if there are no doc-values updates
    /// yet.
    /// </summary>
    public virtual long GetDocValuesGen()
    {
        return docValuesGen;
    }

    /// <summary>
    /// Returns the next available generation number of the live docs file.
    /// </summary>
    public virtual long GetNextDelGen()
    {
        return nextWriteDelGen;
    }

    /// <summary>
    /// Returns generation number of the live docs file or -1 if there are no deletes yet.
    /// </summary>
    public virtual long GetDelGen()
    {
        return delGen;
    }

    /// <summary>
    /// Returns the number of deleted docs in the segment.
    /// </summary>
    public virtual int GetDelCount()
    {
        return delCount;
    }

    /// <summary>
    /// Returns the number of only soft-deleted docs.
    /// </summary>
    public virtual int GetSoftDelCount()
    {
        return softDelCount;
    }

    internal virtual void SetDelCount(int delCount)
    {
        if (delCount < 0 || delCount > info.MaxDoc())
        {
            throw new ArgumentException("invalid delCount=" + delCount + " (maxDoc=" + info.MaxDoc() + ")");
        }

        if (Asserts.Enabled && !(softDelCount + delCount <= info.MaxDoc()))
            throw new InvalidOperationException("maxDoc=" + info.MaxDoc() + ",delCount=" + delCount + ",softDelCount=" + softDelCount);
        this.delCount = delCount;
    }

    internal virtual void SetSoftDelCount(int softDelCount)
    {
        if (softDelCount < 0 || softDelCount > info.MaxDoc())
        {
            throw new ArgumentException("invalid softDelCount=" + softDelCount + " (maxDoc=" + info.MaxDoc() + ")");
        }

        if (Asserts.Enabled && !(softDelCount + delCount <= info.MaxDoc()))
            throw new InvalidOperationException("maxDoc=" + info.MaxDoc() + ",delCount=" + delCount + ",softDelCount=" + softDelCount);
        this.softDelCount = softDelCount;
    }

    /// <summary>
    /// Returns a description of this segment.
    /// </summary>
    public virtual string ToString(int pendingDelCount)
    {
        return info.ToString(delCount + pendingDelCount);
    }

    /// <summary>
    /// Returns a description of this segment.
    /// </summary>
    public override string ToString()
    {
        return info.ToString();
    }

    /// <summary>
    /// Returns a more verbose description of this segment for use in infostream logging
    /// </summary>
    internal virtual string ToStringVerbose()
    {
        string s = info.ToStringVerbose();
        if (this.id != null)
        {
            s += " :id=" + StringHelper.IdToString(id);
        }

        if (delGen != -1)
        {
            s += ":delGen=" + delGen;
        }

        if (fieldInfosGen != -1)
        {
            s += ":fieldInfosGen=" + fieldInfosGen;
        }

        if (docValuesGen != -1)
        {
            s += ":dvGen=" + docValuesGen;
        }

        if (softDelCount > 0)
        {
            s += " :softDel=" + softDelCount;
        }

        return s;
    }

    public virtual SegmentCommitInfo Clone()
    {
        SegmentCommitInfo other = new SegmentCommitInfo(info, delCount, softDelCount, delGen, fieldInfosGen, docValuesGen, GetId());
        // Not clear that we need to carry over nextWriteDelGen
        // (i.e. do we ever clone after a failed write and
        // before the next successful write?), but just do it to
        // be safe:
        other.nextWriteDelGen = nextWriteDelGen;
        other.nextWriteFieldInfosGen = nextWriteFieldInfosGen;
        other.nextWriteDocValuesGen = nextWriteDocValuesGen;
        // deep clone
        foreach (var e in dvUpdatesFiles.EntrySet())
        {
            other.dvUpdatesFiles.Put(e.GetKey(), new HashSet<string>(e.GetValue()));
        }

        foreach (KeyValuePair<int, long[]> e in dvOverlays.EntrySet())
        {
            other.dvOverlays.Put(e.Key, (long[])e.Value.Clone());
        }

        other.fieldInfosFiles.AddAll(fieldInfosFiles);
        return other;
    }

    internal int GetDelCount(bool includeSoftDeletes)
    {
        return includeSoftDeletes ? GetDelCount() + GetSoftDelCount() : GetDelCount();
    }

    private void GenerationAdvanced()
    {
        Volatile.Write(ref sizeInBytes, -1);
        id = StringHelper.RandomId();
    }

    /// <summary>
    /// Returns and Id that uniquely identifies this segment commit or <code>null</code> if there is no
    /// ID assigned. This ID changes each time the segment changes due to a delete, doc-value or field
    /// update.
    /// </summary>
    public virtual byte[] GetId()
    {
        return id == null ? null : (byte[])id.Clone();
    }
}