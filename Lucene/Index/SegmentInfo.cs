using Lucene.Codecs;
using Lucene.Search;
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

namespace Lucene.Index;
public sealed class SegmentInfo
{
    // TODO: remove these from this class, for now this is the representation
    /// <summary>
    /// Used by some member fields to mean not present (e.g., norms, deletions).
    /// </summary>
     // e.g. no norms; no deletes;
    public static readonly int NO = -1;
    /// <summary>
    /// Used by some member fields to mean present (e.g., norms, deletions).
    /// </summary>
     // e.g. have norms; have deletes;
    public static readonly int YES = 1;
    /// <summary>
    /// Unique segment name in the directory.
    /// </summary>
    public readonly string name;
    // number of docs in seg
    private int maxDoc;
    /// <summary>
    /// Where this segment resides.
    /// </summary>
    public readonly Lucene.Store.Directory dir;
    private bool isCompoundFile;
    /// <summary>
    /// Id that uniquely identifies this segment.
    /// </summary>
    private readonly byte[] id;
    private Codec codec;
    private IDictionary<string, string> diagnostics;
    private IDictionary<string, string> attributes;
    private readonly Sort indexSort;
    // Tracks the Lucene version this segment was created with, since 3.1. Null
    // indicates an older than 3.0 index, and it's used to detect a too old index.
    // The format expected is "x.y" - "2.x" for pre-3.0 indexes (or null), and
    // specific versions afterwards ("3.0.0", "3.1.0" etc.).
    // see o.a.l.util.Version.
    private readonly Lucene.Util.Version version;
    // Tracks the minimum version that contributed documents to a segment. For
    // flush segments, that is the version that wrote it. For merged segments,
    // this is the minimum minVersion of all the segments that have been merged
    // into this segment
    internal Lucene.Util.Version minVersion;
    private bool hasBlocks;
    internal void SetDiagnostics(Dictionary<string, string> diagnostics)
    {
        this.diagnostics = Map.CopyOf(Objects.RequireNonNull(diagnostics));
    }

    /// <summary>
    /// Adds or modifies this segment's diagnostics.
    /// 
    /// <p>Entries in the given map whose keys are not present in the current diagnostics are added.
    /// Otherwise, existing entries are modified with the given map's value.
    /// </summary>
    /// <param name = "diagnostics">the additional diagnostics</param>
    public void AddDiagnostics(IDictionary<string, string> diagnostics)
    {
        Objects.RequireNonNull(diagnostics);
        Dictionary<string, string> copy = new Dictionary<string, string>(this.diagnostics);
        copy.PutAll(diagnostics);
        SetDiagnostics(copy);
    }

    /// <summary>
    /// Returns diagnostics saved into the segment when it was written. The map is immutable.
    /// </summary>
    public IDictionary<string, string> GetDiagnostics()
    {
        return diagnostics;
    }

    /// <summary>
    /// Construct a new complete SegmentInfo instance from input.
    /// 
    /// <p>Note: this is public only to allow access from the codecs package.
    /// </summary>
    public SegmentInfo(Lucene.Store.Directory dir, Lucene.Util.Version version, Lucene.Util.Version minVersion, string name, int maxDoc, bool isCompoundFile, bool hasBlocks, Codec codec, IDictionary<string, string> diagnostics, byte[] id, IDictionary<string, string> attributes, Sort indexSort)
    {
        if (Asserts.Enabled && !(!(dir is TrackingDirectoryWrapper)))
            throw new InvalidOperationException("!(dirisTrackingDirectoryWrapper)");
        this.dir = Objects.RequireNonNull(dir);
        this.version = Objects.RequireNonNull(version);
        this.minVersion = minVersion;
        this.name = Objects.RequireNonNull(name);
        this.maxDoc = maxDoc;
        this.isCompoundFile = isCompoundFile;
        this.hasBlocks = hasBlocks;
        this.codec = codec;
        this.diagnostics = Map.CopyOf(Objects.RequireNonNull(diagnostics));
        this.id = id;
        if (id.Length != StringHelper.ID_LENGTH)
        {
            throw new ArgumentException("invalid id: " + DummyArrays.ToString(id));
        }

        this.attributes = Map.CopyOf(Objects.RequireNonNull(attributes));
        this.indexSort = indexSort;
    }

