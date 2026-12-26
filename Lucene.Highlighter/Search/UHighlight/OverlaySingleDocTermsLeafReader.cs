using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Overlays a 2nd LeafReader for the terms of one field, otherwise the primary reader is consulted.
/// The 2nd reader is assumed to have one document of 0 and we remap it to a target doc ID.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class OverlaySingleDocTermsLeafReader : FilterLeafReader
{
    private readonly LeafReader in2;
    private readonly string in2Field;
    private readonly int in2TargetDocId;

    public OverlaySingleDocTermsLeafReader(LeafReader @in, LeafReader in2, string in2Field, int in2TargetDocId) : base(@in)
    {
        this.in2 = in2;
        this.in2Field = in2Field;
        this.in2TargetDocId = in2TargetDocId;
        if (Asserts.Enabled && !(in2.MaxDoc == 1))
            throw new InvalidOperationException("in2.MaxDoc==1");
    }

    public override Terms GetTerms(string field)
    {
        if (!in2Field.Equals(field))
        {
            return @in.GetTerms(field);
        }

        // Shifts leafReader in2 with only doc ID 0 to a target doc ID
        Terms terms = in2.GetTerms(field);
        if (terms == null)
        {
            return null;
        }

        if (in2TargetDocId == 0)
        { // no doc ID remapping to do
            return terms;
        }

        return new AnonymousFilterTerms(this, terms);
    }

    private sealed class AnonymousFilterTerms(OverlaySingleDocTermsLeafReader pclass, Terms terms) : FilterTerms(terms)
    {
        public override TermsEnum GetIterator()
        {
            return FilterTermsEnum(base.GetIterator());
        }

        public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            return FilterTermsEnum(base.Intersect(compiled, startTerm));
        }

        private TermsEnum FilterTermsEnum(TermsEnum termsEnum)
        {
            return new AnonymousFilterTermsEnum(pclass, termsEnum);
        }

        private sealed class AnonymousFilterTermsEnum(OverlaySingleDocTermsLeafReader pclass, TermsEnum termsEnum) : FilterTermsEnum(termsEnum)
        {
            public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
            {
                // TODO 'reuse' will always fail to reuse unless we unwrap it
                return new AnonymousFilterPostingsEnum(pclass, @in.GetPostings(reuse, flags));
            }

            private sealed class AnonymousFilterPostingsEnum(OverlaySingleDocTermsLeafReader pclass, PostingsEnum postings) : FilterPostingsEnum(postings)
            {
                public override int NextDoc()
                {
                    int doc = base.NextDoc();
                    return doc == 0 ? pclass.in2TargetDocId : doc;
                }

                public override int Advance(int target)
                {
                    return SlowAdvance(target);
                }

                public override int DocID
                {
                    get
                    {
                        int doc = base.DocID;
                        return doc == 0 ? pclass.in2TargetDocId : doc;
                    }
                }
            }
        }
    }

    public override ICacheHelper CoreCacheHelper => null;

    public override ICacheHelper ReaderCacheHelper => null;
}
