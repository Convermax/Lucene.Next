using Lucene.Codecs;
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
public sealed class IndexFileNames
{
    /// <summary>
    /// No instance
    /// </summary>
    private IndexFileNames()
    {
    }

    /// <summary>
    /// Name of the index segment file
    /// </summary>
    public static readonly string SEGMENTS = "segments";
    /// <summary>
    /// Name of pending index segment file
    /// </summary>
    public static readonly string PENDING_SEGMENTS = "pending_segments";
    /// <summary>
    /// Computes the full file name from base, extension and generation. If the generation is -1, the
    /// file name is null. If it's 0, the file name is &lt;base&gt;.&lt;ext&gt;. If it's &gt; 0, the
    /// file name is &lt;base&gt;_&lt;gen&gt;.&lt;ext&gt;.<br>
    /// <b>NOTE:</b> .&lt;ext&gt; is added to the name only if <code>ext</code> is not an empty string.
    /// </summary>
    /// <param name = "base">main part of the file name</param>
    /// <param name = "ext">extension of the filename</param>
    /// <param name = "gen">generation</param>
    public static string FileNameFromGeneration(string @base, string ext, long gen)
    {
        if (gen == -1)
        {
            return null;
        }
        else if (gen == 0)
        {
            return SegmentFileName(@base, "", ext);
        }
        else
        {
            if (Asserts.Enabled && !(gen > 0))
                throw new InvalidOperationException("gen>0");
            // The '6' part in the length is: 1 for '.', 1 for '_' and 4 as estimate
            // to the gen length as string (hopefully an upper limit so SB won't
            // expand in the middle.
            StringBuilder res = new StringBuilder(@base.Length + 6 + ext.Length).Append(@base).Append('_').Append(LongUtils.ToString(gen, Character.MaxRadix));
            if (ext.Length > 0)
            {
                res.Append('.').Append(ext);
            }

            return res.ToString();
        }
    }

    /// <summary>
    /// Returns a file name that includes the given segment name, your own custom name and extension.
    /// The format of the filename is: &lt;segmentName&gt;(_&lt;name&gt;)(.&lt;ext&gt;).
    /// 
    /// <p><b>NOTE:</b> .&lt;ext&gt; is added to the result file name only if <code>ext</code> is not
    /// empty.
    /// 
    /// <p><b>NOTE:</b> _&lt;segmentSuffix&gt; is added to the result file name only if it's not the
    /// empty string
    /// 
    /// <p><b>NOTE:</b> all custom files should be named using this method, or otherwise some
    /// structures may fail to handle them properly (such as if they are added to compound files).
    /// </summary>
    public static string SegmentFileName(string segmentName, string segmentSuffix, string ext)
    {
        if (ext.Length > 0 || segmentSuffix.Length > 0)
        {
            if (Asserts.Enabled && !(!ext.StartsWith(".", StringComparison.Ordinal)))
                throw new InvalidOperationException("!ext.StartsWith(\".\")");
            StringBuilder sb = new StringBuilder(segmentName.Length + 2 + segmentSuffix.Length + ext.Length);
            sb.Append(segmentName);
            if (segmentSuffix.Length > 0)
            {
                sb.Append('_').Append(segmentSuffix);
            }

            if (ext.Length > 0)
            {
                sb.Append('.').Append(ext);
            }

            return sb.ToString();
        }
        else
        {
            return segmentName;
        }
    }

    /// <summary>
    /// Returns true if the given filename ends with the given extension. One should provide a
    /// <i>pure</i> extension, without '.'.
    /// </summary>
    public static bool MatchesExtension(string filename, string ext)
    {
        // It doesn't make a difference whether we allocate a StringBuilder ourself
        // or not, since there's only 1 '+' operator.
        return filename.EndsWith("." + ext, StringComparison.Ordinal);
    }

    /// <summary>
    /// locates the boundary of the segment name, or -1
    /// </summary>
    private static int IndexOfSegmentName(string filename)
    {
        // If it is a .del file, there's an '_' after the first character
        int idx = filename.IndexOf('_', 1);
        if (idx == -1)
        {
            // If it's not, strip everything that's before the '.'
            idx = filename.IndexOf('.');
        }

        return idx;
    }

    /// <summary>
    /// Strips the segment name out of the given file name. If you used {@link #segmentFileName} or
    /// {@link #fileNameFromGeneration} to create your files, then this method simply removes whatever
    /// comes before the first '.', or the second '_' (excluding both).
    /// </summary>
    /// <returns>the filename with the segment name removed, or the given filename if it does not
    ///     contain a '.' and '_'.</returns>
    public static string StripSegmentName(string filename)
    {
        int idx = IndexOfSegmentName(filename);
        if (idx != -1)
        {
            filename = filename.Substring(idx);
        }

        return filename;
    }

    /// <summary>
    /// Returns the generation from this file name, or 0 if there is no generation.
    /// </summary>
    public static long ParseGeneration(string filename)
    {
        if (Asserts.Enabled && !(filename.StartsWith("_", StringComparison.Ordinal)))
            throw new InvalidOperationException("filename.StartsWith(\"_\")");
        string[] parts = StripExtension(filename).Substring(1).Split("_");
        // 4 cases:
        // segment.ext
        // segment_gen.ext
        // segment_codec_suffix.ext
        // segment_gen_codec_suffix.ext
        if (parts.Length == 2 || parts.Length == 4)
        {
            return LongUtils.ToInt64(parts[1], Character.MaxRadix);
        }
        else
        {
            return 0;
        }
    }

    /// <summary>
    /// Parses the segment name out of the given file name.
    /// </summary>
    /// <returns>the segment name only, or filename if it does not contain a '.' and '_'.</returns>
    public static string ParseSegmentName(string filename)
    {
        int idx = IndexOfSegmentName(filename);
        if (idx != -1)
        {
            filename = filename.SubstringFromTo(0, idx);
        }

        return filename;
    }

    /// <summary>
    /// Removes the extension (anything after the first '.'), otherwise returns the original filename.
    /// </summary>
    public static string StripExtension(string filename)
    {
        int idx = filename.IndexOf('.');
        if (idx != -1)
        {
            filename = filename.SubstringFromTo(0, idx);
        }

        return filename;
    }

    /// <summary>
    /// Return the extension (anything after the first '.'), or null if there is no '.' in the file
    /// name.
    /// </summary>
    public static string GetExtension(string filename)
    {
        int idx = filename.IndexOf('.');
        if (idx == -1)
        {
            return null;
        }
        else
        {
            return filename.Substring(idx + 1);
        }
    }

    /// <summary>
    /// All files created by codecs much match this pattern (checked in SegmentInfo).
    /// </summary>
    public static readonly Regex CODEC_FILE_PATTERN = new Regex("_[a-z0-9]+(_.*)?\\..*", RegexOptions.Compiled);
}