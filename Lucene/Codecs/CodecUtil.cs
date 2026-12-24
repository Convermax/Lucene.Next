using System.Text;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Utility class for reading and writing versioned headers.
/// </para>
/// <para>
/// Writing codec headers is useful to ensure that a file is in the format you think it is.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CodecUtil
{
    // no instance
    private CodecUtil()
    {
    }

    /// <summary>
    /// Constant to identify the start of a codec header.
    /// </summary>
    public static readonly int CODEC_MAGIC = 0x3fd76c17;
    /// <summary>
    /// Constant to identify the start of a codec footer.
    /// </summary>
    public static readonly int FOOTER_MAGIC = ~CODEC_MAGIC;
    /// <summary>
    /// <para>
    /// Writes a codec header, which records both a string to identify the file and a version number.
    /// This header can be parsed and validated with <see cref="CheckHeader(DataInput, string, int, int)">checkHeader()</see>.
    /// </para>
    /// <para>
    /// CodecHeader --&gt; Magic,CodecName,Version
    /// </para>
    /// <list type="bullet">
    /// <item><description>Magic --&gt; Uint32. This identifies the start of the header.
    ///       It is always <see cref="CODEC_MAGIC"/>.</description></item>
    /// <item><description>CodecName --&gt; String. This is a string to identify this
    ///       file.</description></item>
    /// <item><description>Version --&gt; Uint32. Records the version of the file.</description></item>
    /// </list>
    /// <para>
    /// Note that the length of a codec header depends only upon the name of the codec, so this
    /// length can be computed at any time with <see cref="HeaderLength(string)"/>.
    /// </para>
    /// </summary>
    /// <param name="out">Output stream</param>
    /// <param name="codec">String to identify this file. It should be simple ASCII, less than 128 characters
    ///     in length.</param>
    /// <param name="version">Version number</param>
    /// <exception cref="IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <exception cref="ArgumentException">If the codec name is not simple ASCII, or is more than 127
    ///     characters in length</exception>
    public static void WriteHeader(DataOutput @out, string codec, int version)
    {
        BytesRef bytes = new BytesRef(codec);
        if (bytes.length != codec.Length || bytes.length >= 128)
        {
            throw new ArgumentException("codec must be simple ASCII, less than 128 characters in length [got " + codec + "]");
        }

        WriteBEInt(@out, CODEC_MAGIC);
        @out.WriteString(codec);
        WriteBEInt(@out, version);
    }

    /// <summary>
    /// <para>
    /// Writes a codec header for an index file, which records both a string to identify the format of
    /// the file, a version number, and data to identify the file instance (ID and auxiliary suffix
    /// such as generation).
    /// </para>
    /// <para>
    /// This header can be parsed and validated with <see cref="CheckIndexHeader(DataInput, string, int, int, byte[], string)">checkIndexHeader()</see>.
    /// </para>
    /// <para>
    /// IndexHeader --&gt; CodecHeader,ObjectID,ObjectSuffix
    /// </para>
    /// <list type="bullet">
    /// <item><description>CodecHeader --&gt; <see cref="WriteHeader"/></description></item>
    /// <item><description>ObjectID --&gt; byte^16</description></item>
    /// <item><description>ObjectSuffix --&gt; SuffixLength,SuffixBytes</description></item>
    /// <item><description>SuffixLength --&gt; byte</description></item>
    /// <item><description>SuffixBytes --&gt; byte^SuffixLength</description></item>
    /// </list>
    /// <para>
    /// Note that the length of an index header depends only upon the name of the codec and suffix,
    /// so this length can be computed at any time with <see cref="IndexHeaderLength(string, string)"/>.
    /// </para>
    /// </summary>
    /// <param name="out">Output stream</param>
    /// <param name="codec">String to identify the format of this file. It should be simple ASCII, less than
    ///     128 characters in length.</param>
    /// <param name="id">Unique identifier for this particular file instance.</param>
    /// <param name="suffix">auxiliary suffix information for the file. It should be simple ASCII, less than
    ///     256 characters in length.</param>
    /// <param name="version">Version number</param>
    /// <exception cref="IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <exception cref="ArgumentException">If the codec name is not simple ASCII, or is more than 127
    ///     characters in length, or if id is invalid, or if the suffix is not simple ASCII, or more
    ///     than 255 characters in length.</exception>
    public static void WriteIndexHeader(DataOutput @out, string codec, int version, byte[] id, string suffix)
    {
        if (id.Length != StringHelper.ID_LENGTH)
        {
            throw new ArgumentException("Invalid id: " + StringHelper.IdToString(id));
        }

        WriteHeader(@out, codec, version);
        @out.WriteBytes(id, 0, id.Length);
        BytesRef suffixBytes = new BytesRef(suffix);
        if (suffixBytes.length != suffix.Length || suffixBytes.length >= 256)
        {
            throw new ArgumentException("suffix must be simple ASCII, less than 256 characters in length [got " + suffix + "]");
        }

        @out.WriteByte((byte)suffixBytes.length);
        @out.WriteBytes(suffixBytes.bytes, suffixBytes.offset, suffixBytes.length);
    }

    /// <summary>
    /// Computes the length of a codec header.
    /// </summary>
    /// <param name="codec">Codec name.</param>
    /// <returns>length of the entire codec header.</returns>
    /// <seealso cref="WriteHeader(DataOutput, string, int)"/>
    public static int HeaderLength(string codec)
    {
        return 9 + codec.Length;
    }

    /// <summary>
    /// Computes the length of an index header.
    /// </summary>
    /// <param name="codec">Codec name.</param>
    /// <returns>length of the entire index header.</returns>
    /// <seealso cref="WriteIndexHeader(DataOutput, string, int, byte[], string)"/>
    public static int IndexHeaderLength(string codec, string suffix)
    {
        return HeaderLength(codec) + StringHelper.ID_LENGTH + 1 + suffix.Length;
    }

    /// <summary>
    /// <para>
    /// Reads and validates a header previously written with <see cref="WriteHeader(DataOutput, string, int)"/>.
    /// </para>
    /// <para>
    /// When reading a file, supply the expected <c>codec</c> and an expected version range (
    /// <c>minVersion to maxVersion</c>).
    /// </para>
    /// </summary>
    /// <param name="in">Input stream, positioned at the point where the header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name="codec">The expected codec name.</param>
    /// <param name="minVersion">The minimum supported expected version number.</param>
    /// <param name="maxVersion">The maximum supported expected version number.</param>
    /// <returns>The actual version found, when a valid header is found that matches <c>codec</c>,
    ///     with an actual version where <c>minVersion &lt;= actual &lt;= maxVersion</c>. Otherwise an
    ///     exception is thrown.</returns>
    /// <exception cref="CorruptIndexException">If the first four bytes are not <see cref="CODEC_MAGIC"/>, or if the
    ///     actual codec found is not <c>codec</c>.</exception>
    /// <exception cref="IndexFormatTooOldException">If the actual version is less than <c>minVersion</c>.</exception>
    /// <exception cref="IndexFormatTooNewException">If the actual version is greater than <c>maxVersion</c>.</exception>
    /// <exception cref="IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <seealso cref="WriteHeader(DataOutput, string, int)"/>
    public static int CheckHeader(DataInput @in, string codec, int minVersion, int maxVersion)
    {
        // Safety to guard against reading a bogus string:
        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new CorruptIndexException("codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CODEC_MAGIC, @in);
        }

        return CheckHeaderNoMagic(@in, codec, minVersion, maxVersion);
    }

    /// <summary>
    /// Like <see cref="CheckHeader(DataInput, string, int, int)"/> except this version assumes the first int
    /// has already been read and validated from the input.
    /// </summary>
    public static int CheckHeaderNoMagic(DataInput @in, string codec, int minVersion, int maxVersion)
    {
        string actualCodec = @in.ReadString();
        if (!actualCodec.Equals(codec))
        {
            throw new CorruptIndexException("codec mismatch: actual codec=" + actualCodec + " vs expected codec=" + codec, @in);
        }

        int actualVersion = ReadBEInt(@in);
        if (actualVersion < minVersion)
        {
            throw new IndexFormatTooOldException(@in, actualVersion, minVersion, maxVersion);
        }

        if (actualVersion > maxVersion)
        {
            throw new IndexFormatTooNewException(@in, actualVersion, minVersion, maxVersion);
        }

        return actualVersion;
    }

    /// <summary>
    /// <para>
    /// Reads and validates a header previously written with <see cref="WriteIndexHeader(DataOutput, string, int, byte[], string)"/>.
    /// </para>
    /// <para>
    /// When reading a file, supply the expected <c>codec</c>, expected version range (<c>minVersion to maxVersion</c>), and object ID and suffix.
    /// </para>
    /// </summary>
    /// <param name="in">Input stream, positioned at the point where the header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name="codec">The expected codec name.</param>
    /// <param name="minVersion">The minimum supported expected version number.</param>
    /// <param name="maxVersion">The maximum supported expected version number.</param>
    /// <param name="expectedID">The expected object identifier for this file.</param>
    /// <param name="expectedSuffix">The expected auxiliary suffix for this file.</param>
    /// <returns>The actual version found, when a valid header is found that matches <c>codec</c>,
    ///     with an actual version where <c>minVersion &lt;= actual &lt;= maxVersion</c>, and matching
    ///     <c>expectedID</c> and <c>expectedSuffix</c> Otherwise an exception is thrown.</returns>
    /// <exception cref="CorruptIndexException">If the first four bytes are not <see cref="CODEC_MAGIC"/>, or if the
    ///     actual codec found is not <c>codec</c>, or if the <c>expectedID</c> or <c>expectedSuffix</c> do not match.</exception>
    /// <exception cref="IndexFormatTooOldException">If the actual version is less than <c>minVersion</c>.</exception>
    /// <exception cref="IndexFormatTooNewException">If the actual version is greater than <c>maxVersion</c>.</exception>
    /// <exception cref="IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <seealso cref="WriteIndexHeader(DataOutput, string, int, byte[], string)"/>
    public static int CheckIndexHeader(DataInput @in, string codec, int minVersion, int maxVersion, byte[] expectedID, string expectedSuffix)
    {
        int version = CheckHeader(@in, codec, minVersion, maxVersion);
        CheckIndexHeaderID(@in, expectedID);
        CheckIndexHeaderSuffix(@in, expectedSuffix);
        return version;
    }

    /// <summary>
    /// Expert: verifies the incoming <see cref="IndexInput"/> has an index header and that its segment ID
    /// matches the expected one, and then copies that index header into the provided <see cref="DataOutput"/>. This is useful when building compound files.
    /// </summary>
    /// <param name="in">Input stream, positioned at the point where the index header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name="out">Output stream, where the header will be copied to.</param>
    /// <param name="expectedID">Expected segment ID</param>
    /// <exception cref="CorruptIndexException">If the first four bytes are not <see cref="CODEC_MAGIC"/>, or if the
    ///     <c>expectedID</c> does not match.</exception>
    /// <exception cref="IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static void VerifyAndCopyIndexHeader(IndexInput @in, DataOutput @out, byte[] expectedID)
    {
        // make sure it's large enough to have a header and footer
        if (@in.Length() < FooterLength() + HeaderLength(""))
        {
            throw new CorruptIndexException("compound sub-files must have a valid codec header and footer: file is too small (" + @in.Length() + " bytes)", @in);
        }

        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new CorruptIndexException("compound sub-files must have a valid codec header and footer: codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CodecUtil.CODEC_MAGIC, @in);
        }

        // we can't verify these, so we pass-through:
        string codec = @in.ReadString();
        int version = ReadBEInt(@in);
        // verify id:
        CheckIndexHeaderID(@in, expectedID);
        // we can't verify extension either, so we pass-through:
        int suffixLength = @in.ReadByte() & 0xFF;
        byte[] suffixBytes = new byte[suffixLength];
        @in.ReadBytes(suffixBytes, 0, suffixLength);
        // now write the header we just verified
        WriteBEInt(@out, CodecUtil.CODEC_MAGIC);
        @out.WriteString(codec);
        WriteBEInt(@out, version);
        @out.WriteBytes(expectedID, 0, expectedID.Length);
        @out.WriteByte((byte)suffixLength);
        @out.WriteBytes(suffixBytes, 0, suffixLength);
    }

    /// <summary>
    /// Retrieves the full index header from the provided <see cref="IndexInput"/>. This throws <see cref="CorruptIndexException"/> if this file does not appear to be an index file.
    /// </summary>
    public static byte[] ReadIndexHeader(IndexInput @in)
    {
        @in.Seek(0);
        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new CorruptIndexException("codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CODEC_MAGIC, @in);
        }

        string codec = @in.ReadString();
        ReadBEInt(@in);
        @in.Seek(@in.GetFilePointer() + StringHelper.ID_LENGTH);
        int suffixLength = @in.ReadByte() & 0xFF;
        byte[] bytes = new byte[HeaderLength(codec) + StringHelper.ID_LENGTH + 1 + suffixLength];
        @in.Seek(0);
        @in.ReadBytes(bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// Retrieves the full footer from the provided <see cref="IndexInput"/>. This throws <see cref="CorruptIndexException"/> if this file does not have a valid footer.
    /// </summary>
    public static byte[] ReadFooter(IndexInput @in)
    {
        if (@in.Length() < FooterLength())
        {
            throw new CorruptIndexException("misplaced codec footer (file truncated?): length=" + @in.Length() + " but footerLength==" + FooterLength(), @in);
        }

        @in.Seek(@in.Length() - FooterLength());
        ValidateFooter(@in);
        @in.Seek(@in.Length() - FooterLength());
        byte[] bytes = new byte[FooterLength()];
        @in.ReadBytes(bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// Expert: just reads and verifies the object ID of an index header
    /// </summary>
    public static byte[] CheckIndexHeaderID(DataInput @in, byte[] expectedID)
    {
        byte[] id = new byte[StringHelper.ID_LENGTH];
        @in.ReadBytes(id, 0, id.Length);
        if (!Arrays.Equals(id, expectedID))
        {
            throw new CorruptIndexException("file mismatch, expected id=" + StringHelper.IdToString(expectedID) + ", got=" + StringHelper.IdToString(id), @in);
        }

        return id;
    }

    /// <summary>
    /// Expert: just reads and verifies the suffix of an index header
    /// </summary>
    public static string CheckIndexHeaderSuffix(DataInput @in, string expectedSuffix)
    {
        int suffixLength = @in.ReadByte() & 0xFF;
        byte[] suffixBytes = new byte[suffixLength];
        @in.ReadBytes(suffixBytes, 0, suffixBytes.Length);
        string suffix = Encoding.UTF8.GetString(suffixBytes);
        if (!suffix.Equals(expectedSuffix))
        {
            throw new CorruptIndexException("file mismatch, expected suffix=" + expectedSuffix + ", got=" + suffix, @in);
        }

        return suffix;
    }

    /// <summary>
    /// <para>
    /// Writes a codec footer, which records both a checksum algorithm ID and a checksum. This footer
    /// can be parsed and validated with <see cref="CheckFooter(ChecksumIndexInput)">checkFooter()</see>.
    /// </para>
    /// <para>
    /// CodecFooter --&gt; Magic,AlgorithmID,Checksum
    /// </para>
    /// <list type="bullet">
    /// <item><description>Magic --&gt; Uint32. This identifies the start of the footer.
    ///       It is always <see cref="FOOTER_MAGIC"/>.</description></item>
    /// <item><description>AlgorithmID --&gt; Uint32. This indicates the checksum
    ///       algorithm used. Currently this is always 0, for zlib-crc32.</description></item>
    /// <item><description>Checksum --&gt; Uint64. The actual checksum value for all
    ///       previous bytes in the stream, including the bytes from Magic and AlgorithmID.</description></item>
    /// </list>
    /// </summary>
    /// <param name="out">Output stream</param>
    /// <exception cref="IOException">If there is an I/O error writing to the underlying medium.</exception>
    public static void WriteFooter(IndexOutput @out)
    {
        WriteBEInt(@out, FOOTER_MAGIC);
        WriteBEInt(@out, 0);
        WriteCRC(@out);
    }

    /// <summary>
    /// Computes the length of a codec footer.
    /// </summary>
    /// <returns>length of the entire codec footer.</returns>
    /// <seealso cref="WriteFooter(IndexOutput)"/>
    public static int FooterLength()
    {
        return 16;
    }

    /// <summary>
    /// Validates the codec footer previously written by <see cref="WriteFooter"/>.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref="IOException">if the footer is invalid, if the checksum does not match, or if <c>in</c>
    ///     is not properly positioned before the footer at the end of the stream.</exception>
    public static long CheckFooter(ChecksumIndexInput @in)
    {
        ValidateFooter(@in);
        long actualChecksum = @in.GetChecksum();
        long expectedChecksum = ReadCRC(@in);
        if (expectedChecksum != actualChecksum)
        {
            throw new CorruptIndexException("checksum failed (hardware problem?) : expected=" + LongUtils.ToHexString(expectedChecksum) + " actual=" + LongUtils.ToHexString(actualChecksum), @in);
        }

        return actualChecksum;
    }

    /// <summary>
    /// <para>
    /// Validates the codec footer previously written by <see cref="WriteFooter"/>, optionally passing an
    /// unexpected exception that has already occurred.
    /// </para>
    /// <para>
    /// When a <c>priorException</c> is provided, this method will add a suppressed exception
    /// indicating whether the checksum for the stream passes, fails, or cannot be computed, and
    /// rethrow it. Otherwise it behaves the same as <see cref="CheckFooter(ChecksumIndexInput)"/>.
    /// </para>
    /// <para>
    /// Example usage:
    /// </para>
    /// <code>
    /// try (ChecksumIndexInput input = ...) {
    ///   Throwable priorE = null;
    ///   try {
    ///     // ... read a bunch of stuff ...
    ///   } catch (Throwable exception) {
    ///     priorE = exception;
    ///   } finally {
    ///     CodecUtil.checkFooter(input, priorE);
    ///   }
    /// }
    /// </code>
    /// </summary>
    public static void CheckFooter(ChecksumIndexInput @in, Exception priorException)
    {
        if (priorException == null)
        {
            CheckFooter(@in);
        }
        else
        {
            try
            {
                // If we have evidence of corruption then we return the corruption as the
                // main exception and the prior exception gets suppressed. Otherwise we
                // return the prior exception with a suppressed exception that notifies
                // the user that checksums matched.
                long remaining = @in.Length() - @in.GetFilePointer();
                if (remaining < FooterLength())
                {
                    // corruption caused us to read into the checksum footer already: we can't proceed
                    throw new CorruptIndexException("checksum status indeterminate: remaining=" + remaining + "; please run checkindex for more details", @in);
                }
                else
                {
                    // otherwise, skip any unread bytes.
                    @in.SkipBytes(remaining - FooterLength());
                    // now check the footer
                    long checksum = CheckFooter(@in);
                    if (!(priorException is IndexFormatTooOldException))
                    {
                        // If the index format is too old and no corruption, do not add checksums
                        // matching message since this may tend to unnecessarily alarm people who
                        // see "JVM bug" in their logs
                        priorException.AddSuppressed(new CorruptIndexException("checksum passed (" + LongUtils.ToHexString(checksum) + "). possibly transient resource issue, or a Lucene or JVM bug", @in));
                    }
                }
            }
            catch (CorruptIndexException corruptException)
            {
                corruptException.AddSuppressed(priorException);
                throw;
            }
            catch (Exception t)
            {
                // catch-all for things that shouldn't go wrong (e.g. OOM during readInt) but could...
                priorException.AddSuppressed(new CorruptIndexException("checksum status indeterminate: unexpected exception", @in, t));
            }

            throw IOUtils.RethrowAlways(priorException);
        }
    }

    /// <summary>
    /// Returns (but does not validate) the checksum previously written by <see cref="CheckFooter(ChecksumIndexInput)"/>.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref="IOException">if the footer is invalid</exception>
    public static long RetrieveChecksum(IndexInput @in)
    {
        if (@in.Length() < FooterLength())
        {
            throw new CorruptIndexException("misplaced codec footer (file truncated?): length=" + @in.Length() + " but footerLength==" + FooterLength(), @in);
        }

        @in.Seek(@in.Length() - FooterLength());
        ValidateFooter(@in);
        return ReadCRC(@in);
    }

    /// <summary>
    /// Returns (but does not validate) the checksum previously written by <see cref="CheckFooter(ChecksumIndexInput)"/>.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref="IOException">if the footer is invalid</exception>
    public static long RetrieveChecksum(IndexInput @in, long expectedLength)
    {
        if (expectedLength < FooterLength())
        {
            throw new ArgumentException("expectedLength cannot be less than the footer length");
        }

        if (@in.Length() < expectedLength)
        {
            throw new CorruptIndexException("truncated file: length=" + @in.Length() + " but expectedLength==" + expectedLength, @in);
        }
        else if (@in.Length() > expectedLength)
        {
            throw new CorruptIndexException("file too long: length=" + @in.Length() + " but expectedLength==" + expectedLength, @in);
        }

        return RetrieveChecksum(@in);
    }

    private static void ValidateFooter(IndexInput @in)
    {
        long remaining = @in.Length() - @in.GetFilePointer();
        long expected = FooterLength();
        if (remaining < expected)
        {
            throw new CorruptIndexException("misplaced codec footer (file truncated?): remaining=" + remaining + ", expected=" + expected + ", fp=" + @in.GetFilePointer(), @in);
        }
        else if (remaining > expected)
        {
            throw new CorruptIndexException("misplaced codec footer (file extended?): remaining=" + remaining + ", expected=" + expected + ", fp=" + @in.GetFilePointer(), @in);
        }

        int magic = ReadBEInt(@in);
        if (magic != FOOTER_MAGIC)
        {
            throw new CorruptIndexException("codec footer mismatch (file truncated?): actual footer=" + magic + " vs expected footer=" + FOOTER_MAGIC, @in);
        }

        int algorithmID = ReadBEInt(@in);
        if (algorithmID != 0)
        {
            throw new CorruptIndexException("codec footer mismatch: unknown algorithmID: " + algorithmID, @in);
        }
    }

    /// <summary>
    /// Number of bytes between consecutive merge abort checks during <see cref="ChecksumEntireFile(IndexInput, MergePolicy.OneMerge)"/>. Files smaller than this are checksummed
    /// in one shot without checking for abort.
    /// </summary>
    private static readonly long ABORT_CHECK_INTERVAL = 1024 * 1024;

    /// <summary>
    /// <para>
    /// Clones the provided input, reads all bytes from the file, and calls <see cref="CheckFooter(ChecksumIndexInput)"/>
    /// </para>
    /// <para>
    /// Note that this method may be slow, as it must process the entire file. If you just need to
    /// extract the checksum value, call <see cref="RetrieveChecksum(IndexInput)"/>.
    /// </para>
    /// </summary>
    public static long ChecksumEntireFile(IndexInput input)
    {
        return ChecksumEntireFile(input, null, long.MaxValue);
    }

    /// <summary>
    /// Like <see cref="ChecksumEntireFile(IndexInput)"/>, but periodically checks whether the provided
    /// merge has been aborted. This avoids spending a long time checksumming a large file when the
    /// merge has already been cancelled.
    /// </summary>
    /// <param name="input">the index input to checksum</param>
    /// <param name="merge">the merge to check for abort, or <c>null</c> to behave like <see cref="ChecksumEntireFile(IndexInput)"/></param>
    /// <exception cref="Lucene.Index.MergePolicy.MergeAbortedException">if the merge is aborted during checksumming</exception>
    public static long ChecksumEntireFile(IndexInput input, MergePolicy.OneMerge merge)
    {
        return ChecksumEntireFile(input, merge, ABORT_CHECK_INTERVAL);
    }

    internal static long ChecksumEntireFile(IndexInput input, MergePolicy.OneMerge merge, long abortCheckInterval)
    {
        if (merge != null && merge.AreInputsVerified())
        {
            // This merge read this file end to end once already, and a second pass over the same bytes
            // cannot find anything the first one missed. Reading the footer still catches a truncated
            // file. Read it off a clone, as the full check below does: the caller's input is live and
            // seeking it would move a position the caller still depends on.
            return RetrieveChecksum(input.Clone());
        }

        IndexInput clone = input.Clone();
        clone.Seek(0);
        ChecksumIndexInput @in = new BufferedChecksumIndexInput(clone);
        if (Asserts.Enabled && !(@in.GetFilePointer() == 0))
            throw new InvalidOperationException("@in.GetFilePointer()==0");
        long len = @in.Length();
        if (len < FooterLength())
        {
            throw new CorruptIndexException("misplaced codec footer (file truncated?): length=" + len + " but footerLength==" + FooterLength(), input);
        }

        long target = len - FooterLength();
        if (merge == null || target <= abortCheckInterval)
        {
            @in.Seek(target);
        }
        else
        {
            while (@in.GetFilePointer() < target)
            {
                @in.Seek(Math.Min(@in.GetFilePointer() + abortCheckInterval, target));
                merge.CheckAborted();
            }
        }

        return CheckFooter(@in);
    }

    /// <summary>
    /// Reads CRC32 value as a 64-bit long from the input.
    /// </summary>
    /// <exception cref = "CorruptIndexException">if CRC is formatted incorrectly (wrong bits set)</exception>
    /// <exception cref = "IOException">if an i/o error occurs</exception>
    internal static long ReadCRC(IndexInput input)
    {
        long value = ReadBELong(input);
        if ((value & unchecked((long)0xFFFFFFFF00000000)) != 0)
        {
            throw new CorruptIndexException("Illegal CRC-32 checksum: " + value, input);
        }

        return value;
    }

    /// <summary>
    /// Writes CRC32 value as a 64-bit long to the output.
    /// </summary>
    /// <exception cref="InvalidOperationException">if CRC is formatted incorrectly (wrong bits set)</exception>
    /// <exception cref="IOException">if an i/o error occurs</exception>
    internal static void WriteCRC(IndexOutput output)
    {
        long value = output.GetChecksum();
        if ((value & unchecked((long)0xFFFFFFFF00000000)) != 0)
        {
            throw new InvalidOperationException("Illegal CRC-32 checksum: " + value + " (resource=" + output + ")");
        }

        WriteBELong(output, value);
    }

    /// <summary>
    /// write int value on header / footer with big endian order
    /// </summary>
    public static void WriteBEInt(DataOutput @out, int i)
    {
        @out.WriteByte((byte)(i >> 24));
        @out.WriteByte((byte)(i >> 16));
        @out.WriteByte((byte)(i >> 8));
        @out.WriteByte((byte)i);
    }

    /// <summary>
    /// write long value on header / footer with big endian order
    /// </summary>
    public static void WriteBELong(DataOutput @out, long l)
    {
        WriteBEInt(@out, (int)(l >> 32));
        WriteBEInt(@out, (int)l);
    }

    /// <summary>
    /// read int value from header / footer with big endian order
    /// </summary>
    public static int ReadBEInt(DataInput @in)
    {
        return ((@in.ReadByte() & 0xFF) << 24) | ((@in.ReadByte() & 0xFF) << 16) | ((@in.ReadByte() & 0xFF) << 8) | (@in.ReadByte() & 0xFF);
    }

    /// <summary>
    /// read long value from header / footer with big endian order
    /// </summary>
    public static long ReadBELong(DataInput @in)
    {
        return (((long)ReadBEInt(@in)) << 32) | (ReadBEInt(@in) & 0xFFFFFFFFL);
    }
}
