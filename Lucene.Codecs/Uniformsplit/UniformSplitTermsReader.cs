using static Lucene.Codecs.Uniformsplit.UniformSplitPostingsFormat;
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

namespace Lucene.Codecs.Uniformsplit;
public class UniformSplitTermsReader : FieldsProducer
{
    protected readonly PostingsReaderBase postingsReader;
    protected readonly int version;
    protected readonly IndexInput blockInput;
    protected readonly IndexInput dictionaryInput;
    protected readonly Dictionary<string, UniformSplitTerms> fieldToTermsMap;
    // Keeps the order of the field names; much more efficient than having a TreeMap for the
    // fieldToTermsMap.
    protected readonly ICollection<string> sortedFieldNames;
    /// <summary>
    /// </summary>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none. It can be used for
    ///     decompression or decryption.</param>
    /// <param name = "dictionaryOnHeap">Whether to force loading the terms dictionary on-heap. By default it is
    ///     kept off-heap without impact on performance. If block encoding/decoding is used, then the
    ///     dictionary is always loaded on-heap whatever this parameter value is.</param>
    public UniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(postingsReader, state, blockDecoder, dictionaryOnHeap, FieldMetadata.Serializer.INSTANCE, NAME, VERSION_START, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#UniformSplitTermsReader(PostingsReaderBase, SegmentReadState, BlockDecoder, boolean)</remarks>
    protected UniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, FieldMetadata.Serializer fieldMetadataReader, string codecName, int versionStart, int versionCurrent, string termsBlocksExtension, string dictionaryExtension)
    {
        IndexInput dictionaryInput = null;
        IndexInput blockInput = null;
        try
        {
            this.postingsReader = postingsReader;
            string segmentName = state.segmentInfo.name;
            string termsName = IndexFileNames.SegmentFileName(segmentName, state.segmentSuffix, termsBlocksExtension);
            blockInput = state.directory.OpenInput(termsName, state.context);
            version = CodecUtil.CheckIndexHeader(blockInput, codecName, versionStart, versionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(segmentName, state.segmentSuffix, dictionaryExtension);
            dictionaryInput = state.directory.OpenInput(indexName, state.context);
            CodecUtil.CheckIndexHeader(dictionaryInput, codecName, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.ChecksumEntireFile(dictionaryInput);
            postingsReader.Init(blockInput, state);
            CodecUtil.RetrieveChecksum(blockInput);
            SeekFieldsMetadata(blockInput);
            ICollection<FieldMetadata> fieldMetadataCollection = ReadFieldsMetadata(blockInput, blockDecoder, state.fieldInfos, fieldMetadataReader, state.segmentInfo.MaxDoc());
            fieldToTermsMap = new Dictionary<string, UniformSplitTerms>();
            this.blockInput = blockInput;
            this.dictionaryInput = dictionaryInput;
            FillFieldMap(postingsReader, state, blockDecoder, dictionaryOnHeap, dictionaryInput, blockInput, fieldMetadataCollection, state.fieldInfos);
            List<string> fieldNames = new List<string>(fieldToTermsMap.KeySet());
            Collections.Sort(fieldNames);
            sortedFieldNames = Collections.UnmodifiableList(fieldNames);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, blockInput, dictionaryInput);
            throw;
        }
    }

    protected virtual void FillFieldMap(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, IndexInput dictionaryInput, IndexInput blockInput, ICollection<FieldMetadata> fieldMetadataCollection, FieldInfos fieldInfos)
    {
        foreach (FieldMetadata fieldMetadata in fieldMetadataCollection)
        {
            IndexDictionary.BrowserSupplier dictionaryBrowserSupplier = CreateDictionaryBrowserSupplier(state, dictionaryInput, fieldMetadata, blockDecoder, dictionaryOnHeap);
            fieldToTermsMap.Put(fieldMetadata.GetFieldInfo().name, new UniformSplitTerms(blockInput, fieldMetadata, postingsReader, blockDecoder, dictionaryBrowserSupplier));
        }
    }

    protected virtual IndexDictionary.BrowserSupplier CreateDictionaryBrowserSupplier(SegmentReadState state, IndexInput dictionaryInput, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, bool dictionaryOnHeap)
    {
        return new FSTDictionary.BrowserSupplier(dictionaryInput, fieldMetadata.GetDictionaryStartFP(), blockDecoder, dictionaryOnHeap).Get;
    }

    /// <summary>
    /// </summary>
    /// <param name = "indexInput">{@link IndexInput} must be positioned to the fields metadata details by
    ///     calling {@link #seekFieldsMetadata(IndexInput)} before this call.</param>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none.</param>
    protected virtual ICollection<FieldMetadata> ReadFieldsMetadata(IndexInput indexInput, BlockDecoder blockDecoder, FieldInfos fieldInfos, FieldMetadata.Serializer fieldMetadataReader, int maxNumDocs)
    {
        int numFields = indexInput.ReadVInt();
        if (numFields < 0)
        {
            throw new Lucene.Index.CorruptIndexException("Illegal number of fields= " + numFields, indexInput);
        }

        return (blockDecoder != null && version >= VERSION_ENCODABLE_FIELDS_METADATA) ? ReadEncodedFieldsMetadata(numFields, indexInput, blockDecoder, fieldInfos, fieldMetadataReader, maxNumDocs) : ReadUnencodedFieldsMetadata(numFields, indexInput, fieldInfos, fieldMetadataReader, maxNumDocs);
    }

    protected virtual ICollection<FieldMetadata> ReadEncodedFieldsMetadata(int numFields, Lucene.Store.DataInput metadataInput, BlockDecoder blockDecoder, FieldInfos fieldInfos, FieldMetadata.Serializer fieldMetadataReader, int maxNumDocs)
    {
        long encodedLength = metadataInput.ReadVLong();
        if (encodedLength < 0)
        {
            throw new Lucene.Index.CorruptIndexException("Illegal encoded length: " + encodedLength, metadataInput);
        }

        BytesRef decodedBytes = blockDecoder(metadataInput, encodedLength);
        Lucene.Store.DataInput decodedMetadataInput = new ByteArrayDataInput(decodedBytes.bytes, 0, decodedBytes.length);
        return ReadUnencodedFieldsMetadata(numFields, decodedMetadataInput, fieldInfos, fieldMetadataReader, maxNumDocs);
    }

    protected virtual ICollection<FieldMetadata> ReadUnencodedFieldsMetadata(int numFields, Lucene.Store.DataInput metadataInput, FieldInfos fieldInfos, FieldMetadata.Serializer fieldMetadataReader, int maxNumDocs)
    {
        ICollection<FieldMetadata> fieldMetadataCollection = new List<FieldMetadata>(numFields);
        for (int i = 0; i < numFields; i++)
        {
            fieldMetadataCollection.Add(fieldMetadataReader.Read(metadataInput, fieldInfos, maxNumDocs));
        }

        return fieldMetadataCollection;
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(blockInput, dictionaryInput, postingsReader);
        }
        finally
        {
            // Clear so refs to terms index is GCable even if app hangs onto us.
            fieldToTermsMap.Clear();
        }
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        // term dictionary
        CodecUtil.ChecksumEntireFile(blockInput, merge);
        // postings
        postingsReader.CheckIntegrity(merge);
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return sortedFieldNames.GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        return fieldToTermsMap.GetValueOrDefault(field);
    }

    public override int Size()
    {
        return fieldToTermsMap.Count;
    }

    /// <summary>
    /// Positions the given {@link IndexInput} at the beginning of the fields metadata.
    /// </summary>
    protected virtual void SeekFieldsMetadata(IndexInput indexInput)
    {
        indexInput.Seek(indexInput.Length() - CodecUtil.FooterLength() - 8);
        indexInput.Seek(indexInput.ReadLong());
    }
}