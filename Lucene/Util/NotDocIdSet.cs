using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// This <see cref="DocIdSet"/> encodes the negation of another <see cref="DocIdSet"/>. It is cacheable and
/// supports random-access if the underlying set is cacheable and supports random-access.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class NotDocIdSet : DocIdSet
{
    private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(NotDocIdSet));
    private readonly int maxDoc;
    private readonly DocIdSet @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public NotDocIdSet(int maxDoc, DocIdSet @in)
    {
        this.maxDoc = maxDoc;
        this.@in = @in;
    }

    public override long RamBytesUsed => BaseRamBytesUsed + @in.RamBytesUsed;

    public override DocIdSetIterator GetIterator()
    {
        DocIdSetIterator inIterator = @in.GetIterator();
        return new AnonymousAbstractDocIdSetIterator(this, inIterator);
    }

    private sealed class AnonymousAbstractDocIdSetIterator : AbstractDocIdSetIterator
    {
        internal int nextSkippedDoc = -1;
        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            doc = target;
            if (doc > nextSkippedDoc)
            {
                nextSkippedDoc = inIterator.Advance(doc);
            }

            while (true)
            {
                if (doc >= this.pclass.maxDoc)
                {
                    return doc = NoMoreDocs;
                }

                if (Asserts.Enabled && !(doc <= nextSkippedDoc))
                    throw new InvalidOperationException("doc<=nextSkippedDoc");
                if (doc != nextSkippedDoc)
                {
                    return doc;
                }

                doc += 1;
                nextSkippedDoc = inIterator.NextDoc();
            }
        }

        public override int DocIDRunEnd
        {
            get
            {
                if (Asserts.Enabled && !(doc != NoMoreDocs))
                    throw new InvalidOperationException("doc!=NO_MORE_DOCS");
                if (Asserts.Enabled && !(nextSkippedDoc > doc))
                    throw new InvalidOperationException("nextSkippedDoc>doc");
                return Math.Min(nextSkippedDoc, this.pclass.maxDoc);
            }
        }

        public override long Cost
        {
            get
            {
                // even if there are few docs in this set, iterating over all documents
                // costs O(maxDoc) in all cases
                return this.pclass.maxDoc;
            }
        }

        private readonly NotDocIdSet pclass;
        private readonly DocIdSetIterator inIterator;
        public AnonymousAbstractDocIdSetIterator(NotDocIdSet pclass, DocIdSetIterator inIterator)
        {
            this.pclass = pclass;
            this.inIterator = inIterator;
        }
    }
}
