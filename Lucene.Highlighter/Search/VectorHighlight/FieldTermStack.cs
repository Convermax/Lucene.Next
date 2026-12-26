using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// <c>FieldTermStack</c> is a stack that keeps query terms in the specified field of the
/// document to be highlighted.
/// </summary>
public class FieldTermStack
{
    private readonly string fieldName;
    internal LinkedList<TermInfo> termList = new LinkedList<TermInfo>();

    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="reader">IndexReader of the index</param>
    /// <param name="docId">document id to be highlighted</param>
    /// <param name="fieldName">field of the document to be highlighted</param>
    /// <param name="fieldQuery">FieldQuery object</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public FieldTermStack(IndexReader reader, int docId, string fieldName, FieldQuery fieldQuery)
    {
        this.fieldName = fieldName;

        HashSet<string> termSet = fieldQuery.GetTermSet(fieldName);
        // just return to make null snippet if un-matched fieldName specified when fieldMatch == true
        if (termSet == null)
            return;
        Fields vectors = reader.GetTermVectors().Get(docId);
        if (vectors == null)
        {
            // null snippet
            return;
        }

        Terms vector = vectors.GetTerms(fieldName);
        if (vector == null || vector.HasPositions == false)
        {
            // null snippet
            return;
        }

        CharsRefBuilder spare = new CharsRefBuilder();
        TermsEnum termsEnum = vector.GetIterator();
        PostingsEnum dpEnum = null;
        BytesRef text;

        int numDocs = reader.MaxDoc;

        while ((text = termsEnum.Next()) != null)
        {
            spare.CopyUTF8Bytes(text);
            string term = spare.ToString();
            if (!termSet.Contains(term))
            {
                continue;
            }

            dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.Positions);
            dpEnum.NextDoc();

            // For weight look here:
            // http://lucene.apache.org/core/3_6_0/api/core/org/apache/lucene/search/DefaultSimilarity.html
            float weight = (float)(Math.Log(numDocs / (double)(reader.GetDocFreq(new Term(fieldName, text)) + 1)) + 1.0);
            int freq = dpEnum.Freq;

            for (int i = 0; i < freq; i++)
            {
                int pos = dpEnum.NextPosition();
                if (dpEnum.StartOffset < 0)
                {
                    return; // no offsets, null snippet
                }

                termList.Add(new TermInfo(term, dpEnum.StartOffset, dpEnum.EndOffset, pos, weight));
            }
        }

        // sort by position
        List<TermInfo> sorted = new List<TermInfo>(termList);
        Collections.Sort(sorted);
        termList.Clear();
        foreach (TermInfo ti in sorted)
        {
            termList.AddLast(ti);
        }

        // now look for dups at the same position, linking them together
        int currentPos = -1;
        TermInfo previous = null;
        TermInfo first = null;
        LinkedListNode<TermInfo> node = termList.First;
        while (node != null)
        {
            LinkedListNode<TermInfo> nextNode = node.Next;
            TermInfo current = node.Value;
            if (current.Position == currentPos)
            {
                if (Asserts.Enabled && !(previous != null))
                    throw new InvalidOperationException("previous!=null");
                previous.Next = current;
                previous = current;
                termList.Remove(node);
            }
            else
            {
                if (previous != null)
                {
                    previous.Next = first;
                }

                previous = first = current;
                currentPos = current.Position;
            }

            node = nextNode;
        }

        if (previous != null)
        {
            previous.Next = first;
        }
    }

    /// <returns>field name</returns>
    public virtual string FieldName => fieldName;

    /// <returns>the top TermInfo object of the stack</returns>
    public virtual TermInfo Pop()
    {
        if (termList.First == null)
        {
            return null;
        }

        TermInfo first = termList.First.Value;
        termList.RemoveFirst();
        return first;
    }

    /// <param name="termInfo">the TermInfo object to be put on the top of the stack</param>
    public virtual void Push(TermInfo termInfo)
    {
        termList.AddFirst(termInfo);
    }

    /// <summary>
    /// to know whether the stack is empty
    /// </summary>
    /// <returns>true if the stack is empty, false if not</returns>
    public virtual bool IsEmpty => termList == null || termList.Count == 0;

    /// <summary>
    /// Single term with its position/offsets in the document and IDF weight. It is Comparable but
    /// considers only position.
    /// </summary>
    public class TermInfo : IComparable<TermInfo>
    {
        private readonly string text;
        private readonly int startOffset;
        private readonly int endOffset;
        private readonly int position;

        // IDF-weight of this term
        private readonly float weight;

        // pointer to other TermInfo's at the same position.
        // this is a circular list, so with no syns, just points to itself
        private TermInfo next;

        internal TermInfo(string text, int startOffset, int endOffset, int position, float weight)
        {
            this.text = text;
            this.startOffset = startOffset;
            this.endOffset = endOffset;
            this.position = position;
            this.weight = weight;
            this.next = this;
        }

        /// <summary>
        /// Returns the next TermInfo at this same position. This is a circular list!
        /// </summary>
        public virtual TermInfo Next
        {
            get => next;
            internal set => this.next = value;
        }

        public virtual string Text => text;

        public virtual int StartOffset => startOffset;

        public virtual int EndOffset => endOffset;

        public virtual int Position => position;

        public virtual float Weight => weight;

        public override string ToString()
        {
            return text + '(' + startOffset + ',' + endOffset + ',' + position + ')';
        }

        public virtual int CompareTo(TermInfo o)
        {
            return (this.position - o.position);
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = 1;
            result = prime * result + position;
            return result;
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
            {
                return true;
            }

            if (obj == null)
            {
                return false;
            }

            if (GetType() != obj.GetType())
            {
                return false;
            }

            TermInfo other = (TermInfo)obj;
            return position == other.position;
        }
    }
}
