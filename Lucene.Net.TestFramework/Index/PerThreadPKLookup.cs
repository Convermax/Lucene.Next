using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Index;
public class PerThreadPKLookup
{
    protected readonly Org.Apache.Lucene.Index.TermsEnum[] termsEnums;
    protected readonly PostingsEnum[] postingsEnums;
    protected readonly Bits[] liveDocs;
    protected readonly int[] docBases;
    protected readonly int numSegs;
    protected readonly bool hasDeletions;
    public PerThreadPKLookup(IndexReader r, string idFieldName)
    {
        IList<LeafReaderContext> leaves = new List(r.Leaves());
        // Larger segments are more likely to have the id, so we sort largest to smallest by numDocs:
        Collections.Sort(leaves, new AnonymousIComparer());
        termsEnums = new Org.Apache.Lucene.Index.TermsEnum[leaves.Count];
        postingsEnums = new PostingsEnum[leaves.Count];
        liveDocs = new Bits[leaves.Count];
        docBases = new int[leaves.Count];
        int numSegs = 0;
        bool hasDeletions = false;
        for (int i = 0; i < leaves.Count; i++)
        {
            Terms terms = leaves[i].Reader().Terms(idFieldName);
            if (terms != null)
            {
                termsEnums[numSegs] = terms.GetEnumerator();
                docBases[numSegs] = leaves[i].docBase;
                liveDocs[numSegs] = leaves[i].Reader().GetLiveDocs();
                hasDeletions |= leaves[i].Reader().HasDeletions();
                numSegs++;
            }
        }

        this.numSegs = numSegs;
        this.hasDeletions = hasDeletions;
    }

    private sealed class AnonymousIComparer : IComparer<LeafReaderContext>
    {
        public int Compare(LeafReaderContext c1, LeafReaderContext c2)
        {
            return c2.Reader().NumDocs() - c1.Reader().NumDocs();
        }
    }

    /// <summary>
    /// Returns docID if found, else -1.
    /// </summary>
    public virtual int Lookup(BytesRef id)
    {
        for (int seg = 0; seg < numSegs; seg++)
        {
            if (termsEnums[seg].SeekExact(id))
            {
                postingsEnums[seg] = termsEnums[seg].Postings(postingsEnums[seg], 0);
                int docID = -1;
                // TODO: Maybe we should check liveDoc whether null out of the loop?
                while ((docID = postingsEnums[seg].NextDoc()) != PostingsEnum.NO_MORE_DOCS)
                {
                    if (liveDocs[seg] == null || liveDocs[seg][docID])
                    {
                        return docBases[seg] + docID;
                    }
                }
            }
        }

        return -1;
    }
}