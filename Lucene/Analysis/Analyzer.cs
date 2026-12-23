using Lucene.Analysis.Tokenattributes;
using Lucene.Store;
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
using System.Runtime.CompilerServices;

namespace Lucene.Analysis;
public abstract class Analyzer : IDisposable
{
    private readonly ReuseStrategy reuseStrategy;
    // non final as it gets nulled if closed; pkg private for access by ReuseStrategy's final helper
    // methods:
    internal CloseableThreadLocal<object> storedValue = new CloseableThreadLocal<object>();
    /// <summary>
    /// Create a new Analyzer, reusing the same set of components per-thread across calls to {@link
    /// #tokenStream(String, Reader)}.
    /// </summary>
    protected Analyzer() : this(GLOBAL_REUSE_STRATEGY)
    {
    }

    /// <summary>
    /// Expert: create a new Analyzer with a custom {@link ReuseStrategy}.
    /// 
    /// <p>NOTE: if you just want to reuse on a per-field basis, it's easier to use a subclass of
    /// {@link AnalyzerWrapper} such as <a 
    ///href="{@docRoot}/../analysis/common/org/apache/lucene/analysis/miscellaneous/PerFieldAnalyzerWrapper.html">
    /// PerFieldAnalyzerWrapper</a> instead.
    /// </summary>
    protected Analyzer(ReuseStrategy reuseStrategy)
    {
        this.reuseStrategy = reuseStrategy;
    }