    /// <summary>
    /// Mark whether this segment is stored as a compound file.
    /// </summary>
    /// <param name = "isCompoundFile">true if this is a compound file; else, false</param>
    internal void SetUseCompoundFile(bool isCompoundFile)
    {
        this.isCompoundFile = isCompoundFile;
    }

    /// <summary>
    /// Returns true if this segment is stored as a compound file; else, false.
    /// </summary>
    public bool GetUseCompoundFile()
    {
        return isCompoundFile;
    }

    /// <summary>
    /// Returns true if this segment contains documents written as blocks.
    /// </summary>
    /// <remarks>@seeLeafMetaData#hasBlocks()</remarks>
    public bool GetHasBlocks()
    {
        return hasBlocks;
    }

    /// <summary>
    /// Sets the hasBlocks property to true. This setting is viral and can't be unset.
    /// </summary>
    internal void SetHasBlocks()
    {
        hasBlocks = true;
    }

    /// <summary>
    /// Can only be called once.
    /// </summary>
    public void SetCodec(Codec codec)
    {
        if (Asserts.Enabled && !(this.codec == null))
            throw new InvalidOperationException("this.codec==null");
        if (codec == null)
        {
            throw new ArgumentException("codec must be non-null");
        }

        this.codec = codec;
    }

    /// <summary>
    /// Return {@link Codec} that wrote this segment.
    /// </summary>
    public Codec GetCodec()
    {
        return codec;
    }

    /// <summary>
    /// Returns number of documents in this segment (deletions are not taken into account).
    /// </summary>
    public int MaxDoc()
    {
        if (this.maxDoc == -1)
        {
            throw new InvalidOperationException("maxDoc isn't set yet");
        }

        return maxDoc;
    }

    // NOTE: leave package private
    internal void SetMaxDoc(int maxDoc)
    {
        if (this.maxDoc != -1)
        {
            throw new InvalidOperationException("maxDoc was already set: this.maxDoc=" + this.maxDoc + " vs maxDoc=" + maxDoc);
        }

        this.maxDoc = maxDoc;
    }

    /// <summary>
    /// Return all files referenced by this SegmentInfo.
    /// </summary>
    public ISet<string> Files()
    {
        if (setFiles == null)
        {
            throw new InvalidOperationException("files were not computed yet; segment=" + name + " maxDoc=" + maxDoc);
        }

        return Collections.UnmodifiableSet(setFiles);
    }

    /// <summary>
    /// Used for debugging. Format may suddenly change.
    /// 
    /// <p>Current format looks like <code>_a(3.1):c45/4</code>, which means the segment's name is
    /// <code>_a</code>; it was created with Lucene 3.1 (or '?' if it's unknown); it's using compound
    /// file format (would be <code>C</code> if not compound); it has 45 documents; it has 4 deletions
    /// (this part is left off when there are no deletions).
    /// 
    /// <p>There is also {@link #toStringVerbose()} that includes more info about the segment. It is be
    /// used to print detailed info when the segment is first written or read.
    /// </summary>
    public string ToString(int delCount)
    {
        StringBuilder s = new StringBuilder();
        s.Append(name).Append('(').Append(version == null ? "?" : version).Append(')').Append(':');
        char cfs = GetUseCompoundFile() ? 'c' : 'C';
        s.Append(cfs);
        s.Append(maxDoc);
        if (delCount != 0)
        {
            s.Append('/').Append(delCount);
        }

        return s.ToString();
    }

    public override string ToString()
    {
        return ToString(0);
    }

    /// <summary>
    /// Logged by InfoStream when the segment is first flushed. Format may change. Appends more
    /// information to the basic toString().
    /// </summary>
    internal string ToStringVerbose()
    {
        StringBuilder s = new StringBuilder();
        s.Append(ToString(0));
        if (indexSort != null)
        {
            s.Append(":[indexSort=");
            s.Append(indexSort);
            s.Append(']');
        }

        if (!diagnostics.IsEmpty())
        {
            s.Append(":[diagnostics=");
            s.Append(diagnostics.MapToString());
            s.Append(']');
        }

        IDictionary<string, string> attributes = GetAttributes();
        if (!attributes.IsEmpty())
        {
            s.Append(":[attributes=");
            s.Append(attributes.MapToString());
            s.Append(']');
        }

        return s.ToString();
    }

