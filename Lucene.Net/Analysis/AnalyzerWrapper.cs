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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Analysis;
public abstract class AnalyzerWrapper : Analyzer
{
    /// <summary>
    /// Creates a new AnalyzerWrapper with the given reuse strategy.
    /// 
    /// <p>If you want to wrap a single delegate Analyzer you can probably reuse its strategy when
    /// instantiating this subclass: {@code super(delegate.getReuseStrategy());}.
    /// 
    /// <p>If you choose different analyzers per field, use {@link #PER_FIELD_REUSE_STRATEGY}.
    /// </summary>
    /// <remarks>@see#getReuseStrategy()</remarks>
    protected AnalyzerWrapper(ReuseStrategy reuseStrategy) : base(reuseStrategy)
    {
    }

    /// <summary>
    /// Retrieves the wrapped Analyzer appropriate for analyzing the field with the given name
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <returns>Analyzer for the field with the given name. Assumed to be non-null</returns>
    protected abstract Analyzer GetWrappedAnalyzer(string fieldName);
    /// <summary>
    /// Wraps / alters the given TokenStreamComponents, taken from the wrapped Analyzer, to form new
    /// components. It is through this method that new TokenFilters can be added by AnalyzerWrappers.
    /// By default, the given components are returned.
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <param name = "components">TokenStreamComponents taken from the wrapped Analyzer</param>
    /// <returns>Wrapped / altered TokenStreamComponents.</returns>
    protected virtual TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        return components;
    }

    /// <summary>
    /// Wraps / alters the given TokenStream for normalization purposes, taken from the wrapped
    /// Analyzer, to form new components. It is through this method that new TokenFilters can be added
    /// by AnalyzerWrappers. By default, the given token stream are returned.
    /// </summary>
    /// <param name = "fieldName">Name of the field which is to be analyzed</param>
    /// <param name = "in">TokenStream taken from the wrapped Analyzer</param>
    /// <returns>Wrapped / altered TokenStreamComponents.</returns>
    protected virtual TokenStream WrapTokenStreamForNormalization(string fieldName, TokenStream @in)
    {
        return @in;
    }

    /// <summary>
    /// Wraps / alters the given Reader. Through this method AnalyzerWrappers can implement {@link
    /// #initReader(String, Reader)}. By default, the given reader is returned.
    /// </summary>
    /// <param name = "fieldName">name of the field which is to be analyzed</param>
    /// <param name = "reader">the reader to wrap</param>
    /// <returns>the wrapped reader</returns>
    protected virtual System.IO.TextReader WrapReader(string fieldName, System.IO.TextReader reader)
    {
        return reader;
    }

    /// <summary>
    /// Wraps / alters the given Reader. Through this method AnalyzerWrappers can implement {@link
    /// #initReaderForNormalization(String, Reader)}. By default, the given reader is returned.
    /// </summary>
    /// <param name = "fieldName">name of the field which is to be analyzed</param>
    /// <param name = "reader">the reader to wrap</param>
    /// <returns>the wrapped reader</returns>
    protected virtual System.IO.TextReader WrapReaderForNormalization(string fieldName, System.IO.TextReader reader)
    {
        return reader;
    }

    protected override TokenStreamComponents CreateComponents(string fieldName)
    {
        return WrapComponents(fieldName, GetWrappedAnalyzer(fieldName).CreateComponents(fieldName));
    }

    protected override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return WrapTokenStreamForNormalization(fieldName, GetWrappedAnalyzer(fieldName).Normalize(fieldName, @in));
    }

    public override int GetPositionIncrementGap(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).GetPositionIncrementGap(fieldName);
    }

    public override int GetOffsetGap(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).GetOffsetGap(fieldName);
    }

    public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
    {
        return GetWrappedAnalyzer(fieldName).InitReader(fieldName, WrapReader(fieldName, reader));
    }

    protected override System.IO.TextReader InitReaderForNormalization(string fieldName, System.IO.TextReader reader)
    {
        return GetWrappedAnalyzer(fieldName).InitReaderForNormalization(fieldName, WrapReaderForNormalization(fieldName, reader));
    }

    protected override AttributeFactory AttributeFactory(string fieldName)
    {
        return GetWrappedAnalyzer(fieldName).AttributeFactory(fieldName);
    }
}