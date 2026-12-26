using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Search.Suggest.Documents.CompletionPostingsFormat;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Completion index (.cmp) is opened and read at instantiation to read in <see cref="SuggestField"/>
/// numbers and their FST offsets in the Completion dictionary (.lkp).
/// </para>
/// <para>
/// Completion dictionary (.lkp) is opened at instantiation and a field's FST is loaded into
/// memory the first time it is requested via <see cref="GetTerms(string)"/>.
/// </para>
/// <para>
/// NOTE: Only the footer is validated for Completion dictionary (.lkp) and not the checksum due
/// to random access pattern and checksum validation being too costly at instantiation
/// </para>
/// </summary>
internal sealed class CompletionFieldsProducer : FieldsProducer, IAccountable
{
    private FieldsProducer delegateFieldsProducer;
    private readonly Dictionary<string, CompletionsTermsReader> readers;
    private IndexInput dictIn;

    // copy ctr for merge instance
    private CompletionFieldsProducer(FieldsProducer delegateFieldsProducer, Dictionary<string, CompletionsTermsReader> readers)
    {
        this.delegateFieldsProducer = delegateFieldsProducer;
        this.readers = readers;
    }

    internal CompletionFieldsProducer(string codecName, SegmentReadState state)
    {
        string indexFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, IndexExtension);
        delegateFieldsProducer = null;

        try
        {
            using (ChecksumIndexInput index = state.Directory.OpenChecksumInput(indexFile))
            {
                // open up dict file containing all fsts
                string dictFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, DictExtension);
                dictIn = state.Directory.OpenInput(dictFile, state.Context.WithHints(FileTypeHint.Data, PreloadHint.Instance));
                CodecUtil.CheckIndexHeader(dictIn, codecName, CompletionCodecVersion, CompletionVersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                // just validate the footer for the dictIn
                CodecUtil.RetrieveChecksum(dictIn);

                // open up index file (fieldNumber, offset)
                CodecUtil.CheckIndexHeader(index, codecName, CompletionCodecVersion, CompletionVersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
                // load delegate PF
                PostingsFormat delegatePostingsFormat = PostingsFormat.ForName(index.ReadString());
                delegateFieldsProducer = delegatePostingsFormat.GetFieldsProducer(state);

                // read suggest field numbers and their offsets in the terms file from index
                int numFields = index.ReadVInt();
                readers = new Dictionary<string, CompletionsTermsReader>(numFields);
                for (int i = 0; i < numFields; i++)
                {
                    int fieldNumber = index.ReadVInt();
                    long offset = index.ReadVLong();
                    long minWeight = index.ReadVLong();
                    long maxWeight = index.ReadVLong();
                    byte type = index.ReadByte();
                    FieldInfo fieldInfo = state.FieldInfos.GetFieldInfo(fieldNumber);
                    // we don't load the FST yet
                    readers.Put(fieldInfo.Name, new CompletionsTermsReader(dictIn, offset, minWeight, maxWeight, type));
                }

                CodecUtil.CheckFooter(index);
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, delegateFieldsProducer, dictIn);
            throw;
        }
    }

    public override void Dispose()
    {
        IOUtils.Dispose(delegateFieldsProducer, dictIn);
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        delegateFieldsProducer.CheckIntegrity(merge);
        // TODO: checkIntegrity should checksum the dictionary and index
    }

    public override FieldsProducer GetMergeInstance()
    {
        return new CompletionFieldsProducer(delegateFieldsProducer, readers);
    }

    public long RamBytesUsed
    {
        get
        {
            long ramBytesUsed = 0;
            foreach (CompletionsTermsReader reader in readers.Values())
            {
                ramBytesUsed += reader.RamBytesUsed;
            }

            return ramBytesUsed;
        }
    }

    public ICollection<IAccountable> GetChildResources()
    {
        IList<IAccountable> accountableList = new List<IAccountable>();
        foreach (KeyValuePair<string, CompletionsTermsReader> readerEntry in readers.GetEntrySet())
        {
            accountableList.Add(Accountables.NamedAccountable(readerEntry.Key, readerEntry.Value));
        }

        return Collections.UnmodifiableCollection(accountableList);
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return readers.Keys.GetEnumerator();
    }

    public override Terms GetTerms(string field)
    {
        Terms terms = delegateFieldsProducer.GetTerms(field);
        if (terms == null)
        {
            return null;
        }

        return new CompletionTerms(terms, readers.GetValueOrDefault(field));
    }

    public override int Count => readers.Count;
}
