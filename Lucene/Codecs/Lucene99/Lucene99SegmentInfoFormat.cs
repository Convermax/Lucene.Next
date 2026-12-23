using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene99;
public class Lucene99SegmentInfoFormat : SegmentInfoFormat
{
    /// <summary>
    /// File extension used to store {@link SegmentInfo}.
    /// </summary>
    public static readonly string SI_EXTENSION = "si";
    internal static readonly string CODEC_NAME = "Lucene90SegmentInfo";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene99SegmentInfoFormat()
    {
    }

    public override Lucene.Index.SegmentInfo Read(Lucene.Store.Directory dir, string segment, byte[] segmentID, Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segment, "", SI_EXTENSION);
        using (Lucene.Store.ChecksumIndexInput input = dir.OpenChecksumInput(fileName))
        {
            Exception priorE = null;
            Lucene.Index.SegmentInfo si = null;
            try
            {
                CodecUtil.CheckIndexHeader(input, CODEC_NAME, VERSION_START, VERSION_CURRENT, segmentID, "");
                si = ParseSegmentInfo(dir, input, segment, segmentID);
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(input, priorE);
            }

            return si;
        }
    }

    private Lucene.Index.SegmentInfo ParseSegmentInfo(Lucene.Store.Directory dir, Lucene.Store.DataInput input, string segment, byte[] segmentID)
    {
        Lucene.Util.Version version = Util.Version.FromBits(input.ReadInt(), input.ReadInt(), input.ReadInt());
        byte hasMinVersion = input.ReadByte();
        Lucene.Util.Version minVersion;
        switch (hasMinVersion)
        {
            case 0:
                minVersion = null;
                break;
            case 1:
                minVersion = Util.Version.FromBits(input.ReadInt(), input.ReadInt(), input.ReadInt());
                break;
            default:
                throw new Lucene.Index.CorruptIndexException("Illegal boolean value " + hasMinVersion, input);
                break;
        }

        int docCount = input.ReadInt();
        if (docCount < 0)
        {
            throw new Lucene.Index.CorruptIndexException("invalid docCount: " + docCount, input);
        }

        bool isCompoundFile = input.ReadByte() == SegmentInfo.YES;
        bool hasBlocks = input.ReadByte() == SegmentInfo.YES;
        IDictionary<string, string> diagnostics = input.ReadMapOfStrings();
        ISet<string> files = input.ReadSetOfStrings();
        IDictionary<string, string> attributes = input.ReadMapOfStrings();
        int numSortFields = input.ReadVInt();
        Sort indexSort;
        if (numSortFields > 0)
        {
            SortField[] sortFields = new SortField[numSortFields];
            for (int i = 0; i < numSortFields; i++)
            {
                string name = input.ReadString();
                sortFields[i] = SortFieldProvider.ForName(name).ReadSortField(input);
            }

            indexSort = new Sort(sortFields);
        }
        else if (numSortFields < 0)
        {
            throw new Lucene.Index.CorruptIndexException("invalid index sort field count: " + numSortFields, input);
        }
        else
        {
            indexSort = null;
        }

        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, version, minVersion, segment, docCount, isCompoundFile, hasBlocks, null, diagnostics, segmentID, attributes, indexSort);
        si.SetFiles(files);
        return si;
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext ioContext)
    {
        string fileName = IndexFileNames.SegmentFileName(si.name, "", SI_EXTENSION);
        using (Lucene.Store.IndexOutput output = dir.CreateOutput(fileName, ioContext))
        {
            // Only add the file once we've successfully created it, else IFD assert can trip:
            si.AddFile(fileName);
            CodecUtil.WriteIndexHeader(output, CODEC_NAME, VERSION_CURRENT, si.GetId(), "");
            WriteSegmentInfo(output, si);
            CodecUtil.WriteFooter(output);
        }
    }

    private void WriteSegmentInfo(Lucene.Store.DataOutput output, Lucene.Index.SegmentInfo si)
    {
        Lucene.Util.Version version = si.GetVersion();
        if (version.major < 7)
        {
            throw new ArgumentException("invalid major version: should be >= 7 but got: " + version.major + " segment=" + si);
        }

        // Write the Lucene version that created this segment, since 3.1
        output.WriteInt(version.major);
        output.WriteInt(version.minor);
        output.WriteInt(version.bugfix);
        // Write the min Lucene version that contributed docs to the segment, since 7.0
        if (si.GetMinVersion() != null)
        {
            output.WriteByte((byte)(1));
            Lucene.Util.Version minVersion = si.GetMinVersion();
            output.WriteInt(minVersion.major);
            output.WriteInt(minVersion.minor);
            output.WriteInt(minVersion.bugfix);
        }
        else
        {
            output.WriteByte((byte)(0));
        }

        if (Asserts.Enabled && !(version.prerelease == 0))
            throw new InvalidOperationException("version.prerelease==0");
        output.WriteInt(si.MaxDoc());
        output.WriteByte((byte)((si.GetUseCompoundFile() ? SegmentInfo.YES : SegmentInfo.NO)));
        output.WriteByte((byte)((si.GetHasBlocks() ? SegmentInfo.YES : SegmentInfo.NO)));
        output.WriteMapOfStrings(si.GetDiagnostics());
        ISet<string> files = si.Files();
        foreach (string file in files)
        {
            if (!IndexFileNames.ParseSegmentName(file).Equals(si.name))
            {
                throw new ArgumentException("invalid files: expected segment=" + si.name + ", got=" + files);
            }
        }

        output.WriteSetOfStrings(files);
        output.WriteMapOfStrings(si.GetAttributes());
        Sort indexSort = si.GetIndexSort();
        int numSortFields = indexSort == null ? 0 : indexSort.GetSort().Length;
        output.WriteVInt(numSortFields);
        for (int i = 0; i < numSortFields; ++i)
        {
            SortField sortField = indexSort.GetSort()[i];
            Lucene.Index.IndexSorter sorter = sortField.GetIndexSorter();
            if (sorter == null)
            {
                throw new ArgumentException("cannot serialize SortField " + sortField);
            }

            output.WriteString(sorter.GetProviderName());
            SortFieldProvider.Write(sortField, output);
        }
    }
}