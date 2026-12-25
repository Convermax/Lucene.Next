using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// When the plain text is extracted from documents, we will often have many words hyphenated and
/// broken into two lines. This is often the case with documents where narrow text columns are used,
/// such as newsletters. In order to increase search efficiency, this filter puts hyphenated words
/// broken into two lines back together. This filter should be used on indexing time only. Example
/// field definition in schema.xml:
///
/// <code>
/// &lt;fieldtype name="text" class="solr.TextField" positionIncrementGap="100"&gt;
///  &lt;analyzer type="index"&gt;
///    &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///      &lt;filter class="solr.SynonymFilterFactory" synonyms="index_synonyms.txt" ignoreCase="true" expand="false"/&gt;
///      &lt;filter class="solr.StopFilterFactory" ignoreCase="true"/&gt;
///      &lt;filter class="solr.HyphenatedWordsFilterFactory"/&gt;
///      &lt;filter class="solr.WordDelimiterFilterFactory" generateWordParts="1" generateNumberParts="1" catenateWords="1" catenateNumbers="1" catenateAll="0"/&gt;
///      &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///      &lt;filter class="solr.RemoveDuplicatesTokenFilterFactory"/&gt;
///  &lt;/analyzer&gt;
///  &lt;analyzer type="query"&gt;
///      &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///      &lt;filter class="solr.SynonymFilterFactory" synonyms="synonyms.txt" ignoreCase="true" expand="true"/&gt;
///      &lt;filter class="solr.StopFilterFactory" ignoreCase="true"/&gt;
///      &lt;filter class="solr.WordDelimiterFilterFactory" generateWordParts="1" generateNumberParts="1" catenateWords="0" catenateNumbers="0" catenateAll="0"/&gt;
///      &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///      &lt;filter class="solr.RemoveDuplicatesTokenFilterFactory"/&gt;
///  &lt;/analyzer&gt;
/// &lt;/fieldtype&gt;
/// </code>
/// </summary>
[IgnoreRandomChains(reason: "TODO: doesn't handle graph inputs (or even look at positionIncrement)")]
public sealed class HyphenatedWordsFilter : TokenFilter
{
    private readonly ICharTermAttribute termAttribute;
    private readonly IOffsetAttribute offsetAttribute;
    private readonly StringBuilder hyphenated = new StringBuilder();
    private State savedState;
    private bool exhausted = false;
    private int lastEndOffset = 0;
    /// <summary>
    /// Creates a new HyphenatedWordsFilter
    /// </summary>
    /// <param name = "in">TokenStream that will be filtered</param>
    public HyphenatedWordsFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
    }

    public override bool IncrementToken()
    {
        while (!exhausted && input.IncrementToken())
        {
            char[] term = termAttribute.Buffer;
            int termLength = termAttribute.Length;
            lastEndOffset = offsetAttribute.EndOffset();
            if (termLength > 0 && term[termLength - 1] == '-')
            {
                // a hyphenated word
                // capture the state of the first token only
                if (savedState == null)
                {
                    savedState = CaptureState();
                }

                hyphenated.Append(term, 0, termLength - 1);
            }
            else if (savedState == null)
            {
                // not part of a hyphenated word.
                return true;
            }
            else
            {
                // the final portion of a hyphenated word
                hyphenated.Append(term, 0, termLength);
                Unhyphenate();
                return true;
            }
        }

        exhausted = true;
        if (savedState != null)
        {
            // the final term ends with a hyphen
            // add back the hyphen, for backwards compatibility.
            hyphenated.Append('-');
            Unhyphenate();
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        hyphenated.SetLength(0);
        savedState = null;
        exhausted = false;
        lastEndOffset = 0;
    }

    /// <summary>
    /// Writes the joined unhyphenated term
    /// </summary>
    private void Unhyphenate()
    {
        RestoreState(savedState);
        savedState = null;
        char[] term = termAttribute.Buffer;
        int length = hyphenated.Length;
        if (length > termAttribute.Length)
        {
            term = termAttribute.ResizeBuffer(length);
        }

        hyphenated.GetChars(0, length, term, 0);
        termAttribute.SetLength(length);
        offsetAttribute.SetOffset(offsetAttribute.StartOffset(), lastEndOffset);
        hyphenated.SetLength(0);
    }
}
