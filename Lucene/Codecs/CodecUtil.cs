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

namespace Lucene.Codecs;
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
    /// Writes a codec header, which records both a string to identify the file and a version number.
    /// This header can be parsed and validated with {@link #checkHeader(DataInput, String, int, int)
    /// checkHeader()}.
    /// 
    /// <p>CodecHeader --&gt; Magic,CodecName,Version
    /// 
    /// <ul>
    ///   <li>Magic --&gt; {@link DataOutput#writeInt Uint32}. This identifies the start of the header.
    ///       It is always {@value #CODEC_MAGIC}.
    ///   <li>CodecName --&gt; {@link DataOutput#writeString String}. This is a string to identify this
    ///       file.
    ///   <li>Version --&gt; {@link DataOutput#writeInt Uint32}. Records the version of the file.
    /// </ul>
    /// 
    /// <p>Note that the length of a codec header depends only upon the name of the codec, so this
    /// length can be computed at any time with {@link #headerLength(String)}.
    /// </summary>
    /// <param name = "out">Output stream</param>
    /// <param name = "codec">String to identify this file. It should be simple ASCII, less than 128 characters
    ///     in length.</param>
    /// <param name = "version">Version number</param>
    /// <exception cref = "IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <exception cref = "IllegalArgumentException">If the codec name is not simple ASCII, or is more than 127
    ///     characters in length</exception>
    public static void WriteHeader(Lucene.Store.DataOutput @out, string codec, int version)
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
    /// Writes a codec header for an index file, which records both a string to identify the format of
    /// the file, a version number, and data to identify the file instance (ID and auxiliary suffix
    /// such as generation).
    /// 
    /// <p>This header can be parsed and validated with {@link #checkIndexHeader(DataInput, String,
    /// int, int, byte[], String) checkIndexHeader()}.
    /// 
    /// <p>IndexHeader --&gt; CodecHeader,ObjectID,ObjectSuffix
    /// 
    /// <ul>
    ///   <li>CodecHeader --&gt; {@link #writeHeader}
    ///   <li>ObjectID --&gt; {@link DataOutput#writeByte byte}<sup>16</sup>
    ///   <li>ObjectSuffix --&gt; SuffixLength,SuffixBytes
    ///   <li>SuffixLength --&gt; {@link DataOutput#writeByte byte}
    ///   <li>SuffixBytes --&gt; {@link DataOutput#writeByte byte}<sup>SuffixLength</sup>
    /// </ul>
    /// 
    /// <p>Note that the length of an index header depends only upon the name of the codec and suffix,
    /// so this length can be computed at any time with {@link #indexHeaderLength(String,String)}.
    /// </summary>
    /// <param name = "out">Output stream</param>
    /// <param name = "codec">String to identify the format of this file. It should be simple ASCII, less than
    ///     128 characters in length.</param>
    /// <param name = "id">Unique identifier for this particular file instance.</param>
    /// <param name = "suffix">auxiliary suffix information for the file. It should be simple ASCII, less than
    ///     256 characters in length.</param>
    /// <param name = "version">Version number</param>
    /// <exception cref = "IOException">If there is an I/O error writing to the underlying medium.</exception>
    /// <exception cref = "IllegalArgumentException">If the codec name is not simple ASCII, or is more than 127
    ///     characters in length, or if id is invalid, or if the suffix is not simple ASCII, or more
    ///     than 255 characters in length.</exception>
    public static void WriteIndexHeader(Lucene.Store.DataOutput @out, string codec, int version, byte[] id, string suffix)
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

        @out.WriteByte((byte)(suffixBytes.length));
        @out.WriteBytes(suffixBytes.bytes, suffixBytes.offset, suffixBytes.length);
    }

    /// <summary>
    /// Computes the length of a codec header.
    /// </summary>
    /// <param name = "codec">Codec name.</param>
    /// <returns>length of the entire codec header.</returns>
    /// <remarks>@see#writeHeader(DataOutput, String, int)</remarks>
    public static int HeaderLength(string codec)
    {
        return 9 + codec.Length;
    }

    /// <summary>
    /// Computes the length of an index header.
    /// </summary>
    /// <param name = "codec">Codec name.</param>
    /// <returns>length of the entire index header.</returns>
    /// <remarks>@see#writeIndexHeader(DataOutput, String, int, byte[], String)</remarks>
    public static int IndexHeaderLength(string codec, string suffix)
    {
        return HeaderLength(codec) + StringHelper.ID_LENGTH + 1 + suffix.Length;
    }

    /// <summary>
    /// Reads and validates a header previously written with {@link #writeHeader(DataOutput, String,
    /// int)}.
    /// 
    /// <p>When reading a file, supply the expected <code>codec</code> and an expected version range (
    /// <code>minVersion to maxVersion</code>).
    /// </summary>
    /// <param name = "in">Input stream, positioned at the point where the header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name = "codec">The expected codec name.</param>
    /// <param name = "minVersion">The minimum supported expected version number.</param>
    /// <param name = "maxVersion">The maximum supported expected version number.</param>
    /// <returns>The actual version found, when a valid header is found that matches <code>codec</code>,
    ///     with an actual version where {@code minVersion <  =  actual  <  =  maxVersion } . Otherwise  an  ///exception  is  thrown. </returns>
    /// <exception cref = "CorruptIndexException">If the first four bytes are not {@link #CODEC_MAGIC}, or if the
    ///     actual codec found is not <code>codec</code>.</exception>
    /// <exception cref = "IndexFormatTooOldException">If the actual version is less than <code>minVersion</code>.</exception>
    /// <exception cref = "IndexFormatTooNewException">If the actual version is greater than <code>maxVersion
    ///     </code>.</exception>
    /// <exception cref = "IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <remarks>@see#writeHeader(DataOutput, String, int)</remarks>
    public static int CheckHeader(Lucene.Store.DataInput @in, string codec, int minVersion, int maxVersion)
    {
        // Safety to guard against reading a bogus string:
        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new Lucene.Index.CorruptIndexException("codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CODEC_MAGIC, @in);
        }

        return CheckHeaderNoMagic(@in, codec, minVersion, maxVersion);
    }

    /// <summary>
    /// Like {@link #checkHeader(DataInput,String,int,int)} except this version assumes the first int
    /// has already been read and validated from the input.
    /// </summary>
    public static int CheckHeaderNoMagic(Lucene.Store.DataInput @in, string codec, int minVersion, int maxVersion)
    {
        string actualCodec = @in.ReadString();
        if (!actualCodec.Equals(codec))
        {
            throw new Lucene.Index.CorruptIndexException("codec mismatch: actual codec=" + actualCodec + " vs expected codec=" + codec, @in);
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
    /// Reads and validates a header previously written with {@link #writeIndexHeader(DataOutput,
    /// String, int, byte[], String)}.
    /// 
    /// <p>When reading a file, supply the expected <code>codec</code>, expected version range (<code>
    /// minVersion to maxVersion</code>), and object ID and suffix.
    /// </summary>
    /// <param name = "in">Input stream, positioned at the point where the header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name = "codec">The expected codec name.</param>
    /// <param name = "minVersion">The minimum supported expected version number.</param>
    /// <param name = "maxVersion">The maximum supported expected version number.</param>
    /// <param name = "expectedID">The expected object identifier for this file.</param>
    /// <param name = "expectedSuffix">The expected auxiliary suffix for this file.</param>
    /// <returns>The actual version found, when a valid header is found that matches <code>codec</code>,
    ///     with an actual version where {@code minVersion <  =  actual  <  =  maxVersion } , and  matching 
    ///     <code>expectedID</code> and <code>expectedSuffix</code> Otherwise an exception is thrown.</returns>
    /// <exception cref = "CorruptIndexException">If the first four bytes are not {@link #CODEC_MAGIC}, or if the
    ///     actual codec found is not <code>codec</code>, or if the <code>expectedID</code> or <code>
    ///     expectedSuffix</code> do not match.</exception>
    /// <exception cref = "IndexFormatTooOldException">If the actual version is less than <code>minVersion</code>.</exception>
    /// <exception cref = "IndexFormatTooNewException">If the actual version is greater than <code>maxVersion
    ///     </code>.</exception>
    /// <exception cref = "IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <remarks>@see#writeIndexHeader(DataOutput, String, int, byte[],String)</remarks>
    public static int CheckIndexHeader(Lucene.Store.DataInput @in, string codec, int minVersion, int maxVersion, byte[] expectedID, string expectedSuffix)
    {
        int version = CheckHeader(@in, codec, minVersion, maxVersion);
        CheckIndexHeaderID(@in, expectedID);
        CheckIndexHeaderSuffix(@in, expectedSuffix);
        return version;
    }

    /// <summary>
    /// Expert: verifies the incoming {@link IndexInput} has an index header and that its segment ID
    /// matches the expected one, and then copies that index header into the provided {@link
    /// DataOutput}. This is useful when building compound files.
    /// </summary>
    /// <param name = "in">Input stream, positioned at the point where the index header was previously written.
    ///     Typically this is located at the beginning of the file.</param>
    /// <param name = "out">Output stream, where the header will be copied to.</param>
    /// <param name = "expectedID">Expected segment ID</param>
    /// <exception cref = "CorruptIndexException">If the first four bytes are not {@link #CODEC_MAGIC}, or if the
    ///     <code>expectedID</code> does not match.</exception>
    /// <exception cref = "IOException">If there is an I/O error reading from the underlying medium.</exception>
    /// <remarks>@lucene.internal</remarks>
    public static void VerifyAndCopyIndexHeader(IndexInput @in, Lucene.Store.DataOutput @out, byte[] expectedID)
    {
        // make sure it's large enough to have a header and footer
        if (@in.Length() < FooterLength() + HeaderLength(""))
        {
            throw new Lucene.Index.CorruptIndexException("compound sub-files must have a valid codec header and footer: file is too small (" + @in.Length() + " bytes)", @in);
        }

        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new Lucene.Index.CorruptIndexException("compound sub-files must have a valid codec header and footer: codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CodecUtil.CODEC_MAGIC, @in);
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
        @out.WriteByte((byte)(suffixLength));
        @out.WriteBytes(suffixBytes, 0, suffixLength);
    }

    /// <summary>
    /// Retrieves the full index header from the provided {@link IndexInput}. This throws {@link
    /// CorruptIndexException} if this file does not appear to be an index file.
    /// </summary>
    public static byte[] ReadIndexHeader(IndexInput @in)
    {
        @in.Seek(0);
        int actualHeader = ReadBEInt(@in);
        if (actualHeader != CODEC_MAGIC)
        {
            throw new Lucene.Index.CorruptIndexException("codec header mismatch: actual header=" + actualHeader + " vs expected header=" + CODEC_MAGIC, @in);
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
    /// Retrieves the full footer from the provided {@link IndexInput}. This throws {@link
    /// CorruptIndexException} if this file does not have a valid footer.
    /// </summary>
    public static byte[] ReadFooter(IndexInput @in)
    {
        if (@in.Length() < FooterLength())
        {
            throw new Lucene.Index.CorruptIndexException("misplaced codec footer (file truncated?): length=" + @in.Length() + " but footerLength==" + FooterLength(), @in);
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
    public static byte[] CheckIndexHeaderID(Lucene.Store.DataInput @in, byte[] expectedID)
    {
        byte[] id = new byte[StringHelper.ID_LENGTH];
        @in.ReadBytes(id, 0, id.Length);
        if (!DummyArrays.Equals(id, expectedID))
        {
            throw new Lucene.Index.CorruptIndexException("file mismatch, expected id=" + StringHelper.IdToString(expectedID) + ", got=" + StringHelper.IdToString(id), @in);
        }

        return id;
    }

    /// <summary>
    /// Expert: just reads and verifies the suffix of an index header
    /// </summary>
    public static string CheckIndexHeaderSuffix(Lucene.Store.DataInput @in, string expectedSuffix)
    {
        int suffixLength = @in.ReadByte() & 0xFF;
        byte[] suffixBytes = new byte[suffixLength];
        @in.ReadBytes(suffixBytes, 0, suffixBytes.Length);
        string suffix = Encoding.UTF8.GetString(suffixBytes);
        if (!suffix.Equals(expectedSuffix))
        {
            throw new Lucene.Index.CorruptIndexException("file mismatch, expected suffix=" + expectedSuffix + ", got=" + suffix, @in);
        }

        return suffix;
    }

    /// <summary>
    /// Writes a codec footer, which records both a checksum algorithm ID and a checksum. This footer
    /// can be parsed and validated with {@link #checkFooter(ChecksumIndexInput) checkFooter()}.
    /// 
    /// <p>CodecFooter --&gt; Magic,AlgorithmID,Checksum
    /// 
    /// <ul>
    ///   <li>Magic --&gt; {@link DataOutput#writeInt Uint32}. This identifies the start of the footer.
    ///       It is always {@value #FOOTER_MAGIC}.
    ///   <li>AlgorithmID --&gt; {@link DataOutput#writeInt Uint32}. This indicates the checksum
    ///       algorithm used. Currently this is always 0, for zlib-crc32.
    ///   <li>Checksum --&gt; {@link DataOutput#writeLong Uint64}. The actual checksum value for all
    ///       previous bytes in the stream, including the bytes from Magic and AlgorithmID.
    /// </ul>
    /// </summary>
    /// <param name = "out">Output stream</param>
    /// <exception cref = "IOException">If there is an I/O error writing to the underlying medium.</exception>
    public static void WriteFooter(Lucene.Store.IndexOutput @out)
    {
        WriteBEInt(@out, FOOTER_MAGIC);
        WriteBEInt(@out, 0);
        WriteCRC(@out);
    }

    /// <summary>
    /// Computes the length of a codec footer.
    /// </summary>
    /// <returns>length of the entire codec footer.</returns>
    /// <remarks>@see#writeFooter(IndexOutput)</remarks>
    public static int FooterLength()
    {
        return 16;
    }

    /// <summary>
    /// Validates the codec footer previously written by {@link #writeFooter}.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref = "IOException">if the footer is invalid, if the checksum does not match, or if {@code in}
    ///     is not properly positioned before the footer at the end of the stream.</exception>
    public static long CheckFooter(Lucene.Store.ChecksumIndexInput @in)
    {
        ValidateFooter(@in);
        long actualChecksum = @in.GetChecksum();
        long expectedChecksum = ReadCRC(@in);
        if (expectedChecksum != actualChecksum)
        {
            throw new Lucene.Index.CorruptIndexException("checksum failed (hardware problem?) : expected=" + LongUtils.ToHexString(expectedChecksum) + " actual=" + LongUtils.ToHexString(actualChecksum), @in);
        }

        return actualChecksum;
    }

    /// <summary>
    /// Validates the codec footer previously written by {@link #writeFooter}, optionally passing an
    /// unexpected exception that has already occurred.
    /// 
    /// <p>When a {@code priorException} is provided, this method will add a suppressed exception
    /// indicating whether the checksum for the stream passes, fails, or cannot be computed, and
    /// rethrow it. Otherwise it behaves the same as {@link #checkFooter(ChecksumIndexInput)}.
    /// 
    /// <p>Example usage:
    /// 
    /// <pre><code class="language-java">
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
    /// </code></pre>
    /// </summary>
    public static void CheckFooter(Lucene.Store.ChecksumIndexInput @in, Exception priorException)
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
                    throw new Lucene.Index.CorruptIndexException("checksum status indeterminate: remaining=" + remaining + "; please run checkindex for more details", @in);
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
                        priorException.AddSuppressed(new Lucene.Index.CorruptIndexException("checksum passed (" + LongUtils.ToHexString(checksum) + "). possibly transient resource issue, or a Lucene or JVM bug", @in));
                    }
                }
            }
            catch (Lucene.Index.CorruptIndexException corruptException)
            {
                corruptException.AddSuppressed(priorException);
                throw;
            }
            catch (Exception t)
            {
                // catch-all for things that shouldn't go wrong (e.g. OOM during readInt) but could...
                priorException.AddSuppressed(new Lucene.Index.CorruptIndexException("checksum status indeterminate: unexpected exception", @in, t));
            }

            throw IOUtils.RethrowAlways(priorException);
        }
    }

    /// <summary>
    /// Returns (but does not validate) the checksum previously written by {@link #checkFooter}.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref = "IOException">if the footer is invalid</exception>
    public static long RetrieveChecksum(IndexInput @in)
    {
        if (@in.Length() < FooterLength())
        {
            throw new Lucene.Index.CorruptIndexException("misplaced codec footer (file truncated?): length=" + @in.Length() + " but footerLength==" + FooterLength(), @in);
        }

        @in.Seek(@in.Length() - FooterLength());
        ValidateFooter(@in);
        return ReadCRC(@in);
    }

    /// <summary>
    /// Returns (but does not validate) the checksum previously written by {@link #checkFooter}.
    /// </summary>
    /// <returns>actual checksum value</returns>
    /// <exception cref = "IOException">if the footer is invalid</exception>
    public static long RetrieveChecksum(IndexInput @in, long expectedLength)
    {
        if (expectedLength < FooterLength())
        {
            throw new ArgumentException("expectedLength cannot be less than the footer length");
        }

        if (@in.Length() < expectedLength)
        {
            throw new Lucene.Index.CorruptIndexException("truncated file: length=" + @in.Length() + " but expectedLength==" + expectedLength, @in);
        }
        else if (@in.Length() > expectedLength)
        {
            throw new Lucene.Index.CorruptIndexException("file too long: length=" + @in.Length() + " but expectedLength==" + expectedLength, @in);
        }

        return RetrieveChecksum(@in);
    }

    private static void ValidateFooter(IndexInput @in)
    {
        long remaining = @in.Length() - @in.GetFilePointer();
        long expected = FooterLength();
        if (remaining < expected)
        {
            throw new Lucene.Index.CorruptIndexException("misplaced codec footer (file truncated?): remaining=" + remaining + ", expected=" + expected + ", fp=" + @in.GetFilePointer(), @in);
        }
        else if (remaining > expected)
        {
            throw new Lucene.Index.CorruptIndexException("misplaced codec footer (file extended?): remaining=" + remaining + ", expected=" + expected + ", fp=" + @in.GetFilePointer(), @in);
        }

        int magic = ReadBEInt(@in);
        if (magic != FOOTER_MAGIC)
        {
            throw new Lucene.Index.CorruptIndexException("codec footer mismatch (file truncated?): actual footer=" + magic + " vs expected footer=" + FOOTER_MAGIC, @in);
        }

        int algorithmID = ReadBEInt(@in);
        if (algorithmID != 0)
        {
            throw new Lucene.Index.CorruptIndexException("codec footer mismatch: unknown algorithmID: " + algorithmID, @in);
        }
    }

    /// <summary>
    /// Number of bytes between consecutive merge abort checks during {@link
    /// #checksumEntireFile(IndexInput, MergePolicy.OneMerge)}. Files smaller than this are checksummed
    /// in one shot without checking for abort.
    /// </summary>
    private static readonly long ABORT_CHECK_INTERVAL = 1024 * 1024;

    /// <summary>
    /// Clones the provided input, reads all bytes from the file, and calls {@link #checkFooter}
    /// 
    /// <p>Note that this method may be slow, as it must process the entire file. If you just need to
    /// extract the checksum value, call {@link #retrieveChecksum}.
    /// </summary>
    public static long ChecksumEntireFile(IndexInput input)
    {
        return ChecksumEntireFile(input, null, long.MaxValue);
    }

    /// <summary>
    /// Like {@link #checksumEntireFile(IndexInput)}, but periodically checks whether the provided
    /// merge has been aborted. This avoids spending a long time checksumming a large file when the
    /// merge has already been cancelled.
    /// </summary>
    /// <param name="input">the index input to checksum</param>
    /// <param name="merge">the merge to check for abort, or {@code null} to behave like {@link
    /// #checksumEntireFile(IndexInput)}</param>
    /// <exception cref = "MergePolicy.MergeAbortedException">if the merge is aborted during checksumming</exception>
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
        Lucene.Store.ChecksumIndexInput @in = new BufferedChecksumIndexInput(clone);
        if (Asserts.Enabled && !(@in.GetFilePointer() == 0))
            throw new InvalidOperationException("@in.GetFilePointer()==0");
        long len = @in.Length();
        if (len < FooterLength())
        {
            throw new Lucene.Index.CorruptIndexException("misplaced codec footer (file truncated?): length=" + len + " but footerLength==" + FooterLength(), input);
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
            throw new Lucene.Index.CorruptIndexException("Illegal CRC-32 checksum: " + value, input);
        }

        return value;
    }

    /// <summary>
    /// Writes CRC32 value as a 64-bit long to the output.
    /// </summary>
    /// <exception cref = "IllegalStateException">if CRC is formatted incorrectly (wrong bits set)</exception>
    /// <exception cref = "IOException">if an i/o error occurs</exception>
    internal static void WriteCRC(Lucene.Store.IndexOutput output)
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
    public static void WriteBEInt(Lucene.Store.DataOutput @out, int i)
    {
        @out.WriteByte((byte)((i >> 24)));
        @out.WriteByte((byte)((i >> 16)));
        @out.WriteByte((byte)((i >> 8)));
        @out.WriteByte((byte)(i));
    }

    /// <summary>
    /// write long value on header / footer with big endian order
    /// </summary>
    public static void WriteBELong(Lucene.Store.DataOutput @out, long l)
    {
        WriteBEInt(@out, (int)((l >> 32)));
        WriteBEInt(@out, (int)(l));
    }

    /// <summary>
    /// read int value from header / footer with big endian order
    /// </summary>
    public static int ReadBEInt(Lucene.Store.DataInput @in)
    {
        return ((@in.ReadByte() & 0xFF) << 24) | ((@in.ReadByte() & 0xFF) << 16) | ((@in.ReadByte() & 0xFF) << 8) | (@in.ReadByte() & 0xFF);
    }

    /// <summary>
    /// read long value from header / footer with big endian order
    /// </summary>
    public static long ReadBELong(Lucene.Store.DataInput @in)
    {
        return (((long)(ReadBEInt(@in))) << 32) | (ReadBEInt(@in) & 0xFFFFFFFFL);
    }
}