    /// <summary>
    /// We consider another SegmentInfo instance equal if it has the same dir and same name.
    /// </summary>
    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj is Lucene.Index.SegmentInfo other)
        {
            return other.dir == dir && other.name.Equals(name);
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        return dir.GetHashCode() + name.GetHashCode();
    }

    /// <summary>
    /// Returns the version of the code which wrote the segment.
    /// </summary>
    public Lucene.Util.Version GetVersion()
    {
        return version;
    }

    /// <summary>
    /// Return the minimum Lucene version that contributed documents to this segment, or {@code null}
    /// if it is unknown.
    /// </summary>
    public Lucene.Util.Version GetMinVersion()
    {
        return minVersion;
    }

    /// <summary>
    /// Return the id that uniquely identifies this segment.
    /// </summary>
    public byte[] GetId()
    {
        return (byte[])id.Clone();
    }

    private HashSet<string> setFiles;
    /// <summary>
    /// Sets the files written for this segment.
    /// </summary>
    public void SetFiles(ICollection<string> files)
    {
        setFiles = new HashSet<string>();
        AddFiles(files);
    }

    /// <summary>
    /// Add these files to the set of files written for this segment.
    /// </summary>
    public void AddFiles(ICollection<string> files)
    {
        CheckFileNames(files);
        foreach (string f in files)
        {
            setFiles.Add(NamedForThisSegment(f));
        }
    }

    /// <summary>
    /// Add this file to the set of files written for this segment.
    /// </summary>
    public void AddFile(string file)
    {
        CheckFileNames(Collections.Singleton(file));
        setFiles.Add(NamedForThisSegment(file));
    }

    private void CheckFileNames(ICollection<string> files)
    {
        Matcher m = IndexFileNames.CODEC_FILE_PATTERN.Matcher("");
        foreach (string file in files)
        {
            m.Reset(file);
            if (!m.Matches())
            {
                throw new ArgumentException("invalid codec filename '" + file + "', must match: " + IndexFileNames.CODEC_FILE_PATTERN.Pattern());
            }

            if (file.ToLowerCase(Locale.ROOT).EndsWith(".tmp", StringComparison.Ordinal))
            {
                throw new ArgumentException("invalid codec filename '" + file + "', cannot end with .tmp extension");
            }
        }
    }

    /// <summary>
    /// strips any segment name from the file, naming it with this segment this is because "segment
    /// names" can change, e.g. by addIndexes(Dir)
    /// </summary>
    internal string NamedForThisSegment(string file)
    {
        return name + IndexFileNames.StripSegmentName(file);
    }

    /// <summary>
    /// Get a codec attribute value, or null if it does not exist
    /// </summary>
    public string GetAttribute(string key)
    {
        lock (this)
        {
            return attributes.GetOrDefault(key, null);
        }
    }

    /// <summary>
    /// Puts a codec attribute value.
    /// 
    /// <p>This is a key-value mapping for the field that the codec can use to store additional
    /// metadata, and will be available to the codec when reading the segment via {@link
    /// #getAttribute(String)}
    /// 
    /// <p>If a value already exists for the field, it will be replaced with the new value. This method
    /// make a copy on write for every attribute change.
    /// </summary>
    public string PutAttribute(string key, string value)
    {
        lock (this)
        {
            Dictionary<string, string> newMap = new Dictionary<string, string>(attributes);
            string oldValue = newMap.Put(key, value);
            // This needs to be thread-safe because multiple threads may be updating (different) attributes
            // at the same time due to concurrent merging, plus some threads may be calling toString() on
            // segment info while other threads are updating attributes.
            // We use unmodifiableMap instead of Map.copyOf to avoid an unnecessary copy.
            attributes = Collections.UnmodifiableMap(newMap);
            return oldValue;
        }
    }

    /// <summary>
    /// Returns the internal codec attributes map.
    /// </summary>
    /// <returns>internal codec attributes map.</returns>
    public IDictionary<string, string> GetAttributes()
    {
        lock (this)
        {
            return attributes;
        }
    }

    /// <summary>
    /// Return the sort order of this segment, or null if the index has no sort.
    /// </summary>
    public Sort GetIndexSort()
    {
        return indexSort;
    }
}