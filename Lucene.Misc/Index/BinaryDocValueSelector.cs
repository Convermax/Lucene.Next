using Lucene.Index;
using Lucene.Util;

namespace Lucene.Misc.Index;

/// <summary>
/// Use this selector to rearrange an index where documents can be uniquely identified based on
/// <see cref="BinaryDocValues"/>
/// </summary>
public class BinaryDocValueSelector : IndexRearranger.IDocumentSelector/*, Serializable*/
{
    private readonly string field;
    private readonly HashSet<BytesRef> keySet;
    public BinaryDocValueSelector(string field, HashSet<BytesRef> keySet)
    {
        this.field = field;
        this.keySet = keySet;
    }

    public virtual BitSet GetFilteredDocs(CodecReader reader)
    {
        BinaryDocValues binaryDocValues = reader.GetBinaryDocValues(field);
        FixedBitSet bits = new FixedBitSet(reader.MaxDoc());
        for (int docid = 0; docid < reader.MaxDoc(); docid++)
        {
            if (binaryDocValues.AdvanceExact(docid) && keySet.Contains(binaryDocValues.BinaryValue()))
            {
                bits.Set(docid);
            }
        }

        return bits;
    }

    /// <summary>
    /// Create a selector for the deletes in an index, which can then be applied to a rearranged index
    /// </summary>
    /// <param name="field">tells which <see cref="BinaryDocValues"/> are the unique key</param>
    /// <param name="directory">where the original index is present</param>
    /// <returns>a deletes selector to be passed to <see cref="IndexRearranger"/></returns>
    public static IndexRearranger.IDocumentSelector CreateDeleteSelectorFromIndex(string field, Directory directory)
    {
        HashSet<BytesRef> keySet = new HashSet<BytesRef>();
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            foreach (LeafReaderContext context in reader.Leaves())
            {
                IBits liveDocs = context.Reader().GetLiveDocs();
                if (liveDocs == null)
                {
                    continue;
                }

                BinaryDocValues binaryDocValues = context.Reader().GetBinaryDocValues(field);
                for (int docid = 0; docid < context.Reader().MaxDoc(); docid++)
                {
                    if (liveDocs[docid] == true)
                    {
                        continue;
                    }

                    if (binaryDocValues.AdvanceExact(docid))
                    {
                        keySet.Add(BytesRef.DeepCopyOf(binaryDocValues.BinaryValue()));
                    }
                    else
                    {
                        throw new InvalidOperationException("Document " + docid + " doesn't have key " + field);
                    }
                }
            }
        }

        return new BinaryDocValueSelector(field, keySet);
    }

    /// <summary>
    /// Create a list of selectors that will reproduce the index geometry when used with <see cref="IndexRearranger"/>
    /// </summary>
    /// <param name="field">tells which <see cref="BinaryDocValues"/> are the unique key</param>
    /// <param name="directory">where the original index is present</param>
    /// <returns>a list of selectors to be passed to <see cref="IndexRearranger"/></returns>
    public static IList<IndexRearranger.IDocumentSelector> CreateLiveSelectorsFromIndex(string field, Directory directory)
    {
        IList<IndexRearranger.IDocumentSelector> selectors = new List<IndexRearranger.IDocumentSelector>();
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            foreach (LeafReaderContext context in reader.Leaves())
            {
                HashSet<BytesRef> keySet = new HashSet<BytesRef>();
                BinaryDocValues binaryDocValues = context.Reader().GetBinaryDocValues(field);
                for (int docid = 0; docid < context.Reader().MaxDoc(); docid++)
                {
                    if (binaryDocValues.AdvanceExact(docid))
                    {
                        keySet.Add(BytesRef.DeepCopyOf(binaryDocValues.BinaryValue()));
                    }
                    else
                    {
                        throw new InvalidOperationException("Document " + docid + " doesn't have key " + field);
                    }
                }

                selectors.Add(new BinaryDocValueSelector(field, keySet));
            }
        }

        return selectors;
    }
}
