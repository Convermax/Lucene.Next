using System.Collections;
using System.Runtime.CompilerServices;
using System.Text;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A collection of segmentInfo objects with methods for operating on those segments in relation to
/// the file system.
/// </para>
/// <para>
/// The active segments in the index are stored in the segment info file, <c>segments_N</c>.
/// There may be one or more <c>segments_N</c> files in the index; however, the one with the
/// largest generation is the active one (when older segments_N files are present it's because they
/// temporarily cannot be deleted, or a custom <see cref="IndexDeletionPolicy"/> is in use). This file
/// lists each segment by name and has details about the codec and generation of deletes.
/// </para>
/// <para>
/// Files:
/// </para>
/// <list type="bullet">
/// <item><description><c>segments_N</c>: Header, LuceneVersion, Version, NameCounter, SegCount,
///       MinSegmentLuceneVersion, &lt;SegName, SegID, SegCodec, DelGen, DeletionCount,
///       FieldInfosGen, DocValuesGen, UpdatesFiles, DocValuesOverlays&gt;^SegCount,
///       CommitUserData, Footer</description></item>
/// </list>
/// <para>
/// Data types:
/// </para>
/// <list type="bullet">
/// <item><description>Header --&gt; IndexHeader</description></item>
/// <item><description>LuceneVersion --&gt; Which Lucene code <see cref="Version"/> was used for this commit, written as
///       three vInt: major, minor, bugfix</description></item>
/// <item><description>MinSegmentLuceneVersion --&gt; Lucene code <see cref="Version"/> of the oldest segment, written
///       as three vInt: major, minor, bugfix; this is only written only
///       if there's at least one segment</description></item>
/// <item><description>NameCounter, SegCount, DeletionCount --&gt; Int32</description></item>
/// <item><description>Generation, Version, DelGen, Checksum, FieldInfosGen, DocValuesGen --&gt; Int64</description></item>
/// <item><description>SegID --&gt; Int8&lt;sup&gt;ID_LENGTH&lt;/sup&gt;</description></item>
/// <item><description>SegName, SegCodec --&gt; String</description></item>
/// <item><description>CommitUserData --&gt; Map&lt;String,String&gt;</description></item>
/// <item><description>UpdatesFiles --&gt; Map&lt;Int32, Set&lt;String&gt;&gt;</description></item>
/// <item><description>DocValuesOverlays --&gt; OverlayCount, &lt;FieldNumber, BaseGen, DeltaCount,
///       DeltaGen^DeltaCount&gt;^OverlayCount; OverlayCount, FieldNumber and
///       DeltaCount are Int32, BaseGen and DeltaGen are Int64</description></item>
/// <item><description>Footer --&gt; CodecFooter</description></item>
/// </list>
/// <para>
/// Field Descriptions:
/// </para>
/// <list type="bullet">
/// <item><description>Version counts how often the index has been changed by adding or deleting documents.</description></item>
/// <item><description>NameCounter is used to generate names for new segment files.</description></item>
/// <item><description>SegName is the name of the segment, and is used as the file name prefix for all of the
///       files that compose the segment's index.</description></item>
/// <item><description>DelGen is the generation count of the deletes file. If this is -1, there are no deletes.
///       Anything above zero means there are deletes stored by <see cref="LiveDocsFormat"/>.</description></item>
/// <item><description>DeletionCount records the number of deleted documents in this segment.</description></item>
/// <item><description>SegCodec is the name of the Codec that encoded this segment.</description></item>
/// <item><description>SegID is the identifier of the Codec that encoded this segment.</description></item>
/// <item><description>CommitUserData stores an optional user-supplied opaque Map&lt;String,String&gt; that was
///       passed to <see cref="IndexWriter.SetLiveCommitData(IEnumerable{KeyValuePair{string, string}})"/>.</description></item>
/// <item><description>FieldInfosGen is the generation count of the fieldInfos file. If this is -1, there are no
///       updates to the fieldInfos in that segment. Anything above zero means there are updates to
///       fieldInfos stored by <see cref="FieldInfosFormat"/> .</description></item>
/// <item><description>DocValuesGen is the generation count of the updatable DocValues. If this is -1, there are
///       no updates to DocValues in that segment. Anything above zero means there are updates to
///       DocValues stored by <see cref="DocValuesFormat"/>.</description></item>
/// <item><description>UpdatesFiles stores the set of files that were updated in that segment per field.</description></item>
/// <item><description>DocValuesOverlays records, per field that has incremental (sparse) doc-values updates, the
///       base generation and the delta generations (newest first) overlaid on it at read time; empty
///       for segments without overlays.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SegmentInfos : ICloneable, IEnumerable<SegmentCommitInfo>
{
    /// <summary>
    /// The version at the time when 8.0 was released.
    /// </summary>
    public static readonly int VERSION_74 = 9;
    /// <summary>
    /// The version that recorded SegmentCommitInfo IDs
    /// </summary>
    public static readonly int VERSION_86 = 10;

    /// <summary>
    /// The version that records per-field incremental doc-values overlay generations.
    /// </summary>
    public static readonly int VERSION_10_6 = 11;

    internal static readonly int VERSION_CURRENT = VERSION_10_6;
    /// <summary>
    /// Name of the generation reference file name
    /// </summary>
    internal static readonly string OLD_SEGMENTS_GEN = "segments.gen";
    /// <summary>
    /// Used to name new segments.
    /// </summary>
    public long counter;
    /// <summary>
    /// Counts how often the index has been changed.
    /// </summary>
    public long version;
    // generation of the "segments_N" for the next commit
    private long generation;
    // generation of the "segments_N" file we last successfully read
    private long lastGeneration;
    // or wrote; this is normally the same as generation except if
    // there was an IOException that had interrupted a commit
    /// <summary>
    /// Opaque Map&lt;String, String&gt; that user can specify during IndexWriter.commit
    /// </summary>
    public IDictionary<string, string> userData = Collections.EmptyMap<string, string>();
    private List<SegmentCommitInfo> segments = new List<SegmentCommitInfo>();
    /// <summary>
    /// If non-null, information about loading segments_N files will be printed here.
    /// </summary>
    /// <seealso cref="SetInfoStream"/>
    private static Stream infoStream;
    /// <summary>
    /// Id for this commit; only written starting with Lucene 5.0
    /// </summary>
    private byte[] id;
    /// <summary>
    /// Which Lucene version wrote this commit.
    /// </summary>
    private Version luceneVersion;
    /// <summary>
    /// Version of the oldest segment in the index, or null if there are no segments.
    /// </summary>
    private Version minSegmentLuceneVersion;
    /// <summary>
    /// The Lucene version major that was used to create the index.
    /// </summary>
    private readonly int indexCreatedVersionMajor;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "indexCreatedVersionMajor">the Lucene version major at index creation time, or 6 if the
    ///     index was created before 7.0</param>
    public SegmentInfos(int indexCreatedVersionMajor)
    {
        if (indexCreatedVersionMajor > Version.LATEST.major)
        {
            throw new ArgumentException("indexCreatedVersionMajor is in the future: " + indexCreatedVersionMajor);
        }

        if (indexCreatedVersionMajor < 6)
        {
            throw new ArgumentException("indexCreatedVersionMajor must be >= 6, got: " + indexCreatedVersionMajor);
        }

        this.indexCreatedVersionMajor = indexCreatedVersionMajor;
    }

    /// <summary>
    /// Returns <see cref="SegmentCommitInfo"/> at the provided index.
    /// </summary>
    public SegmentCommitInfo Info(int i)
    {
        return segments[i];
    }

    /// <summary>
    /// Get the generation of the most recent commit to the list of index files (N in the segments_N
    /// file).
    /// </summary>
    /// <param name = "files">-- array of file names to check</param>
    public static long GetLastCommitGeneration(string[] files)
    {
        long max = -1;
        foreach (string file in files)
        {
            if (file.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) && file.StartsWith(OLD_SEGMENTS_GEN, StringComparison.Ordinal) == false)
            {
                long gen = GenerationFromSegmentsFileName(file);
                if (gen > max)
                {
                    max = gen;
                }
            }
        }

        return max;
    }

    /// <summary>
    /// Get the generation of the most recent commit to the index in this directory (N in the
    /// segments_N file).
    /// </summary>
    /// <param name = "directory">-- directory to search for the latest segments_N file</param>
    public static long GetLastCommitGeneration(Directory directory)
    {
        return GetLastCommitGeneration(directory.ListAll());
    }

    /// <summary>
    /// Get the filename of the segments_N file for the most recent commit in the list of index files.
    /// </summary>
    /// <param name = "files">-- array of file names to check</param>
    public static string GetLastCommitSegmentsFileName(string[] files)
    {
        return IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", GetLastCommitGeneration(files));
    }

    /// <summary>
    /// Get the filename of the segments_N file for the most recent commit to the index in this
    /// Directory.
    /// </summary>
    /// <param name = "directory">-- directory to search for the latest segments_N file</param>
    public static string GetLastCommitSegmentsFileName(Directory directory)
    {
        return IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", GetLastCommitGeneration(directory));
    }

    /// <summary>
    /// Get the segments_N filename in use by this segment infos.
    /// </summary>
    public string GetSegmentsFileName()
    {
        return IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", lastGeneration);
    }

    /// <summary>
    /// Parse the generation off the segments file name and return it.
    /// </summary>
    public static long GenerationFromSegmentsFileName(string fileName)
    {
        if (fileName.Equals(OLD_SEGMENTS_GEN))
        {
            throw new ArgumentException("\"" + OLD_SEGMENTS_GEN + "\" is not a valid segment file name since 4.0");
        }
        else if (fileName.Equals(IndexFileNames.SEGMENTS))
        {
            return 0;
        }
        else if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
        {
            return LongUtils.ToInt64(fileName.Substring(1 + IndexFileNames.SEGMENTS.Length), Character.MaxRadix);
        }
        else
        {
            throw new ArgumentException("fileName \"" + fileName + "\" is not a segments file");
        }
    }

    /// <summary>
    /// return generation of the next pending_segments_N that will be written
    /// </summary>
    private long GetNextPendingGeneration()
    {
        if (generation == -1)
        {
            return 1;
        }
        else
        {
            return generation + 1;
        }
    }

    /// <summary>
    /// Since Lucene 5.0, every commit (segments_N) writes a unique id. This will return that id
    /// </summary>
    public byte[] GetId()
    {
        return (byte[])id.Clone();
    }

    /// <summary>
    /// Read a particular segmentFileName. Note that this may throw an IOException if a commit is in
    /// process.
    /// </summary>
    /// <param name = "directory">-- directory containing the segments file</param>
    /// <param name = "segmentFileName">-- segment file to load</param>
    /// <exception cref = "CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public static SegmentInfos ReadCommit(Directory directory, string segmentFileName)
    {
        return ReadCommit(directory, segmentFileName, Version.MIN_SUPPORTED_MAJOR);
    }

    /// <summary>
    /// Read a particular segmentFileName, as long as each segment's <see cref="SegmentInfo.GetMinVersion()"/> within the commit is strictly greater than the provided minimum
    /// supported major version. If the commit's version is older, an <see cref="IndexFormatTooOldException"/> will be thrown. Note that this may throw an IOException if a commit
    /// is in process.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public static SegmentInfos ReadCommit(Directory directory, string segmentFileName, int minSupportedMajorVersion)
    {
        long generation = GenerationFromSegmentsFileName(segmentFileName);
        // System.out.println(Thread.currentThread() + ": SegmentInfos.readCommit " + segmentFileName);
        using (ChecksumIndexInput input = directory.OpenChecksumInput(segmentFileName))
        {
            try
            {
                return ReadCommit(directory, input, generation, minSupportedMajorVersion);
            }
            catch (EndOfStreamException e)
            {
                throw new CorruptIndexException("Unexpected file read error while reading index.", input, e);
            }
            catch (FileNotFoundException e)
            {
                throw new CorruptIndexException("Unexpected file read error while reading index.", input, e);
            }
        }
    }

    /// <summary>
    /// Read the commit from the provided <see cref="ChecksumIndexInput"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public static SegmentInfos ReadCommit(Directory directory, ChecksumIndexInput input, long generation)
    {
        return ReadCommit(directory, input, generation, Version.MIN_SUPPORTED_MAJOR);
    }

    /// <summary>
    /// Read the commit from the provided <see cref="ChecksumIndexInput"/>.
    /// </summary>
    public static SegmentInfos ReadCommit(Directory directory, ChecksumIndexInput input, long generation, int minSupportedMajorVersion)
    {
        Exception priorE = null;
        int format = -1;
        try
        {
            // NOTE: as we want to throw IndexFormatTooOld (vs CorruptIndexException), we need
            // to read the magic ourselves.
            int magic = CodecUtil.ReadBEInt(input);
            if (magic != CodecUtil.CODEC_MAGIC)
            {
                throw new IndexFormatTooOldException(input, magic, CodecUtil.CODEC_MAGIC, CodecUtil.CODEC_MAGIC);
            }

            format = CodecUtil.CheckHeaderNoMagic(input, "segments", VERSION_74, VERSION_CURRENT);
            byte[] id = new byte[StringHelper.ID_LENGTH];
            input.ReadBytes(id, 0, id.Length);
            CodecUtil.CheckIndexHeaderSuffix(input, LongUtils.ToString(generation, Character.MaxRadix));
            Version luceneVersion = Version.FromBits(input.ReadVInt(), input.ReadVInt(), input.ReadVInt());
            int indexCreatedVersion = input.ReadVInt();
            if (luceneVersion.major < indexCreatedVersion)
            {
                throw new CorruptIndexException("Creation version [" + indexCreatedVersion + ".x] can't be greater than the version that wrote the segment infos: [" + luceneVersion + "]", input);
            }

            SegmentInfos infos = new SegmentInfos(indexCreatedVersion);
            infos.id = id;
            infos.generation = generation;
            infos.lastGeneration = generation;
            infos.luceneVersion = luceneVersion;
            ParseSegmentInfos(directory, input, infos, format, minSupportedMajorVersion);
            return infos;
        }
        catch (Exception t)
        {
            priorE = t;
        }
        finally
        {
            if (format >= VERSION_74)
            {
                // oldest supported version
                CodecUtil.CheckFooter(input, priorE);
            }
            else
            {
                throw IOUtils.RethrowAlways(priorE);
            }
        }

        throw new Exception("Unreachable code");
    }

    private static void ParseSegmentInfos(Directory directory, ChecksumIndexInput input, SegmentInfos infos, int format, int minSupportedMajorVersion)
    {
        infos.version = CodecUtil.ReadBELong(input);
        // System.out.println("READ sis version=" + infos.version);
        infos.counter = input.ReadVLong();
        int numSegments = CodecUtil.ReadBEInt(input);
        if (numSegments < 0)
        {
            throw new CorruptIndexException("invalid segment count: " + numSegments, input);
        }

        if (numSegments > 0)
        {
            infos.minSegmentLuceneVersion = Version.FromBits(input.ReadVInt(), input.ReadVInt(), input.ReadVInt());
        }
        else
        {
        }

        long totalDocs = 0;
        for (int seg = 0; seg < numSegments; seg++)
        {
            string segName = input.ReadString();
            byte[] segmentID = new byte[StringHelper.ID_LENGTH];
            input.ReadBytes(segmentID, 0, segmentID.Length);
            Codec codec = ReadCodec(input);
            SegmentInfo info;
            try
            {
                info = codec.SegmentInfoFormat().Read(directory, segName, segmentID, IOContext.READONCE);
            }
            catch (Exception e) when (e is CorruptIndexException or EndOfStreamException or FileNotFoundException)
            {
                // The .si is missing, truncated or failed its checksum. Anything else, e.g. a transient I/O
                // failure, is no evidence of corruption and must propagate as-is.
                throw new CorruptSegmentInfoException(segName, "segment info file: " + segName + ".si cannot be read - it may be missing or corrupt", input, e);
            }

            info.SetCodec(codec);
            totalDocs += info.MaxDoc();
            long delGen = CodecUtil.ReadBELong(input);
            int delCount = CodecUtil.ReadBEInt(input);
            if (delCount < 0 || delCount > info.MaxDoc())
            {
                throw new CorruptIndexException("invalid deletion count: " + delCount + " vs maxDoc=" + info.MaxDoc(), input);
            }

            long fieldInfosGen = CodecUtil.ReadBELong(input);
            long dvGen = CodecUtil.ReadBELong(input);
            int softDelCount = CodecUtil.ReadBEInt(input);
            if (softDelCount < 0 || softDelCount > info.MaxDoc())
            {
                throw new CorruptIndexException("invalid deletion count: " + softDelCount + " vs maxDoc=" + info.MaxDoc(), input);
            }

            if (softDelCount + delCount > info.MaxDoc())
            {
                throw new CorruptIndexException("invalid deletion count: " + (softDelCount + delCount) + " vs maxDoc=" + info.MaxDoc(), input);
            }

            byte[] sciId;
            if (format > VERSION_74)
            {
                byte marker = input.ReadByte();
                switch (marker)
                {
                    case 1:
                        sciId = new byte[StringHelper.ID_LENGTH];
                        input.ReadBytes(sciId, 0, sciId.Length);
                        break;
                    case 0:
                        sciId = null;
                        break;
                    default:
                        throw new CorruptIndexException("invalid SegmentCommitInfo ID marker: " + marker, input);
                }
            }
            else
            {
                sciId = null;
            }

            SegmentCommitInfo siPerCommit = new SegmentCommitInfo(info, delCount, softDelCount, delGen, fieldInfosGen, dvGen, sciId);
            siPerCommit.SetFieldInfosFiles(input.ReadSetOfStrings());
            IDictionary<int, ISet<string>> dvUpdateFiles;
            int numDVFields = CodecUtil.ReadBEInt(input);
            if (numDVFields == 0)
            {
                dvUpdateFiles = Collections.EmptyMap<int, ISet<string>>();
            }
            else
            {
                Dictionary<int, ISet<string>> map = new Dictionary<int, ISet<string>>(numDVFields);
                for (int i = 0; i < numDVFields; i++)
                {
                    map.Put(CodecUtil.ReadBEInt(input), input.ReadSetOfStrings());
                }

                dvUpdateFiles = Collections.UnmodifiableMap(map);
            }

            siPerCommit.SetDocValuesUpdatesFiles(dvUpdateFiles);
            if (format >= VERSION_10_6)
            {
                int numOverlayFields = CodecUtil.ReadBEInt(input);
                for (int i = 0; i < numOverlayFields; i++)
                {
                    int fieldNumber = CodecUtil.ReadBEInt(input);
                    long baseGen = CodecUtil.ReadBELong(input);
                    int numDeltas = CodecUtil.ReadBEInt(input);
                    // Ahead of Java: #17171. Validate against the bytes left before the footer, so that a corrupt count cannot
                    // trigger a huge allocation before the checksum is verified.
                    long remaining = input.Length() - input.GetFilePointer() - CodecUtil.FooterLength();
                    if (numDeltas < 0 || (long)numDeltas * sizeof(long) > remaining)
                    {
                        throw new CorruptIndexException("invalid doc-values overlay delta count: " + numDeltas + " (" + remaining + " bytes remaining)", input);
                    }

                    long[] deltaGens = new long[numDeltas];
                    for (int g = 0; g < numDeltas; g++)
                    {
                        deltaGens[g] = CodecUtil.ReadBELong(input);
                    }

                    siPerCommit.SetDocValuesOverlay(fieldNumber, baseGen, deltaGens);
                }
            }

            infos.Add(siPerCommit);
            Version segmentVersion = info.GetVersion();
            if (segmentVersion.OnOrAfter(infos.minSegmentLuceneVersion) == false)
            {
                throw new CorruptIndexException("segments file recorded minSegmentLuceneVersion=" + infos.minSegmentLuceneVersion + " but segment=" + info + " has older version=" + segmentVersion, input);
            }

            if (infos.indexCreatedVersionMajor >= 7 && segmentVersion.major < infos.indexCreatedVersionMajor)
            {
                throw new CorruptIndexException("segments file recorded indexCreatedVersionMajor=" + infos.indexCreatedVersionMajor + " but segment=" + info + " has older version=" + segmentVersion, input);
            }

            if (infos.indexCreatedVersionMajor >= 7 && info.GetMinVersion() == null)
            {
                throw new CorruptIndexException("segments infos must record minVersion with indexCreatedVersionMajor=" + infos.indexCreatedVersionMajor, input);
            }

            int createdOrSegmentMinVersion = info.GetMinVersion() == null ? infos.indexCreatedVersionMajor : info.GetMinVersion().major;
            // version >=7 are expected to record minVersion
            if (info.GetMinVersion() == null || info.GetMinVersion().major < minSupportedMajorVersion)
            {
                throw new IndexFormatTooOldException(input, "Index has segments derived from Lucene version " + createdOrSegmentMinVersion + ".x and is not supported by Lucene " + Version.LATEST + ". This Lucene version only supports indexes with major version " + minSupportedMajorVersion + " or later (found: " + createdOrSegmentMinVersion + ", minimum supported: " + minSupportedMajorVersion + "). To resolve this issue re-index your data using Lucene " + minSupportedMajorVersion + ".x or later.");
            }
        }

        infos.userData = input.ReadMapOfStrings();
        // LUCENE-6299: check we are in bounds
        if (totalDocs > IndexWriter.GetActualMaxDocs())
        {
            throw new CorruptIndexException("Too many documents: an index cannot exceed " + IndexWriter.GetActualMaxDocs() + " but readers have total maxDoc=" + totalDocs, input);
        }
    }

    private static Codec ReadCodec(DataInput input)
    {
        string name = input.ReadString();
        try
        {
            return Codec.ForName(name);
        }
        catch (ArgumentException e)
        {
            // maybe it's an old default codec that moved
            if (name.StartsWith("Lucene", StringComparison.Ordinal))
            {
                throw new IndexFormatTooOldException(input, "Could not load codec '" + name + "'. " + e.GetMessage() + ". Did you forget to add lucene-backward-codecs.jar?");
            }

            throw;
        }
    }

    /// <summary>
    /// Find the latest commit (<c>segments_N file</c>) and load all <see cref="SegmentCommitInfo"/>s.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public static SegmentInfos ReadLatestCommit(Directory directory)
    {
        return ReadLatestCommit(directory, Version.MIN_SUPPORTED_MAJOR);
    }

    /// <summary>
    /// Find the latest commit (<c>segments_N file</c>) and load all <see cref="SegmentCommitInfo"/>s, as
    /// long as the commit's <see cref="SegmentInfos.GetIndexCreatedVersionMajor()"/> is strictly greater
    /// than the provided minimum supported major version. If the commit's version is older, an <see cref="IndexFormatTooOldException"/> will be thrown.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public static SegmentInfos ReadLatestCommit(Directory directory, int minSupportedMajorVersion)
    {
        return new AnonymousFindSegmentsFile(directory, minSupportedMajorVersion).Run();
    }

    private sealed class AnonymousFindSegmentsFile : FindSegmentsFile<SegmentInfos>
    {
        protected override SegmentInfos DoBody(string segmentFileName)
        {
            return ReadCommit(directory, segmentFileName, minSupportedMajorVersion);
        }

        private new readonly Directory directory;
        private readonly int minSupportedMajorVersion;
        public AnonymousFindSegmentsFile(Directory directory, int minSupportedMajorVersion) : base(directory)
        {
            this.directory = directory;
            this.minSupportedMajorVersion = minSupportedMajorVersion;
        }
    }

    // Only true after prepareCommit has been called and
    // before finishCommit is called
    internal bool pendingCommit;
    private void Write(Directory directory)
    {
        long nextGeneration = GetNextPendingGeneration();
        string segmentFileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.PENDING_SEGMENTS, "", nextGeneration);
        // Always advance the generation on write:
        generation = nextGeneration;
        IndexOutput segnOutput = null;
        try
        {
            segnOutput = directory.CreateOutput(segmentFileName, IOContext.DEFAULT);
            Write(segnOutput);
            segnOutput.Dispose();
            directory.Sync(Collections.Singleton(segmentFileName));
            pendingCommit = true;
        }
        catch (Exception t)
        {
            // try to close the file but suppress any exception:
            IOUtils.CloseWhileSuppressingExceptions(t, segnOutput);
            // Try not to leave a truncated segments_N file in
            // the index:
            IOUtils.DeleteFilesSuppressingExceptions(t, directory, segmentFileName);
            throw;
        }
    }

    /// <summary>
    /// Write ourselves to the provided <see cref="IndexOutput"/>
    /// </summary>
    public void Write(IndexOutput @out)
    {
        CodecUtil.WriteIndexHeader(@out, "segments", VERSION_CURRENT, StringHelper.RandomId(), LongUtils.ToString(generation, Character.MaxRadix));
        @out.WriteVInt(Version.LATEST.major);
        @out.WriteVInt(Version.LATEST.minor);
        @out.WriteVInt(Version.LATEST.bugfix);
        @out.WriteVInt(indexCreatedVersionMajor);
        CodecUtil.WriteBELong(@out, version);
        // write counter
        @out.WriteVLong(counter);
        CodecUtil.WriteBEInt(@out, Size());
        if (Size() > 0)
        {
            Version minSegmentVersion = null;
            // We do a separate loop up front so we can write the minSegmentVersion before
            // any SegmentInfo; this makes it cleaner to throw IndexFormatTooOldExc at read time:
            foreach (SegmentCommitInfo siPerCommit in this)
            {
                Version segmentVersion = siPerCommit.info.GetVersion();
                if (minSegmentVersion == null || segmentVersion.OnOrAfter(minSegmentVersion) == false)
                {
                    minSegmentVersion = segmentVersion;
                }
            }

            @out.WriteVInt(minSegmentVersion.major);
            @out.WriteVInt(minSegmentVersion.minor);
            @out.WriteVInt(minSegmentVersion.bugfix);
        }

        // write infos
        foreach (SegmentCommitInfo siPerCommit in this)
        {
            SegmentInfo si = siPerCommit.info;
            if (indexCreatedVersionMajor >= 7 && si.minVersion == null)
            {
                throw new InvalidOperationException("Segments must record minVersion if they have been created on or after Lucene 7: " + si);
            }

            @out.WriteString(si.name);
            byte[] segmentID = si.GetId();
            if (segmentID.Length != StringHelper.ID_LENGTH)
            {
                throw new InvalidOperationException("cannot write segment: invalid id segment=" + si.name + "id=" + StringHelper.IdToString(segmentID));
            }

            @out.WriteBytes(segmentID, segmentID.Length);
            @out.WriteString(si.GetCodec().GetName());
            CodecUtil.WriteBELong(@out, siPerCommit.GetDelGen());
            int delCount = siPerCommit.GetDelCount();
            if (delCount < 0 || delCount > si.MaxDoc())
            {
                throw new InvalidOperationException("cannot write segment: invalid maxDoc segment=" + si.name + " maxDoc=" + si.MaxDoc() + " delCount=" + delCount);
            }

            CodecUtil.WriteBEInt(@out, delCount);
            CodecUtil.WriteBELong(@out, siPerCommit.GetFieldInfosGen());
            CodecUtil.WriteBELong(@out, siPerCommit.GetDocValuesGen());
            int softDelCount = siPerCommit.GetSoftDelCount();
            if (softDelCount < 0 || softDelCount > si.MaxDoc())
            {
                throw new InvalidOperationException("cannot write segment: invalid maxDoc segment=" + si.name + " maxDoc=" + si.MaxDoc() + " softDelCount=" + softDelCount);
            }

            CodecUtil.WriteBEInt(@out, softDelCount);
            // we ensure that there is a valid ID for this SCI just in case
            // this is manually upgraded outside of IW
            byte[] sciId = siPerCommit.GetId();
            if (sciId != null)
            {
                @out.WriteByte((byte)1);
                if (Asserts.Enabled && !(sciId.Length == StringHelper.ID_LENGTH))
                    throw new InvalidOperationException("invalid SegmentCommitInfo#id: " + Arrays.ToString(sciId));
                @out.WriteBytes(sciId, 0, sciId.Length);
            }
            else
            {
                @out.WriteByte((byte)0);
            }

            @out.WriteSetOfStrings(siPerCommit.GetFieldInfosFiles());
            IDictionary<int, ISet<string>> dvUpdatesFiles = siPerCommit.GetDocValuesUpdatesFiles();
            CodecUtil.WriteBEInt(@out, dvUpdatesFiles.Count);
            foreach (var e in dvUpdatesFiles.EntrySet())
            {
                CodecUtil.WriteBEInt(@out, e.GetKey());
                @out.WriteSetOfStrings(e.GetValue());
            }
            // Doc-values overlays, part of the format since VERSION_10_6 (which VERSION_CURRENT always
            // is).
            // field -> {baseGen, deltaGenNewestFirst...}; empty for segments without overlays.
            IDictionary<int, long[]> overlays = siPerCommit.GetDocValuesOverlays();
            CodecUtil.WriteBEInt(@out, overlays.Count);
            foreach (KeyValuePair<int, long[]> e in overlays.EntrySet())
            {
                long[] packed = e.Value;
                CodecUtil.WriteBEInt(@out, e.Key);
                CodecUtil.WriteBELong(@out, packed[0]); // baseGen
                CodecUtil.WriteBEInt(@out, packed.Length - 1); // number of delta generations
                for (int g = 1; g < packed.Length; g++)
                {
                    CodecUtil.WriteBELong(@out, packed[g]);
                }
            }
        }

        @out.WriteMapOfStrings(userData);
        CodecUtil.WriteFooter(@out);
    }

    /// <summary>
    /// Returns a copy of this instance, also copying each SegmentInfo.
    /// </summary>
    public SegmentInfos Clone()
    {
        try
        {
            SegmentInfos sis = (SegmentInfos)base.MemberwiseClone();
            // deep clone, first recreate all collections:
            sis.segments = new List<SegmentCommitInfo>(Size());
            foreach (SegmentCommitInfo info in this)
            {
                if (Asserts.Enabled && !(info.info.GetCodec() != null))
                    throw new InvalidOperationException("info.info.GetCodec()!=null");
                // dont directly access segments, use add method!!!
                sis.Add(info.Clone());
            }

            sis.userData = new Dictionary<string, string>(userData);
            return sis;
        }
        catch (CloneNotSupportedException e)
        {
            throw new Exception("should not happen", e);
        }
    }

    /// <summary>
    /// version number when this SegmentInfos was generated.
    /// </summary>
    public long GetVersion()
    {
        return version;
    }

    /// <summary>
    /// Returns current generation.
    /// </summary>
    public long GetGeneration()
    {
        return generation;
    }

    /// <summary>
    /// Returns the last successfully read or written generation.
    /// </summary>
    public long GetLastGeneration()
    {
        return lastGeneration;
    }

    /// <summary>
    /// If non-null, information about retries when loading the segments file will be printed to this.
    /// </summary>
    public static void SetInfoStream(Stream infoStream)
    {
        SegmentInfos.infoStream = infoStream;
    }

    /// <summary>
    /// Returns <c>infoStream</c>.
    /// </summary>
    /// <seealso cref="SetInfoStream"/>
    public static Stream GetInfoStream()
    {
        return infoStream;
    }

    /// <summary>
    /// Prints the given message to the infoStream. Note, this method does not check for null
    /// infoStream. It assumes this check has been performed by the caller, which is recommended to
    /// avoid the (usually) expensive message creation.
    /// </summary>
    private static void Message(string message)
    {
        infoStream.Println("SIS [" + Thread.CurrentThread.GetName() + "]: " + message);
    }

    /// <summary>
    /// Utility class for executing code that needs to do something with the current segments file.
    /// This is necessary with lock-less commits because from the time you locate the current segments
    /// file name, until you actually open it, read its contents, or check modified time, etc., it
    /// could have been deleted due to a writer commit finishing.
    /// </summary>
    public abstract class FindSegmentsFile<T>
    {
        internal readonly Directory directory;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        protected FindSegmentsFile(Directory directory)
        {
            this.directory = directory;
        }

        /// <summary>
        /// Locate the most recent <c>segments</c> file and run <see cref="DoBody"/> on it.
        /// </summary>
        public virtual T Run()
        {
            return Run(null);
        }

        /// <summary>
        /// Run <see cref="DoBody"/> on the provided commit.
        /// </summary>
        public virtual T Run(IndexCommit commit)
        {
            if (commit != null)
            {
                if (directory != commit.GetDirectory())
                    throw new IOException("the specified commit does not match the specified Directory");
                return DoBody(commit.GetSegmentsFileName());
            }

            long lastGen = -1;
            long gen = -1;
            IOException exc = null;
            for (; ; )
            {
                lastGen = gen;
                string[] files = directory.ListAll();
                string[] files2 = directory.ListAll();
                Arrays.Sort(files);
                Arrays.Sort(files2);
                if (!Arrays.Equals(files, files2))
                {
                    // listAll() is weakly consistent, this means we hit "concurrent modification exception"
                    continue;
                }

                gen = GetLastCommitGeneration(files);
                if (infoStream != null)
                {
                    Message("directory listing gen=" + gen);
                }

                if (gen == -1)
                {
                    throw new IndexNotFoundException("no segments* file found in " + directory + ": files: " + Arrays.ToString(files));
                }
                else if (gen > lastGen)
                {
                    string segmentFileName = IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", gen);
                    try
                    {
                        T t = DoBody(segmentFileName);
                        if (infoStream != null)
                        {
                            Message("success on " + segmentFileName);
                        }

                        return t;
                    }
                    catch (IOException err)
                    {
                        // Save the original root cause:
                        if (exc == null)
                        {
                            exc = err;
                        }

                        if (infoStream != null)
                        {
                            Message("primary Exception on '" + segmentFileName + "': " + err + "'; will retry: gen = " + gen);
                        }
                    }
                }
                else
                {
                    throw exc;
                }
            }
        }

        /// <summary>
        /// Subclass must implement this. The assumption is an IOException will be thrown if something
        /// goes wrong during the processing that could have been caused by a writer committing.
        /// </summary>
        protected abstract T DoBody(string segmentFileName);
    }

    /// <summary>
    /// Carry over generation numbers from another SegmentInfos
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public void UpdateGeneration(SegmentInfos other)
    {
        lastGeneration = other.lastGeneration;
        generation = other.generation;
    }

    // Carry over generation numbers, and version/counter, from another SegmentInfos
    internal void UpdateGenerationVersionAndCounter(SegmentInfos other)
    {
        UpdateGeneration(other);
        this.version = other.version;
        this.counter = other.counter;
    }

    /// <summary>
    /// Set the generation to be used for the next commit
    /// </summary>
    public void SetNextWriteGeneration(long generation)
    {
        if (generation < this.generation)
        {
            throw new InvalidOperationException("cannot decrease generation to " + generation + " from current generation " + this.generation);
        }

        this.generation = generation;
    }

    internal void RollbackCommit(Directory dir)
    {
        if (pendingCommit)
        {
            pendingCommit = false;
            // we try to clean up our pending_segments_N
            // Must carefully compute fileName from "generation"
            // since lastGeneration isn't incremented:
            string pending = IndexFileNames.FileNameFromGeneration(IndexFileNames.PENDING_SEGMENTS, "", generation);
            // Suppress so we keep throwing the original exception
            // in our caller
            IOUtils.DeleteFilesIgnoringExceptions(dir, pending);
        }
    }

    /// <summary>
    /// <para>
    /// Call this to start a commit. This writes the new segments file, but writes an invalid checksum
    /// at the end, so that it is not visible to readers. Once this is called you must call <see cref="FinishCommit"/> to complete the commit or <see cref="RollbackCommit"/> to abort it.
    /// </para>
    /// <para>
    /// Note: <see cref="Changed()"/> should be called prior to this method if changes have been made to
    /// this <see cref="SegmentInfos"/> instance
    /// </para>
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal void PrepareCommit(Directory dir)
    {
        if (pendingCommit)
        {
            throw new InvalidOperationException("prepareCommit was already called");
        }

        dir.SyncMetaData();
        Write(dir);
    }

    /// <summary>
    /// Returns all file names referenced by SegmentInfo. The returned collection is recomputed on each
    /// invocation.
    /// </summary>
    public ICollection<string> Files(bool includeSegmentsFile)
    {
        HashSet<string> files = new HashSet<string>();
        if (includeSegmentsFile)
        {
            string segmentFileName = GetSegmentsFileName();
            if (segmentFileName != null)
            {
                files.Add(segmentFileName);
            }
        }

        int size = Size();
        for (int i = 0; i < size; i++)
        {
            SegmentCommitInfo info = Info(i);
            files.AddAll(info.Files());
        }

        return files;
    }

    /// <summary>
    /// Returns the committed segments_N filename.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal string FinishCommit(Directory dir)
    {
        if (pendingCommit == false)
        {
            throw new InvalidOperationException("prepareCommit was not called");
        }

        string dest;
        try
        {
            string src = IndexFileNames.FileNameFromGeneration(IndexFileNames.PENDING_SEGMENTS, "", generation);
            dest = IndexFileNames.FileNameFromGeneration(IndexFileNames.SEGMENTS, "", generation);
            dir.Rename(src, dest);
            try
            {
                dir.SyncMetaData();
            }
            catch (Exception t)
            {
                // at this point we already created the file but missed to sync directory let's also
                // remove the renamed file
                IOUtils.DeleteFilesSuppressingExceptions(t, dir, dest);
                throw;
            }
        }
        catch (Exception)
        {
            // deletes pending_segments_N:
            RollbackCommit(dir);
            throw;
        }

        pendingCommit = false;
        lastGeneration = generation;
        return dest;
    }

    /// <summary>
    /// <para>
    /// Writes and syncs to the Directory dir, taking care to remove the segments file on exception
    /// </para>
    /// <para>
    /// Note: <see cref="Changed()"/> should be called prior to this method if changes have been made to
    /// this <see cref="SegmentInfos"/> instance
    /// </para>
    /// </summary>
    public void Commit(Directory dir)
    {
        PrepareCommit(dir);
        FinishCommit(dir);
    }

    /// <summary>
    /// Returns readable description of this segment.
    /// </summary>
    public override string ToString()
    {
        return ToString(false);
    }

    internal string ToStringVerbose()
    {
        return ToString(true);
    }

    internal string ToString(bool verbose)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetSegmentsFileName()).Append(": ");
        int count = Size();
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                buffer.Append(' ');
            }

            if (verbose)
            {
                buffer.Append(Info(i).ToStringVerbose());
            }
            else
            {
                buffer.Append(Info(i).ToString(0));
            }
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Return <c>userData</c> saved with this commit.
    /// </summary>
    /// <seealso cref="IndexWriter.Commit()"/>
    public IDictionary<string, string> GetUserData()
    {
        return userData;
    }

    /// <summary>
    /// Sets the commit data.
    /// </summary>
    public void SetUserData(Dictionary<string, string> data, bool doIncrementVersion)
    {
        if (data == null)
        {
            userData = Collections.EmptyMap<string, string>();
        }
        else
        {
            userData = data;
        }

        if (doIncrementVersion)
        {
            Changed();
        }
    }

    /// <summary>
    /// Replaces all segments in this instance, but keeps generation, version, counter so that future
    /// commits remain write once.
    /// </summary>
    internal void Replace(SegmentInfos other)
    {
        RollbackSegmentInfos(other.AsList());
        lastGeneration = other.lastGeneration;
        userData = other.userData;
    }

    /// <summary>
    /// Returns sum of all segment's maxDocs. Note that this does not include deletions
    /// </summary>
    public int TotalMaxDoc()
    {
        long count = 0;
        foreach (SegmentCommitInfo info in this)
        {
            count += info.info.MaxDoc();
        }

        // we should never hit this, checks should happen elsewhere...
        if (Asserts.Enabled && !(count <= IndexWriter.GetActualMaxDocs()))
            throw new InvalidOperationException("count<=IndexWriter.GetActualMaxDocs()");
        return checked((int)count);
    }

    /// <summary>
    /// Call this before committing if changes have been made to the segments.
    /// </summary>
    public void Changed()
    {
        version++; // System.out.println(Thread.currentThread().getName() + ": SIS.change to version=" + version);
                   // new Throwable().printStackTrace(System.out);
    }

    internal void SetVersion(long newVersion)
    {
        if (newVersion < version)
        {
            throw new ArgumentException("newVersion (=" + newVersion + ") cannot be less than current version (=" + version + ")");
        }

        // System.out.println(Thread.currentThread().getName() + ": SIS.setVersion change from " +
        // version + " to " + newVersion);
        version = newVersion;
    }

    /// <summary>
    /// applies all changes caused by committing a merge to this SegmentInfos
    /// </summary>
    internal void ApplyMergeChanges(MergePolicy.OneMerge merge, bool dropSegment)
    {
        ApplyMergeChanges(merge, dropSegment ? ListUtils.Of<SegmentCommitInfo>() : ListUtils.Of(merge.info));
    }

    /// <summary>
    /// Swap this merge's input segments for <c>toInsert</c>, which holds every surviving output. A
    /// normal merge passes a singleton (or an empty list when the result is fully deleted); a
    /// partitioned merge passes one entry per non-dropped output. All outputs are inserted at the
    /// position of the first input, preserving segment order.
    /// </summary>
    internal void ApplyMergeChanges(MergePolicy.OneMerge merge, IList<SegmentCommitInfo> toInsert)
    {
        foreach (SegmentCommitInfo info in toInsert)
        {
            if (indexCreatedVersionMajor >= 7 && info.info.minVersion == null)
            {
                throw new ArgumentException("All segments must record the minVersion for indices created on or after Lucene 7");
            }
        }

        HashSet<SegmentCommitInfo> mergedAway = new HashSet<SegmentCommitInfo>(merge.segments);
        bool inserted = false;
        int newSegIdx = 0;
        for (int segIdx = 0, cnt = segments.Count; segIdx < cnt; segIdx++)
        {
            if (Asserts.Enabled && !(segIdx >= newSegIdx))
                throw new InvalidOperationException("segIdx>=newSegIdx");
            SegmentCommitInfo info = segments[segIdx];
            if (mergedAway.Contains(info))
            {
                if (!inserted && toInsert.IsEmpty() == false)
                {
                    segments[segIdx] = toInsert[0];
                    newSegIdx++;
                    for (int k = 1; k < toInsert.Count; k++)
                    {
                        segments.Add(newSegIdx++, toInsert[k]);
                        cnt++;
                        segIdx++;
                    }

                    inserted = true;
                }
            }
            else
            {
                segments[newSegIdx] = info;
                newSegIdx++;
            }
        }

        // the rest of the segments in list are duplicates, so don't remove from map, only list!
        segments.SubList(newSegIdx, segments.Count).Clear();
        // Either we found place to insert segment, or, we did
        // not, but only because all segments we merged becamee
        // deleted while we are merging, in which case it should
        // be the case that the new segment is also all deleted,
        // we insert it at the beginning if it should not be dropped:
        if (!inserted && toInsert.IsEmpty() == false)
        {
            segments.InsertRange(0, toInsert);
        }
    }

    internal IList<SegmentCommitInfo> CreateBackupSegmentInfos()
    {
        IList<SegmentCommitInfo> list = new List<SegmentCommitInfo>(Size());
        foreach (SegmentCommitInfo info in this)
        {
            if (Asserts.Enabled && !(info.info.GetCodec() != null))
                throw new InvalidOperationException("info.info.GetCodec()!=null");
            list.Add(info.Clone());
        }

        return list;
    }

    internal void RollbackSegmentInfos(IList<SegmentCommitInfo> infos)
    {
        this.Clear();
        this.AddAll(infos);
    }

    // @Override (comment out until Java 6)
    /// <summary>
    /// Returns an <b>unmodifiable</b> <see cref="IEnumerator{T}"/> of contained segments in order.
    /// </summary>
    public IEnumerator<SegmentCommitInfo> GetEnumerator()
    {
        return AsList().GetEnumerator();
    }

    /// <summary>
    /// Returns all contained segments as an <b>unmodifiable</b> <see cref="IList{T}"/> view.
    /// </summary>
    public IList<SegmentCommitInfo> AsList()
    {
        return Collections.UnmodifiableList(segments);
    }

    /// <summary>
    /// Returns number of <see cref="SegmentCommitInfo"/>s.
    /// </summary>
    public int Size()
    {
        return segments.Count;
    }

    /// <summary>
    /// Appends the provided <see cref="SegmentCommitInfo"/>.
    /// </summary>
    public void Add(SegmentCommitInfo si)
    {
        if (indexCreatedVersionMajor >= 7 && si.info.minVersion == null)
        {
            throw new ArgumentException("All segments must record the minVersion for indices created on or after Lucene 7");
        }

        segments.Add(si);
    }

    /// <summary>
    /// Appends the provided <see cref="SegmentCommitInfo"/>s.
    /// </summary>
    public void AddAll(IEnumerable<SegmentCommitInfo> sis)
    {
        foreach (SegmentCommitInfo si in sis)
        {
            this.Add(si);
        }
    }

    /// <summary>
    /// Clear all <see cref="SegmentCommitInfo"/>s.
    /// </summary>
    public void Clear()
    {
        segments.Clear();
    }

    /// <summary>
    /// <para>
    /// Remove the provided <see cref="SegmentCommitInfo"/>.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: O(N) cost
    /// </para>
    /// </summary>
    public bool Remove(SegmentCommitInfo si)
    {
        return segments.Remove(si);
    }

    /// <summary>
    /// <para>
    /// Remove the <see cref="SegmentCommitInfo"/> at the provided index.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: O(N) cost
    /// </para>
    /// </summary>
    internal void Remove(int index)
    {
        segments.Remove(index);
    }

    /// <summary>
    /// <para>
    /// Return true if the provided <see cref="SegmentCommitInfo"/> is contained.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: O(N) cost
    /// </para>
    /// </summary>
    internal bool Contains(SegmentCommitInfo si)
    {
        return segments.Contains(si);
    }

    /// <summary>
    /// <para>
    /// Returns index of the provided <see cref="SegmentCommitInfo"/>.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: O(N) cost
    /// </para>
    /// </summary>
    internal int IndexOf(SegmentCommitInfo si)
    {
        return segments.IndexOf(si);
    }

    /// <summary>
    /// Returns which Lucene <see cref="Version"/> wrote this commit, or null if the version this index was
    /// written with did not directly record the version.
    /// </summary>
    public Version GetCommitLuceneVersion()
    {
        return luceneVersion;
    }

    /// <summary>
    /// Returns the version of the oldest segment, or null if there are no segments.
    /// </summary>
    public Version GetMinSegmentLuceneVersion()
    {
        return minSegmentLuceneVersion;
    }

    /// <summary>
    /// Return the version major that was used to initially create the index. This version is set when
    /// the index is first created and then never changes. This information was added as of version 7.0
    /// so older indices report 6 as a creation version.
    /// </summary>
    public int GetIndexCreatedVersionMajor()
    {
        return indexCreatedVersionMajor;
    }

    /// <summary>
    /// Returns an <b>unmodifiable</b> <see cref="IEnumerator{T}"/> of contained segments in order.
    /// </summary>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>
    /// Returns a copy of this instance, also copying each SegmentInfo.
    /// </summary>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
