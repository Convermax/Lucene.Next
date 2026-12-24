using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// This is a <see cref="PhraseQuery"/> which is optimized for n-gram phrase query. For example, when you
/// query "ABCD" on a 2-gram field, you may want to use NGramPhraseQuery rather than <see cref="PhraseQuery"/>, because NGramPhraseQuery will <see cref="Query.Rewrite(IndexSearcher)"/> the query to
/// "AB/0 CD/2", while <see cref="PhraseQuery"/> will query "AB/0 BC/1 CD/2" (where term/position).
/// </summary>
public class NGramPhraseQuery : Query
{
    private readonly int n;
    private readonly PhraseQuery phraseQuery;
    /// <summary>
    /// Constructor that takes gram size.
    /// </summary>
    /// <param name = "n">n-gram size</param>
    public NGramPhraseQuery(int n, PhraseQuery query) : base()
    {
        this.n = n;
        this.phraseQuery = Objects.RequireNonNull(query);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Term[] terms = phraseQuery.GetTerms();
        int[] positions = phraseQuery.GetPositions();
        bool isOptimizable = phraseQuery.GetSlop() == 0 && n >= 2 && terms.Length >= 3; // short ones can't be optimized
        if (isOptimizable)
        {
            for (int i = 1; i < positions.Length; ++i)
            {
                if (positions[i] != positions[i - 1] + 1)
                {
                    isOptimizable = false;
                    break;
                }
            }
        }

        if (isOptimizable == false)
        {
            return phraseQuery.Rewrite(indexSearcher);
        }

        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        for (int i = 0; i < terms.Length; ++i)
        {
            if (i % n == 0 || i == terms.Length - 1)
            {
                builder.Add(terms[i], i);
            }
        }

        return builder.Build();
    }

    public override void Visit(QueryVisitor visitor)
    {
        phraseQuery.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((NGramPhraseQuery)other);
    }

    private bool EqualsTo(NGramPhraseQuery other)
    {
        return n == other.n && phraseQuery.Equals(other.phraseQuery);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + phraseQuery.GetHashCode();
        h = 31 * h + n;
        return h;
    }

    /// <summary>
    /// Return the n in n-gram
    /// </summary>
    public virtual int GetN()
    {
        return n;
    }

    /// <summary>
    /// Return the list of terms.
    /// </summary>
    public virtual Term[] GetTerms()
    {
        return phraseQuery.GetTerms();
    }

    /// <summary>
    /// Return the list of relative positions that each term should appear at.
    /// </summary>
    public virtual int[] GetPositions()
    {
        return phraseQuery.GetPositions();
    }

    public override string ToString(string field)
    {
        return phraseQuery.ToString(field);
    }
}
