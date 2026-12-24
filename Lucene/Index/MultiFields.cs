using System.Collections.Concurrent;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Provides a single <see cref="Fields"/> term index view over an <see cref="IndexReader"/>. This is useful when
/// you're interacting with an <see cref="IndexReader"/> implementation that consists of sequential
/// sub-readers (eg <see cref="DirectoryReader"/> or <see cref="MultiReader"/>) and you must treat it as a <see cref="LeafReader"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: for composite readers, you'll get better performance by gathering the sub readers
/// using <see cref="IndexReader.GetContext()"/> to get the atomic leaves and then operate per-LeafReader,
/// instead of using this class.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class MultiFields : Fields
{
    private readonly Fields[] subs;
    private readonly ReaderSlice[] subSlices;
    private readonly ConcurrentDictionary<string, Terms> terms = new ConcurrentDictionary<string, Terms>();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MultiFields(Fields[] subs, ReaderSlice[] subSlices)
    {
        this.subs = subs;
        this.subSlices = subSlices;
    }

    public override IEnumerator<string> GetEnumerator()
    {
        IPeekableEnumerator<string>[] subIterators = new IPeekableEnumerator<string>[subs.Length];
        for (int i = 0; i < subs.Length; i++)
        {
            subIterators[i] = subs[i].GetEnumerator().AsPeekable();
        }

        return new MergedIterator<string>(subIterators);
    }

    public override Terms Terms(string field)
    {
        Terms? result = terms.GetValueOrDefault(field);
        if (result != null)
            return result;
        // Lazy init: first time this field is requested, we
        // create & add to terms:
        IList<Terms> subs2 = new List<Terms>();
        IList<ReaderSlice> slices2 = new List<ReaderSlice>();
        // Gather all sub-readers that share this field
        for (int i = 0; i < subs.Length; i++)
        {
            Terms terms = subs[i].Terms(field);
            if (terms != null)
            {
                subs2.Add(terms);
                slices2.Add(subSlices[i]);
            }
        }

        if (subs2.Count != 0)
        {
            result = new MultiTerms(subs2.ToArray(), slices2.ToArray());
            terms.Put(field, result);
        }

        return result;
    }

    public override int Size()
    {
        return -1;
    }
}
