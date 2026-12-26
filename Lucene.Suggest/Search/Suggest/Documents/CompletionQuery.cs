using System.Text;
using Lucene.Index;
using static Lucene.Analysis.Miscellaneous.ConcatenateGraphFilter;
using static Lucene.Search.Suggest.Documents.CompletionAnalyzer;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Abstract <see cref="Query"/> that match documents containing terms with a specified prefix filtered by
/// <see cref="BitsProducer"/>. This should be used to query against any <see cref="SuggestField"/>s or <see cref="ContextSuggestField"/>s of documents.
/// </para>
/// <para>
/// Use <see cref="SuggestIndexSearcher.Suggest(CompletionQuery, int, bool)"/> to execute any query
/// that provides a concrete implementation of this query. Example below shows using this query to
/// retrieve the top 5 documents.
/// </para>
/// <code>
///  SuggestIndexSearcher searcher = new SuggestIndexSearcher(reader);
///  TopSuggestDocs suggestDocs = searcher.suggest(query, 5);
/// </code>
/// <para>
/// This query rewrites to an appropriate <see cref="CompletionQuery"/> depending on the type (<see cref="SuggestField"/> or <see cref="ContextSuggestField"/>) of the field the query is run against.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class CompletionQuery : Query
{
    /// <summary>
    /// Term to query against
    /// </summary>
    private readonly Term term;

    /// <summary>
    /// <see cref="BitsProducer"/> which is used to filter the document scope.
    /// </summary>
    private readonly BitsProducer filter;

    /// <summary>
    /// Creates a base Completion query against a <c>term</c> with a <c>filter</c> to scope
    /// the documents
    /// </summary>
    protected CompletionQuery(Term term, BitsProducer filter)
    {
        Validate(term.Text);
        this.term = term;
        this.filter = filter;
    }

    /// <summary>
    /// Returns a <see cref="BitsProducer"/>. Only suggestions matching the returned bits will be returned.
    /// </summary>
    public virtual BitsProducer Filter => filter;

    /// <summary>
    /// Returns the field name this query should be run against
    /// </summary>
    public virtual string Field => term.Field;

    /// <summary>
    /// Returns the term to be queried against
    /// </summary>
    public virtual Term Term => term;

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        byte type = 0;
        bool first = true;
        Terms terms;
        foreach (LeafReaderContext context in indexSearcher.LeafContexts)
        {
            LeafReader leafReader = context.Reader;
            if ((terms = leafReader.GetTerms(Field)) == null)
            {
                continue;
            }

            if (terms is CompletionTerms completionTerms)
            {
                byte t = completionTerms.GetSuggestType();
                if (first)
                {
                    type = t;
                    first = false;
                }
                else if (type != t)
                {
                    throw new InvalidOperationException(Field + " has values of multiple types");
                }
            }
        }

        if (first == false)
        {
            if (this is ContextQuery)
            {
                if (type == SuggestField.Type)
                {
                    throw new InvalidOperationException(this.GetType().GetSimpleName() + " can not be executed against a non context-enabled SuggestField: " + Field);
                }
            }
            else
            {
                if (type == ContextSuggestField.Type)
                {
                    return new ContextQuery(this);
                }
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!term.Field.Equals(field))
        {
            buffer.Append(term.Field);
            buffer.Append(":");
        }

        buffer.Append(term.Text);
        buffer.Append('*');
        if (filter != null)
        {
            buffer.Append(",");
            buffer.Append("filter");
            buffer.Append(":");
            buffer.Append(filter.ToString());
        }

        return buffer.ToString();
    }

    private void Validate(string termText)
    {
        for (int i = 0; i < termText.Length; i++)
        {
            char c = termText.CharAt(i);
            if (c == HoleCharacter)
            {
                throw new ArgumentException("Term text cannot contain HOLE character U+001E; this character is reserved");
            }
            else if (c == SepLabel)
            {
                throw new ArgumentException("Term text cannot contain unit separator character U+001F; this character is reserved");
            }
        }
    }
}