    /// <summary>
    /// Creates a new {@link TokenStreamComponents} instance for this analyzer.
    /// </summary>
    /// <param name = "fieldName">the name of the fields content passed to the {@link TokenStreamComponents}
    ///     sink as a reader</param>
    /// <returns>the {@link TokenStreamComponents} for this analyzer.</returns>
    public abstract TokenStreamComponents CreateComponents(string fieldName);
    /// <summary>
    /// Wrap the given {@link TokenStream} in order to apply normalization filters. The default
    /// implementation returns the {@link TokenStream} as-is. This is used by {@link #normalize(String,
    /// String)}.
    /// </summary>
    public virtual TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return @in;
    }

    /// <summary>
    /// Returns a TokenStream suitable for <code>fieldName</code>, tokenizing the contents of <code>
    /// reader</code>.
    /// 
    /// <p>This method uses {@link #createComponents(String)} to obtain an instance of {@link
    /// TokenStreamComponents}. It returns the sink of the components and stores the components
    /// internally. Subsequent calls to this method will reuse the previously stored components after
    /// resetting them through {@link TokenStreamComponents#setReader(Reader)}.
    /// 
    /// <p><b>NOTE:</b> After calling this method, the consumer must follow the workflow described in
    /// {@link TokenStream} to properly consume its contents. See the {@link lucene.analysis
    /// Analysis package documentation} for some examples demonstrating this.
    /// 
    /// <p><b>NOTE:</b> If your data is available as a {@code String}, use {@link #tokenStream(String,
    /// String)} which reuses a {@code StringReader}-like instance internally.
    /// </summary>
    /// <param name = "fieldName">the name of the field the created TokenStream is used for</param>
    /// <param name = "reader">the reader the streams source reads from</param>
    /// <returns>TokenStream for iterating the analyzed content of <code>reader</code></returns>
    /// <exception cref = "AlreadyClosedException">if the Analyzer is closed.</exception>
    /// <remarks>@see#tokenStream(String, String)</remarks>
    public TokenStream TokenStream(string fieldName, System.IO.TextReader reader)
    {
        TokenStreamComponents components = reuseStrategy.GetReusableComponents(this, fieldName);
        System.IO.TextReader r = InitReader(fieldName, reader);
        if (components == null)
        {
            components = CreateComponents(fieldName);
            reuseStrategy.SetReusableComponents(this, fieldName, components);
        }

        components.SetReader(r);
        return components.GetTokenStream();
    }

    /// <summary>
    /// Returns a TokenStream suitable for <code>fieldName</code>, tokenizing the contents of <code>
    /// text</code>.
    /// 
    /// <p>This method uses {@link #createComponents(String)} to obtain an instance of {@link
    /// TokenStreamComponents}. It returns the sink of the components and stores the components
    /// internally. Subsequent calls to this method will reuse the previously stored components after
    /// resetting them through {@link TokenStreamComponents#setReader(Reader)}.
    /// 
    /// <p><b>NOTE:</b> After calling this method, the consumer must follow the workflow described in
    /// {@link TokenStream} to properly consume its contents. See the {@link lucene.analysis
    /// Analysis package documentation} for some examples demonstrating this.
    /// </summary>
    /// <param name = "fieldName">the name of the field the created TokenStream is used for</param>
    /// <param name = "text">the String the streams source reads from</param>
    /// <returns>TokenStream for iterating the analyzed content of <code>reader</code></returns>
    /// <exception cref = "AlreadyClosedException">if the Analyzer is closed.</exception>
    /// <remarks>@see#tokenStream(String, Reader)</remarks>
    public TokenStream TokenStream(string fieldName, string text)
    {
        TokenStreamComponents components = reuseStrategy.GetReusableComponents(this, fieldName);
        ReusableStringReader strReader = (components == null || components.reusableStringReader == null) ? new ReusableStringReader() : components.reusableStringReader;
        strReader.SetValue(text);
        System.IO.TextReader r = InitReader(fieldName, strReader);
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
    /// Normalize a string down to the representation that it would have in the index.
    /// 
    /// <p>This is typically used by query parsers in order to generate a query on a given term,
    /// without tokenizing or stemming, which are undesirable if the string to analyze is a partial
    /// word (eg. in case of a wildcard or fuzzy query).
    /// 
    /// <p>This method uses {@link #initReaderForNormalization(String, Reader)} in order to apply
    /// necessary character-level normalization and then {@link #normalize(String, TokenStream)} in
    /// order to apply the normalizing token filters.
    /// </summary>
    public BytesRef Normalize(string fieldName, string text)
    {
        try
        {
            // apply char filters
            string filteredText;
            try
            {
                using (System.IO.TextReader reader = new System.IO.StringReader(text))
                {
                    System.IO.TextReader filterReader = InitReaderForNormalization(fieldName, reader);
                    char[] buffer = new char[64];
                    StringBuilder builder = new StringBuilder();
                    for (;;)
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
            catch (System.IO.IOException e)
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
        catch (System.IO.IOException e)
        {
            throw new InvalidOperationException("Normalization threw an unexpected exception", e);
        }
    }

    /// <summary>
    /// Override this if you want to add a CharFilter chain.
    /// 
    /// <p>The default implementation returns <code>reader</code> unchanged.
    /// </summary>
    /// <param name = "fieldName">IndexableField name being indexed</param>
    /// <param name = "reader">original Reader</param>
    /// <returns>reader, optionally decorated with CharFilter(s)</returns>
    public virtual System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Wrap the given {@link Reader} with {@link CharFilter}s that make sense for normalization. This
    /// is typically a subset of the {@link CharFilter}s that are applied in {@link #initReader(String,
    /// Reader)}. This is used by {@link #normalize(String, String)}.
    /// </summary>
    public virtual System.IO.TextReader InitReaderForNormalization(string fieldName, System.IO.TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Return the {@link AttributeFactory} to be used for {@link #tokenStream analysis} and {@link
    /// #normalize(String, String) normalization} on the given {@code FieldName}. The default
    /// implementation returns {@link TokenStream#DEFAULT_TOKEN_ATTRIBUTE_FACTORY}.
    /// </summary>
    public virtual AttributeFactory AttributeFactory(string fieldName)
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
    /// <param name = "fieldName">IndexableField name being indexed.</param>
    /// <returns>position increment gap, added to the next token emitted from {@link
    ///     #tokenStream(String,Reader)}. This value must be {@code >= 0}.</returns>
    public virtual int GetPositionIncrementGap(string fieldName)
    {
        return 0;
    }

    /// <summary>
    /// Just like {@link #getPositionIncrementGap}, except for Token offsets instead. By default this
    /// returns 1. This method is only called if the field produced at least one token for indexing.
    /// </summary>
    /// <param name = "fieldName">the field just indexed</param>
    /// <returns>offset gap, added to the next token emitted from {@link #tokenStream(String,Reader)}.
    ///     This value must be {@code >= 0}.</returns>
    public virtual int GetOffsetGap(string fieldName)
    {
        return 1;
    }

    /// <summary>
    /// Returns the used {@link ReuseStrategy}.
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
    /// source (a {@link Reader} {@link Consumer} and the outer end (sink), an instance of {@link
    /// TokenFilter} which also serves as the {@link TokenStream} returned by {@link
    /// Analyzer#tokenStream(String, Reader)}.
    /// </summary>
    public sealed class TokenStreamComponents
    {
        /// <summary>
        /// Original source of the tokens.
        /// </summary>
        protected readonly Action<System.IO.TextReader> source;
        /// <summary>
        /// Sink tokenstream, such as the outer tokenfilter decorating the chain. This can be the source
        /// if there are no filters.
        /// </summary>
        protected readonly TokenStream sink;
        /// <summary>
        /// Internal cache only used by {@link Analyzer#tokenStream(String, String)}.
        /// </summary>
        internal ReusableStringReader reusableStringReader;
        /// <summary>
        /// Creates a new {@link TokenStreamComponents} instance.
        /// </summary>
        /// <param name = "source">the source to set the reader on</param>
        /// <param name = "result">the analyzer's resulting token stream</param>
        public TokenStreamComponents(Action<System.IO.TextReader> source, TokenStream result)
        {
            this.source = source;
            this.sink = result;
        }

        /// <summary>
        /// Creates a new {@link TokenStreamComponents} instance
        /// </summary>
        /// <param name = "tokenizer">the analyzer's Tokenizer</param>
        /// <param name = "result">the analyzer's resulting token stream</param>
        public TokenStreamComponents(Tokenizer tokenizer, TokenStream result) : this(tokenizer.SetReader, result)
        {
        }

        /// <summary>
        /// Creates a new {@link TokenStreamComponents} from a Tokenizer
        /// </summary>
        public TokenStreamComponents(Tokenizer tokenizer) : this(tokenizer.SetReader, tokenizer)
        {
        }

        /// <summary>
        /// Resets the encapsulated components with the given reader. If the components cannot be reset,
        /// an Exception should be thrown.
        /// </summary>
        /// <param name = "reader">a reader to reset the source component</param>
        internal void SetReader(System.IO.TextReader reader)
        {
            source.Accept(reader);
        }

        /// <summary>
        /// Returns the sink {@link TokenStream}
        /// </summary>
        /// <returns>the sink {@link TokenStream}</returns>
        public TokenStream GetTokenStream()
        {
            return sink;
        }

        /// <summary>
        /// Returns the component's source
        /// </summary>
        public Action<System.IO.TextReader> GetSource()
        {
            return source;
        }
    }

    /// <summary>
    /// Strategy defining how TokenStreamComponents are reused per call to {@link
    /// Analyzer#tokenStream(String, java.io.Reader)}.
    /// </summary>
    public abstract class ReuseStrategy
    {
        /// <summary>
        /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
        /// </summary>
         // Explicitly declared so that we have non-empty javadoc
        protected ReuseStrategy()
        {
        }

        /// <summary>
        /// Gets the reusable TokenStreamComponents for the field with the given name.
        /// </summary>
        /// <param name = "analyzer">Analyzer from which to get the reused components. Use {@link
        ///     #getStoredValue(Analyzer)} and {@link #setStoredValue(Analyzer, Object)} to access the
        ///     data on the Analyzer.</param>
        /// <param name = "fieldName">Name of the field whose reusable TokenStreamComponents are to be retrieved</param>
        /// <returns>Reusable TokenStreamComponents for the field, or {@code null} if there was no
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
        /// <returns>Currently stored value or {@code null} if no value is stored</returns>
        /// <exception cref = "AlreadyClosedException">if the Analyzer is closed.</exception>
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
        /// <param name = "storedValue">Value to store</param>
        /// <exception cref = "AlreadyClosedException">if the Analyzer is closed.</exception>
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
    /// A predefined {@link ReuseStrategy} that reuses the same components for every field.
    /// </summary>
    public static readonly ReuseStrategy GLOBAL_REUSE_STRATEGY = new AnonymousReuseStrategy();
    private sealed class AnonymousReuseStrategy : ReuseStrategy
    {
        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            return (TokenStreamComponents)(GetStoredValue(analyzer));
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            SetStoredValue(analyzer, components);
        }
    }

    /// <summary>
    /// A predefined {@link ReuseStrategy} that reuses components per-field by maintaining a Map of
    /// TokenStreamComponent per field name.
    /// </summary>
    public static readonly ReuseStrategy PER_FIELD_REUSE_STRATEGY = new AnonymousReuseStrategy1();
    private sealed class AnonymousReuseStrategy1 : ReuseStrategy
    {
        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            Dictionary<string, TokenStreamComponents> componentsPerField = (Dictionary<string, TokenStreamComponents>)(GetStoredValue(analyzer));
            return componentsPerField != null ? componentsPerField.GetValueOrDefault(fieldName) : null;
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            Dictionary<string, TokenStreamComponents> componentsPerField = (Dictionary<string, TokenStreamComponents>)(GetStoredValue(analyzer));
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