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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
public class SimpleTextSegmentInfoFormat : SegmentInfoFormat
{
    internal static readonly BytesRef SI_VERSION = new BytesRef("    version ");
    internal static readonly BytesRef SI_MIN_VERSION = new BytesRef("    min version ");
    internal static readonly BytesRef SI_DOCCOUNT = new BytesRef("    number of documents ");
    internal static readonly BytesRef SI_USECOMPOUND = new BytesRef("    uses compound file ");
    internal static readonly BytesRef SI_HAS_BLOCKS = new BytesRef("    has blocks ");
    internal static readonly BytesRef SI_NUM_DIAG = new BytesRef("    diagnostics ");
    internal static readonly BytesRef SI_DIAG_KEY = new BytesRef("      key ");
    internal static readonly BytesRef SI_DIAG_VALUE = new BytesRef("      value ");
    internal static readonly BytesRef SI_NUM_ATT = new BytesRef("    attributes ");
    internal static readonly BytesRef SI_ATT_KEY = new BytesRef("      key ");
    internal static readonly BytesRef SI_ATT_VALUE = new BytesRef("      value ");
    internal static readonly BytesRef SI_NUM_FILES = new BytesRef("    files ");
    internal static readonly BytesRef SI_FILE = new BytesRef("      file ");
    internal static readonly BytesRef SI_ID = new BytesRef("    id ");
    internal static readonly BytesRef SI_SORT = new BytesRef("    sort ");
    internal static readonly BytesRef SI_SORT_TYPE = new BytesRef("      type ");
    internal static readonly BytesRef SI_SORT_NAME = new BytesRef("      name ");
    internal static readonly BytesRef SI_SORT_BYTES = new BytesRef("      bytes ");
    public static readonly string SI_EXTENSION = "si";
    public override Lucene.Index.SegmentInfo Read(Lucene.Store.Directory directory, string segmentName, byte[] segmentID, Lucene.Store.IOContext context)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        string segFileName = IndexFileNames.SegmentFileName(segmentName, "", SimpleTextSegmentInfoFormat.SI_EXTENSION);
        using (Lucene.Store.ChecksumIndexInput input = directory.OpenChecksumInput(segFileName))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_VERSION)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_VERSION)");
            Lucene.Util.Version version;
            try
            {
                version = Util.Version.Parse(ReadString(SI_VERSION.length, scratch));
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("unable to parse version string: " + pe.GetMessage(), input, pe);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_MIN_VERSION)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_MIN_VERSION)");
            Lucene.Util.Version minVersion;
            try
            {
                string versionString = ReadString(SI_MIN_VERSION.length, scratch);
                if (versionString.Equals("null"))
                {
                    minVersion = null;
                }
                else
                {
                    minVersion = Util.Version.Parse(versionString);
                }
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("unable to parse version string: " + pe.GetMessage(), input, pe);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_DOCCOUNT)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DOCCOUNT)");
            int docCount = int.Parse(ReadString(SI_DOCCOUNT.length, scratch), CultureInfo.InvariantCulture);
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_USECOMPOUND)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_USECOMPOUND)");
            bool isCompoundFile = bool.Parse(ReadString(SI_USECOMPOUND.length, scratch));
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_HAS_BLOCKS)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_HAS_BLOCKS)");
            bool hasBlocks = bool.Parse(ReadString(SI_HAS_BLOCKS.length, scratch));
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_NUM_DIAG)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_DIAG)");
            int numDiag = int.Parse(ReadString(SI_NUM_DIAG.length, scratch), CultureInfo.InvariantCulture);
            Dictionary<string, string> diagnostics = new Dictionary<string, string>(numDiag);
            for (int i = 0; i < numDiag; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_DIAG_KEY)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DIAG_KEY)");
                string key = ReadString(SI_DIAG_KEY.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_DIAG_VALUE)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DIAG_VALUE)");
                string value = ReadString(SI_DIAG_VALUE.length, scratch);
                diagnostics.Put(key, value);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_NUM_ATT)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_ATT)");
            int numAtt = int.Parse(ReadString(SI_NUM_ATT.length, scratch), CultureInfo.InvariantCulture);
            Dictionary<string, string> attributes = new Dictionary<string, string>(numAtt);
            for (int i = 0; i < numAtt; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_ATT_KEY)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ATT_KEY)");
                string key = ReadString(SI_ATT_KEY.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_ATT_VALUE)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ATT_VALUE)");
                string value = ReadString(SI_ATT_VALUE.length, scratch);
                attributes.Put(key, value);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_NUM_FILES)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_FILES)");
            int numFiles = int.Parse(ReadString(SI_NUM_FILES.length, scratch), CultureInfo.InvariantCulture);
            HashSet<string> files = new HashSet<string>(numFiles);
            for (int i = 0; i < numFiles; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_FILE)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_FILE)");
                string fileName = ReadString(SI_FILE.length, scratch);
                files.Add(fileName);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_ID)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ID)");
            byte[] id = SimpleTextUtil.FromBytesRefString(ReadString(SI_ID.length, scratch)).bytes;
            if (!DummyArrays.Equals(segmentID, id))
            {
                throw new Lucene.Index.CorruptIndexException("file mismatch, expected: " + StringHelper.IdToString(segmentID) + ", got: " + StringHelper.IdToString(id), input);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_SORT)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT)");
            int numSortFields = int.Parse(ReadString(SI_SORT.length, scratch), CultureInfo.InvariantCulture);
            SortField[] sortField = new SortField[numSortFields];
            for (int i = 0; i < numSortFields; ++i)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_SORT_NAME)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_NAME)");
                string provider = ReadString(SI_SORT_NAME.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_SORT_TYPE)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_TYPE)");
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SI_SORT_BYTES)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_BYTES)");
                BytesRef serializedSort = SimpleTextUtil.FromBytesRefString(ReadString(SI_SORT_BYTES.length, scratch));
                ByteArrayDataInput bytes = new ByteArrayDataInput(serializedSort.bytes, serializedSort.offset, serializedSort.length);
                sortField[i] = SortFieldProvider.ForName(provider).ReadSortField(bytes);
                if (Asserts.Enabled && !(bytes.Eof()))
                    throw new InvalidOperationException("bytes.Eof()");
            }

            Sort indexSort;
            if (sortField.Length == 0)
            {
                indexSort = null;
            }
            else
            {
                indexSort = new Sort(sortField);
            }

            SimpleTextUtil.CheckFooter(input);
            Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(directory, version, minVersion, segmentName, docCount, isCompoundFile, hasBlocks, null, diagnostics, id, attributes, indexSort);
            info.SetFiles(files);
            return info;
        }
    }

    private string ReadString(int offset, BytesRefBuilder scratch)
    {
        return Encoding.UTF8.GetString (scratch.Bytes(), offset, scratch.Length() - offset);
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext ioContext)
    {
        string segFileName = IndexFileNames.SegmentFileName(si.name, "", SimpleTextSegmentInfoFormat.SI_EXTENSION);
        using (Lucene.Store.IndexOutput output = dir.CreateOutput(segFileName, ioContext))
        {
            // Only add the file once we've successfully created it, else IFD assert can trip:
            si.AddFile(segFileName);
            BytesRefBuilder scratch = new BytesRefBuilder();
            SimpleTextUtil.Write(output, SI_VERSION);
            SimpleTextUtil.Write(output, si.GetVersion().ToString(), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SI_MIN_VERSION);
            if (si.GetMinVersion() == null)
            {
                SimpleTextUtil.Write(output, "null", scratch);
            }
            else
            {
                SimpleTextUtil.Write(output, si.GetMinVersion().ToString(), scratch);
            }

            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SI_DOCCOUNT);
            SimpleTextUtil.Write(output, Convert.ToString(si.MaxDoc(), CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SI_USECOMPOUND);
            SimpleTextUtil.Write(output, Convert.ToString(si.GetUseCompoundFile()), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SI_HAS_BLOCKS);
            SimpleTextUtil.Write(output, Convert.ToString(si.GetHasBlocks()), scratch);
            SimpleTextUtil.WriteNewline(output);
            IDictionary<string, string> diagnostics = si.GetDiagnostics();
            int numDiagnostics = diagnostics == null ? 0 : diagnostics.Count;
            SimpleTextUtil.Write(output, SI_NUM_DIAG);
            SimpleTextUtil.Write(output, Convert.ToString(numDiagnostics, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            if (numDiagnostics > 0)
            {
                foreach (KeyValuePair<string, string> diagEntry in diagnostics.EntrySet())
                {
                    SimpleTextUtil.Write(output, SI_DIAG_KEY);
                    SimpleTextUtil.Write(output, diagEntry.GetKey(), scratch);
                    SimpleTextUtil.WriteNewline(output);
                    SimpleTextUtil.Write(output, SI_DIAG_VALUE);
                    SimpleTextUtil.Write(output, diagEntry.GetValue(), scratch);
                    SimpleTextUtil.WriteNewline(output);
                }
            }

            IDictionary<string, string> attributes = si.GetAttributes();
            SimpleTextUtil.Write(output, SI_NUM_ATT);
            SimpleTextUtil.Write(output, Convert.ToString(attributes.Count, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            foreach (KeyValuePair<string, string> attEntry in attributes.EntrySet())
            {
                SimpleTextUtil.Write(output, SI_ATT_KEY);
                SimpleTextUtil.Write(output, attEntry.GetKey(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SI_ATT_VALUE);
                SimpleTextUtil.Write(output, attEntry.GetValue(), scratch);
                SimpleTextUtil.WriteNewline(output);
            }

            ISet<string> files = si.Files();
            int numFiles = files == null ? 0 : files.Count;
            SimpleTextUtil.Write(output, SI_NUM_FILES);
            SimpleTextUtil.Write(output, Convert.ToString(numFiles, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            if (numFiles > 0)
            {
                foreach (string fileName in files)
                {
                    SimpleTextUtil.Write(output, SI_FILE);
                    SimpleTextUtil.Write(output, fileName, scratch);
                    SimpleTextUtil.WriteNewline(output);
                }
            }

            SimpleTextUtil.Write(output, SI_ID);
            SimpleTextUtil.Write(output, new BytesRef(si.GetId()).ToString(), scratch);
            SimpleTextUtil.WriteNewline(output);
            Sort indexSort = si.GetIndexSort();
            SimpleTextUtil.Write(output, SI_SORT);
            int numSortFields = indexSort == null ? 0 : indexSort.GetSort().Length;
            SimpleTextUtil.Write(output, Convert.ToString(numSortFields, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            for (int i = 0; i < numSortFields; ++i)
            {
                SortField sortField = indexSort.GetSort()[i];
                Lucene.Index.IndexSorter sorter = sortField.GetIndexSorter();
                if (sorter == null)
                {
                    throw new InvalidOperationException("Cannot serialize sort " + sortField);
                }

                SimpleTextUtil.Write(output, SI_SORT_NAME);
                SimpleTextUtil.Write(output, sorter.GetProviderName(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SI_SORT_TYPE);
                SimpleTextUtil.Write(output, sortField.ToString(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SI_SORT_BYTES);
                BytesRefOutput b = new BytesRefOutput();
                SortFieldProvider.Write(sortField, b);
                SimpleTextUtil.Write(output, b.bytes.Get().ToString(), scratch);
                SimpleTextUtil.WriteNewline(output);
            }

            SimpleTextUtil.WriteChecksum(output, scratch);
        }
    }

    internal class BytesRefOutput : Lucene.Store.DataOutput
    {
        internal readonly BytesRefBuilder bytes = new BytesRefBuilder();
        public override void WriteByte(byte b)
        {
            bytes.Append(b);
        }

        public override void WriteBytes(byte[] b, int offset, int length)
        {
            bytes.Append(b, offset, length);
        }
    }
}