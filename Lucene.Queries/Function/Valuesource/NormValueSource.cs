using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
using static Lucene.Search.Similarities.Similarity;
using Lucene.Search.Similarities;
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

namespace Lucene.Queries.Function.Valuesource;
public class NormValueSource : ValueSource
{
    protected readonly string field;
    public NormValueSource(string field)
    {
        this.field = field;
    }

    public virtual string Name()
    {
        return "norm";
    }

    public override string Description()
    {
        return Name() + '(' + field + ')';
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        context.Put("searcher", searcher);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)(context["searcher"]);
        TFIDFSimilarity similarity = IDFValueSource.AsTFIDF(searcher.GetSimilarity(), field);
        if (similarity == null)
        {
            throw new NotSupportedException("requires a TFIDFSimilarity (such as ClassicSimilarity)");
        }

        // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Lucene.Search.Similarities.Similarity.SimScorer simScorer = similarity.Scorer(1F, new FieldStats(field, 1, 1, 1, 1), new TermStats(new BytesRef("bogus"), 1, 1));
        NumericDocValues norms = readerContext.Reader().GetNormValues(field);
        return new AnonymousFloatDocValues(this, norms, simScorer);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        internal int lastDocID = -1;
        public override float FloatVal(int docID)
        {
            if (docID < lastDocID)
            {
                throw new InvalidOperationException("docs out of order: lastDocID=" + lastDocID + " docID=" + docID);
            }

            lastDocID = docID;
            long norm = 1L;
            if (norms != null && norms.AdvanceExact(docID))
            {
                norm = norms.LongValue();
            }

            return simScorer.Score(1F, norm);
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly NumericDocValues norms;
        private readonly // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Lucene.Search.Similarities.Similarity.SimScorer simScorer;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, NumericDocValues norms, // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Lucene.Search.Similarities.Similarity.SimScorer simScorer) : base(vs)
        {
            this.norms = norms;
            this.simScorer = simScorer;
        }
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
        {
            return false;
        }

        return this.field.Equals(((NormValueSource)(o)).field);
    }

    public override int GetHashCode()
    {
        return this.GetType().GetHashCode() + field.GetHashCode();
    }
}