using static Lucene.Document.FeatureField;
using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.Similarities.Similarity;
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

namespace Lucene.Document;
internal sealed class FeatureQuery : Query
{
    private readonly string fieldName;
    private readonly string featureName;
    private readonly Lucene.Document.FeatureField.FeatureFunction function;
    internal FeatureQuery(string fieldName, string featureName, Lucene.Document.FeatureField.FeatureFunction function)
    {
        this.fieldName = Objects.RequireNonNull(fieldName);
        this.featureName = Objects.RequireNonNull(featureName);
        this.function = Objects.RequireNonNull(function);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Lucene.Document.FeatureField.FeatureFunction rewritten = function.Rewrite(indexSearcher);
        if (function != rewritten)
        {
            return new FeatureQuery(fieldName, featureName, rewritten);
        }

        return base.Rewrite(indexSearcher);
    }

    public override bool Equals(object obj)
    {
        if (obj == null || GetType() != obj.GetType())
        {
            return false;
        }

        FeatureQuery that = (FeatureQuery)(obj);
        return Objects.Equals(fieldName, that.fieldName) && Objects.Equals(featureName, that.featureName) && Objects.Equals(function, that.function);
    }

    public override int GetHashCode()
    {
        int h = GetType().GetHashCode();
        h = 31 * h + fieldName.GetHashCode();
        h = 31 * h + featureName.GetHashCode();
        h = 31 * h + function.GetHashCode();
        return h;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        if (!scoreMode.NeedsScores())
        {
            // We don't need scores (e.g. for faceting), and since features are stored as terms,
            // allow TermQuery to optimize in this case
            TermQuery tq = new TermQuery(new Term(fieldName, featureName));
            return searcher.Rewrite(tq).CreateWeight(searcher, scoreMode, boost);
        }

        return new AnonymousWeight(this, this, boost);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        private bool topLevelScoringClause = false;
        public override Scorer Get(long leadCost)
        {
            Lucene.Search.Similarities.Similarity.SimScorer scorer = this.pclass.function.Scorer(boost);
            LeafSimScorer simScorer = new LeafSimScorer(scorer, context.Reader(), this.pclass.fieldName, false);
            ImpactsEnum impacts = termsEnum.Impacts(PostingsEnum.FREQS);
            return new TermScorer(thisWeight, impacts, simScorer, topLevelScoringClause);
        }

        public override long Cost()
        {
            return docFreq;
        }

        public override void SetTopLevelScoringClause()
        {
            topLevelScoringClause = true;
        }

        private readonly AnonymousWeight pclass;
        private readonly LeafReaderContext context;
        private readonly Lucene.Index.TermsEnum termsEnum;
        private readonly Weight thisWeight;
        private readonly int docFreq;
        public AnonymousScorerSupplier(AnonymousWeight pclass, LeafReaderContext context, Lucene.Index.TermsEnum termsEnum, Weight thisWeight, int docFreq)
        {
            this.pclass = pclass;
            this.context = context;
            this.termsEnum = termsEnum;
            this.thisWeight = thisWeight;
            this.docFreq = docFreq;
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            string desc = "weight(" + GetQuery() + " in " + doc + ") [" + this.pclass.function + "]";
            Terms terms = context.Reader().Terms(this.pclass.fieldName);
            if (terms == null)
            {
                return Explanation.NoMatch(desc + ". Field " + this.pclass.fieldName + " doesn't exist.");
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            if (termsEnum.SeekExact(new BytesRef(this.pclass.featureName)) == false)
            {
                return Explanation.NoMatch(desc + ". Feature " + this.pclass.featureName + " doesn't exist.");
            }

            PostingsEnum postings = termsEnum.Postings(null, PostingsEnum.FREQS);
            if (postings.Advance(doc) != doc)
            {
                return Explanation.NoMatch(desc + ". Feature " + this.pclass.featureName + " isn't set.");
            }

            return this.pclass.function.Explain(this.pclass.fieldName, this.pclass.featureName, boost, postings.Freq());
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Weight thisWeight = this;
            Terms terms = Terms.GetTerms(context.Reader(), this.pclass.fieldName);
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            if (termsEnum.SeekExact(new BytesRef(this.pclass.featureName)) == false)
            {
                return null;
            }

            int docFreq = termsEnum.DocFreq();
            return new AnonymousScorerSupplier(this, context, termsEnum, thisWeight, docFreq);
        }

        private readonly Lucene.Search.Query query;
        private readonly FeatureQuery pclass;
        private readonly float boost;
        public AnonymousWeight(Lucene.Search.Query query, FeatureQuery pclass, float boost) : base(query)
        {
            this.pclass = pclass;
            this.boost = boost;
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(fieldName))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string field)
    {
        return "FeatureQuery(field=" + fieldName + ", feature=" + featureName + ", function=" + function + ")";
    }
}