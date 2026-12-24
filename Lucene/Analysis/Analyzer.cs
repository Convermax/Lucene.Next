using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// An Analyzer builds TokenStreams, which analyze text. It thus represents a policy for extracting
/// index terms from text.
/// </para>
/// <para>
/// In order to define what analysis is done, subclasses must define their <see cref="Lucene.Analysis.Analyzer.TokenStreamComponents">TokenStreamComponents</see> in <c>CreateComponents(string)</c>. The components
/// are then reused in each call to <c>TokenStream(string, TextReader)</c>.
/// </para>
/// <para>
/// Simple example:
/// </para>
/// <code>
/// Analyzer analyzer = new Analyzer() {
///  @Override
///   protected TokenStreamComponents createComponents(String fieldName) {
///     Tokenizer source = new FooTokenizer(reader);
///     TokenStream filter = new FooFilter(source);
///     filter = new BarFilter(filter);
///     return new TokenStreamComponents(source, filter);
///   }
///   @Override
///   protected TokenStream normalize(String fieldName, TokenStream in) {
///     // Assuming FooFilter is about normalization and BarFilter is about
///     // stemming, only FooFilter should be applied
///     return new FooFilter(in);
///   }
/// };
/// </code>
/// <para>
/// For more examples, see the Analysis package documentation.
/// </para>
/// <para>
/// For some concrete implementations bundled with Lucene, look in the analysis modules:
/// </para>
/// <list type="bullet">
/// <item><description>Common: Analyzers for
///       indexing content in different languages and domains.</description></item>
/// <item><description>ICU: Exposes functionality
///       from ICU to Apache Lucene.</description></item>
/// <item><description>Kuromoji: Morphological
///       analyzer for Japanese text.</description></item>
/// <item><description>Morfologik:
///       Dictionary-driven lemmatization for the Polish language.</description></item>
/// <item><description>Phonetic: Analysis for
///       indexing phonetic signatures (for sounds-alike search).</description></item>
/// <item><description>Smart Chinese: Analyzer
///       for Simplified Chinese, which indexes words.</description></item>
/// <item><description>Stempel: Algorithmic
///       Stemmer for the Polish Language.</description></item>
/// </list>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public abstract class Analyzer : IDisposable
{
    private readonly ReuseStrategy reuseStrategy;
    // non final as it gets nulled if closed; pkg private for access by ReuseStrategy's final helper
    // methods:
    internal CloseableThreadLocal<object> storedValue = new CloseableThreadLocal<object>();
    /// <summary>
    /// Create a new Analyzer, reusing the same set of components per-thread across calls to <see cref="TokenStream(string, TextReader)"/>.
    /// </summary>
    protected Analyzer() : this(GLOBAL_REUSE_STRATEGY)
    {
    }

    /// <summary>
    /// <para>
    /// Expert: create a new Analyzer with a custom <see cref="ReuseStrategy"/>.
    /// </para>
    /// <para>
    /// NOTE: if you just want to reuse on a per-field basis, it's easier to use a subclass of
    /// <see cref="AnalyzerWrapper"/> such as PerFieldAnalyzerWrapper instead.
    /// </para>
    /// </summary>
    protected Analyzer(ReuseStrategy reuseStrategy)
    {
        this.reuseStrategy = reuseStrategy;
    }

    /// <summary>
    /// Creates a new <see cref="TokenStreamComponents"/> instance for this analyzer.
    /// </summary>
    /// <param name="fieldName">the name of the fields content passed to the <see cref="TokenStreamComponents"/>
    ///     sink as a reader</param>
    /// <returns>the <see cref="TokenStreamComponents"/> for this analyzer.</returns>
    public abstract TokenStreamComponents CreateComponents(string fieldName);
    /// <summary>
    /// Wrap the given <see cref="Lucene.Analysis.TokenStream"/> in order to apply normalization filters. The default
    /// implementation returns the <see cref="Lucene.Analysis.TokenStream"/> as-is. This is used by <see cref="Normalize(string, string)"/>.
    /// </summary>
    public virtual TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return @in;
    }

    /// <summary>
    /// <para>
    /// Returns a TokenStream suitable for <c>fieldName</c>, tokenizing the contents of <c>reader</c>.
    /// </para>
    /// <para>
    /// This method uses <see cref="CreateComponents(string)"/> to obtain an instance of <see cref="TokenStreamComponents"/>. It returns the sink of the components and stores the components
    /// internally. Subsequent calls to this method will reuse the previously stored components after
    /// resetting them through <see cref="TokenStreamComponents.SetReader(TextReader)"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> After calling this method, the consumer must follow the workflow described in
    /// <see cref="Lucene.Analysis.TokenStream"/> to properly consume its contents. See the Analysis package documentation for some examples demonstrating this.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> If your data is available as a <c>String</c>, use <see cref="TokenStream(string, string)"/> which reuses a <c>StringReader</c>-like instance internally.
    /// </para>
    /// </summary>
    /// <param name="fieldName">the name of the field the created TokenStream is used for</param>
    /// <param name="reader">the reader the streams source reads from</param>
    /// <returns>TokenStream for iterating the analyzed content of <c>reader</c></returns>
    /// <exception cref="ObjectDisposedException">if the Analyzer is closed.</exception>
    /// <seealso cref="TokenStream(string, string)"/>
    public TokenStream TokenStream(string fieldName, TextReader reader)
    {
        TokenStreamComponents components = reuseStrategy.GetReusableComponents(this, fieldName);
        TextReader r = InitReader(fieldName, reader);
        if (components == null)
        {
            components = CreateComponents(fieldName);
            reuseStrategy.SetReusableComponents(this, fieldName, components);
        }

        components.SetReader(r);
        return components.GetTokenStream();
    }

    /// <summary>
    /// <para>
    /// Returns a TokenStream suitable for <c>fieldName</c>, tokenizing the contents of <c>text</c>.
    /// </para>
    /// <para>
    /// This method uses <see cref="CreateComponents(string)"/> to obtain an instance of <see cref="TokenStreamComponents"/>. It returns the sink of the components and stores the components
    /// internally. Subsequent calls to this method will reuse the previously stored components after
    /// resetting them through <see cref="TokenStreamComponents.SetReader(TextReader)"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> After calling this method, the consumer must follow the workflow described in
    /// <see cref="Lucene.Analysis.TokenStream"/> to properly consume its contents. See the Analysis package documentation for some examples demonstrating this.
    /// </para>
    /// </summary>
    /// <param name="fieldName">the name of the field the created TokenStream is used for</param>
    /// <param name="text">the String the streams source reads from</param>
    /// <returns>TokenStream for iterating the analyzed content of <c>reader</c></returns>
    /// <exception cref="ObjectDisposedException">if the Analyzer is closed.</exception>
    /// <seealso cref="TokenStream(string, TextReader)"/>
    public TokenStream TokenStream(string fieldName, string text)
    {
        TokenStreamComponents components = reuseStrategy.GetReusableComponents(this, fieldName);
        ReusableStringReader strReader = (components == null || components.reusableStringReader == null) ? new ReusableStringReader() : components.reusableStringReader;
        strReader.SetValue(text);
        TextReader r = InitReader(fieldName, strReader);
        if (components == null)
        {
            components = CreateComponents(fieldName);
            reuseStrategy.SetReusableComponents(this, fieldName, components);
        }

        components.SetReader(r);
        components.reusableStringReader = strReader;
        return components.GetTokenStream();
    }

    /// <summary>
    /// <para>
    /// Normalize a string down to the representation that it would have in the index.
    /// </para>
    /// <para>
    /// This is typically used by query parsers in order to generate a query on a given term,
    /// without tokenizing or stemming, which are undesirable if the string to analyze is a partial
    /// word (eg. in case of a wildcard or fuzzy query).
    /// </para>
    /// <para>
    /// This method uses <see cref="InitReaderForNormalization(string, TextReader)"/> in order to apply
    /// necessary character-level normalization and then <see cref="Normalize(string, TokenStream)"/> in
    /// order to apply the normalizing token filters.
    /// </para>
    /// </summary>
    public BytesRef Normalize(string fieldName, string text)
    {
        try
        {
            // apply char filters
            string filteredText;
            try
            {
                using (TextReader reader = new StringReader(text))
                {
                    TextReader filterReader = InitReaderForNormalization(fieldName, reader);
                    char[] buffer = new char[64];
                    StringBuilder builder = new StringBuilder();
                    for (; ; )
                    {
                        int read = filterReader.Read(buffer, 0, buffer.Length);
                        if (read <= 0)
                        {
                            break;
                        }

                        builder.Append(buffer, 0, read);
                    }

                    filteredText = builder.ToString();
                }
            }
            catch (IOException e)
            {
                throw new InvalidOperationException("Normalization threw an unexpected exception", e);
            }

            AttributeFactory attributeFactory = AttributeFactory(fieldName);
            TokenStream ts = Normalize(fieldName, new StringTokenStream(attributeFactory, filteredText, text.Length));
            BytesRef term;
            try
            {
                TermToBytesRefAttribute termAtt = ts.AddAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
                ts.Reset();
                if (ts.IncrementToken() == false)
                {
                    throw new InvalidOperationException("The normalization token stream is " + "expected to produce exactly 1 token, but got 0 for analyzer " + this + " and input \"" + text + "\"");
                }

                term = BytesRef.DeepCopyOf(termAtt.GetBytesRef());
                if (ts.IncrementToken())
                {
                    throw new InvalidOperationException("The normalization token stream is " + "expected to produce exactly 1 token, but got 2+ for analyzer " + this + " and input \"" + text + "\"");
                }

                ts.End();
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, ts);
                throw;
            }

            ts.Dispose();
            return term;
        }
        catch (IOException e)
        {
            throw new InvalidOperationException("Normalization threw an unexpected exception", e);
        }
    }

    /// <summary>
    /// <para>
    /// Override this if you want to add a CharFilter chain.
    /// </para>
    /// <para>
    /// The default implementation returns <c>reader</c> unchanged.
    /// </para>
    /// </summary>
    /// <param name="fieldName">IndexableField name being indexed</param>
    /// <param name="reader">original Reader</param>
    /// <returns>reader, optionally decorated with CharFilter(s)</returns>
    protected internal virtual TextReader InitReader(string fieldName, TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Wrap the given <see cref="TextReader"/> with <see cref="CharFilter"/>s that make sense for normalization. This
    /// is typically a subset of the <see cref="CharFilter"/>s that are applied in <see cref="InitReader(string, TextReader)"/>. This is used by <see cref="Normalize(string, string)"/>.
    /// </summary>
    protected internal virtual TextReader InitReaderForNormalization(string fieldName, TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Return the <see cref="Lucene.Util.AttributeFactory"/> to be used for <see cref="TokenStream(string, string)">analysis</see> and <see cref="Normalize(string, string)">normalization</see> on the given <c>FieldName</c>. The default
    /// implementation returns <see cref="Lucene.Analysis.TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY"/>.
    /// </summary>
    protected internal virtual AttributeFactory AttributeFactory(string fieldName)
    {
        return Lucene.Analysis.TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY;
    }

    /// <summary>
    /// Invoked before indexing a IndexableField instance if terms have already been added to that
    /// field. This allows custom analyzers to place an automatic position increment gap between
    /// IndexbleField instances using the same field name. The default value position increment gap is
    /// 0. With a 0 position increment gap and the typical default token position increment of 1, all
    /// terms in a field, including across IndexableField instances, are in successive positions,
    /// allowing exact PhraseQuery matches, for instance, across IndexableField instance boundaries.
    /// </summary>
    /// <param name="fieldName">IndexableField name being indexed.</param>
    /// <returns>position increment gap, added to the next token emitted from <see cref="TokenStream(string, TextReader)"/>. This value must be <c>&gt;= 0</c>.</returns>
    public virtual int GetPositionIncrementGap(string fieldName)
    {
        return 0;
    }

    /// <summary>
    /// Just like <see cref="GetPositionIncrementGap"/>, except for Token offsets instead. By default this
    /// returns 1. This method is only called if the field produced at least one token for indexing.
    /// </summary>
    /// <param name="fieldName">the field just indexed</param>
    /// <returns>offset gap, added to the next token emitted from <see cref="TokenStream(string, TextReader)"/>.
    ///     This value must be <c>&gt;= 0</c>.</returns>
    public virtual int GetOffsetGap(string fieldName)
    {
        return 1;
    }

    /// <summary>
    /// Returns the used <see cref="ReuseStrategy"/>.
    /// </summary>
    public ReuseStrategy GetReuseStrategy()
    {
        return reuseStrategy;
    }

    /// <summary>
    /// Frees persistent resources used by this Analyzer
    /// </summary>
    public virtual void Dispose()
    {
        if (storedValue != null)
        {
            storedValue.Dispose();
            storedValue = null;
        }
    }

    /// <summary>
    /// This class encapsulates the outer components of a token stream. It provides access to the
    /// source (a <see cref="TextReader"/> <see cref="Action{T}"/> and the outer end (sink), an instance of <see cref="TokenFilter"/> which also serves as the <see cref="Lucene.Analysis.TokenStream"/> returned by <see cref="Lucene.Analysis.Analyzer.TokenStream(string, TextReader)"/>.
    /// </summary>
    public sealed class TokenStreamComponents
    {
        /// <summary>
        /// Original source of the tokens.
        /// </summary>
        internal readonly Action<TextReader> source;
        /// <summary>
        /// Sink tokenstream, such as the outer tokenfilter decorating the chain. This can be the source
        /// if there are no filters.
        /// </summary>
        internal readonly TokenStream sink;
        /// <summary>
        /// Internal cache only used by <see cref="Analyzer.TokenStream(string, string)"/>.
        /// </summary>
        internal ReusableStringReader reusableStringReader;
        /// <summary>
        /// Creates a new <see cref="Lucene.Analysis.Analyzer.TokenStreamComponents"/> instance.
        /// </summary>
        /// <param name="source">the source to set the reader on</param>
        /// <param name="result">the analyzer's resulting token stream</param>
        public TokenStreamComponents(Action<TextReader> source, TokenStream result)
        {
            this.source = source;
            this.sink = result;
        }

        /// <summary>
        /// Creates a new <see cref="Lucene.Analysis.Analyzer.TokenStreamComponents"/> instance
        /// </summary>
        /// <param name="tokenizer">the analyzer's Tokenizer</param>
        /// <param name="result">the analyzer's resulting token stream</param>
        public TokenStreamComponents(Tokenizer tokenizer, TokenStream result) : this(tokenizer.SetReader, result)
        {
        }

        /// <summary>
        /// Creates a new <see cref="Lucene.Analysis.Analyzer.TokenStreamComponents"/> from a Tokenizer
        /// </summary>
        public TokenStreamComponents(Tokenizer tokenizer) : this(tokenizer.SetReader, tokenizer)
        {
        }

        /// <summary>
        /// Resets the encapsulated components with the given reader. If the components cannot be reset,
        /// an Exception should be thrown.
        /// </summary>
        /// <param name = "reader">a reader to reset the source component</param>
        internal void SetReader(TextReader reader)
        {
            source.Accept(reader);
        }

        /// <summary>
        /// Returns the sink <c>Lucene.Analysis.TokenStream</c>
        /// </summary>
        /// <returns>the sink <c>Lucene.Analysis.TokenStream</c></returns>
        public TokenStream GetTokenStream()
        {
            return sink;
        }

        /// <summary>
        /// Returns the component's source
        /// </summary>
        public Action<TextReader> GetSource()
        {
            return source;
        }
    }

    /// <summary>
    /// Strategy defining how TokenStreamComponents are reused per call to <see cref="Lucene.Analysis.Analyzer.TokenStream(string, TextReader)"/>.
    /// </summary>
    public abstract class ReuseStrategy
    {
        // Explicitly declared so that we have non-empty javadoc
        /// <summary>
        /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
        /// </summary>
        protected ReuseStrategy()
        {
        }

        /// <summary>
        /// Gets the reusable TokenStreamComponents for the field with the given name.
        /// </summary>
        /// <param name="analyzer">Analyzer from which to get the reused components. Use <see cref="GetStoredValue(Analyzer)"/> and <see cref="SetStoredValue(Analyzer, object)"/> to access the
        ///     data on the Analyzer.</param>
        /// <param name="fieldName">Name of the field whose reusable TokenStreamComponents are to be retrieved</param>
        /// <returns>Reusable TokenStreamComponents for the field, or <c>null</c> if there was no
        ///     previous components for the field</returns>
        public abstract TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName);
        /// <summary>
        /// Stores the given TokenStreamComponents as the reusable components for the field with the give
        /// name.
        /// </summary>
        /// <param name = "fieldName">Name of the field whose TokenStreamComponents are being set</param>
        /// <param name = "components">TokenStreamComponents which are to be reused for the field</param>
        public abstract void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components);
        /// <summary>
        /// Returns the currently stored value.
        /// </summary>
        /// <returns>Currently stored value or <c>null</c> if no value is stored</returns>
        /// <exception cref="ObjectDisposedException">if the Analyzer is closed.</exception>
        protected object GetStoredValue(Analyzer analyzer)
        {
            if (analyzer.storedValue == null)
            {
                throw new ObjectDisposedException("this Analyzer is closed");
            }

            return analyzer.storedValue.Get();
        }

        /// <summary>
        /// Sets the stored value.
        /// </summary>
        /// <param name="storedValue">Value to store</param>
        /// <exception cref="ObjectDisposedException">if the Analyzer is closed.</exception>
        protected void SetStoredValue(Analyzer analyzer, object storedValue)
        {
            if (analyzer.storedValue == null)
            {
                throw new ObjectDisposedException("this Analyzer is closed");
            }

            analyzer.storedValue.Set(storedValue);
        }
    }

    /// <summary>
    /// A predefined <see cref="ReuseStrategy"/> that reuses the same components for every field.
    /// </summary>
    public static readonly ReuseStrategy GLOBAL_REUSE_STRATEGY = new AnonymousReuseStrategy();
    private sealed class AnonymousReuseStrategy : ReuseStrategy
    {
        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            return (TokenStreamComponents)GetStoredValue(analyzer);
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            SetStoredValue(analyzer, components);
        }
    }

    /// <summary>
    /// A predefined <see cref="ReuseStrategy"/> that reuses components per-field by maintaining a Map of
    /// TokenStreamComponent per field name.
    /// </summary>
    public static readonly ReuseStrategy PER_FIELD_REUSE_STRATEGY = new AnonymousReuseStrategy1();
    private sealed class AnonymousReuseStrategy1 : ReuseStrategy
    {
        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            Dictionary<string, TokenStreamComponents> componentsPerField = (Dictionary<string, TokenStreamComponents>)GetStoredValue(analyzer);
            return componentsPerField != null ? componentsPerField.GetValueOrDefault(fieldName) : null;
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            Dictionary<string, TokenStreamComponents> componentsPerField = (Dictionary<string, TokenStreamComponents>)GetStoredValue(analyzer);
            if (componentsPerField == null)
            {
                componentsPerField = new Dictionary<string, TokenStreamComponents>();
                SetStoredValue(analyzer, componentsPerField);
            }

            componentsPerField.Put(fieldName, components);
        }
    }

    private sealed class StringTokenStream : TokenStream
    {
        private readonly string value;
        private readonly int length;
        private bool used = true;
        private readonly CharTermAttribute termAttribute;
        private readonly OffsetAttribute offsetAttribute;
        internal StringTokenStream(AttributeFactory attributeFactory, string value, int length) : base(attributeFactory)
        {
            termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAttribute = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            this.value = value;
            this.length = length;
        }

        public override void Reset()
        {
            used = false;
        }

        public override bool IncrementToken()
        {
            if (used)
            {
                return false;
            }

            ClearAttributes();
            termAttribute.Append(value);
            offsetAttribute.SetOffset(0, length);
            used = true;
            return true;
        }

        public override void End()
        {
            base.End();
            offsetAttribute.SetOffset(length, length);
        }
    }
}
