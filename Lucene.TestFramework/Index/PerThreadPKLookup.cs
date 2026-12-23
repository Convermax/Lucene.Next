using Lucene.Index;
using static Lucene.Index.IndexReader;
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

namespace Lucene.Tests.Index;
public class PerThreadPKLookup
{
    private readonly string idFieldName;
    protected readonly Lucene.Index.TermsEnum[] termsEnums;
    protected readonly PostingsEnum[] postingsEnums;
    protected readonly Bits[] liveDocs;
    protected readonly int[] docBases;
    protected readonly int numEnums;
    protected readonly bool hasDeletions;
    private readonly Dictionary<IndexReader.CacheKey, int> enumIndexes;
    public PerThreadPKLookup(IndexReader reader, string idFieldName) : this(reader, idFieldName, Collections.EmptyMap<IndexReader.CacheKey, int>(), null, null)
    {
    }

    private PerThreadPKLookup(IndexReader reader, string idFieldName, IDictionary<IndexReader.CacheKey, int> prevEnumIndexes, Lucene.Index.TermsEnum[] reusableTermsEnums, PostingsEnum[] reusablePostingsEnums)
    {
        this.idFieldName = idFieldName;
        IList<LeafReaderContext> leaves = new List<LeafReaderContext>(reader.Leaves());
        // Larger segments are more likely to have the id, so we sort largest to smallest by numDocs:
        leaves.Sort(WrapperUtils.Create<LeafReaderContext>((c1, c2) => c2.Reader().NumDocs() - c1.Reader().NumDocs()));
        termsEnums = new Lucene.Index.TermsEnum[leaves.Count];
        postingsEnums = new PostingsEnum[leaves.Count];
        liveDocs = new Bits[leaves.Count];
        docBases = new int[leaves.Count];
        enumIndexes = new Dictionary<IndexReader.CacheKey, int>();
        int numEnums = 0;
        bool hasDeletions = false;
        for (int i = 0; i < leaves.Count; i++)
        {
            LeafReaderContext context = leaves[i];
            LeafReader leafReader = context.Reader();
            Lucene.Index.IndexReader.CacheHelper cacheHelper = leafReader.GetCoreCacheHelper();
            IndexReader.CacheKey cacheKey = cacheHelper == null ? null : cacheHelper.GetKey();
            if (cacheKey != null && prevEnumIndexes.ContainsKey(cacheKey))
            {
                // Reuse termsEnum, postingsEnum.
                int seg = prevEnumIndexes[cacheKey];
                termsEnums[numEnums] = reusableTermsEnums[seg];
                postingsEnums[numEnums] = reusablePostingsEnums[seg];
            }
            else
            {
                // New or empty segment.
                Terms terms = leafReader.Terms(idFieldName);
                if (terms != null)
                {
                    termsEnums[numEnums] = terms.GetEnumerator();
                    if (Asserts.Enabled && !(termsEnums[numEnums] != null))
                        throw new InvalidOperationException("termsEnums[numEnums]!=null");
                }
            }

            if (termsEnums[numEnums] != null)
            {
                if (cacheKey != null)
                {
                    enumIndexes.Put(cacheKey, numEnums);
                }

                docBases[numEnums] = context.docBase;
                liveDocs[numEnums] = leafReader.GetLiveDocs();
                hasDeletions |= leafReader.HasDeletions();
                numEnums++;
            }
        }

        this.numEnums = numEnums;
        this.hasDeletions = hasDeletions;
    }

    /// <summary>
    /// Returns docID if found, else -1.
    /// </summary>
    public virtual int Lookup(BytesRef id)
    {
        for (int seg = 0; seg < numEnums; seg++)
        {
            if (termsEnums[seg].SeekExact(id))
            {
                postingsEnums[seg] = termsEnums[seg].Postings(postingsEnums[seg], 0);
                int docID = -1;
                while ((docID = postingsEnums[seg].NextDoc()) != PostingsEnum.NO_MORE_DOCS)
                {
                    if (liveDocs[seg] == null || liveDocs[seg][docID])
                    {
                        return docBases[seg] + docID;
                    }
                }

                if (Asserts.Enabled && !(hasDeletions))
                    throw new InvalidOperationException("hasDeletions");
            }
        }

        return -1;
    }

    /// <summary>
    /// Reuse previous PerThreadPKLookup's termsEnum and postingsEnum.
    /// </summary>
    public virtual PerThreadPKLookup Reopen(IndexReader reader)
    {
        if (reader == null)
        {
            return null;
        }

        return new PerThreadPKLookup(reader, this.idFieldName, this.enumIndexes, this.termsEnums, this.postingsEnums);
    }
}