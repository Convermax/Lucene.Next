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
public abstract class DelegatingAnalyzerWrapper : AnalyzerWrapper
{
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "fallbackStrategy">is the strategy to use if delegation is not possible This is to support
    ///     the common pattern: {@code new OtherWrapper(thisWrapper.getReuseStrategy())}</param>
    protected DelegatingAnalyzerWrapper(ReuseStrategy fallbackStrategy) : base(new DelegatingReuseStrategy(fallbackStrategy))
    {
        // häckidy-hick-hack, because we cannot call super() with a reference to "this":
        ((DelegatingReuseStrategy)(GetReuseStrategy())).wrapper = this;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        return base.WrapComponents(fieldName, components);
    }

    protected override TokenStream WrapTokenStreamForNormalization(string fieldName, TokenStream @in)
    {
        return base.WrapTokenStreamForNormalization(fieldName, @in);
    }

    protected override System.IO.TextReader WrapReader(string fieldName, System.IO.TextReader reader)
    {
        return base.WrapReader(fieldName, reader);
    }

    protected override System.IO.TextReader WrapReaderForNormalization(string fieldName, System.IO.TextReader reader)
    {
        return base.WrapReaderForNormalization(fieldName, reader);
    }

    private sealed class DelegatingReuseStrategy : ReuseStrategy
    {
        internal DelegatingAnalyzerWrapper wrapper;
        private readonly ReuseStrategy fallbackStrategy;
        internal DelegatingReuseStrategy(ReuseStrategy fallbackStrategy)
        {
            this.fallbackStrategy = fallbackStrategy;
        }

        public override TokenStreamComponents GetReusableComponents(Analyzer analyzer, string fieldName)
        {
            if (analyzer == wrapper)
            {
                Analyzer wrappedAnalyzer = wrapper.GetWrappedAnalyzer(fieldName);
                return wrappedAnalyzer.GetReuseStrategy().GetReusableComponents(wrappedAnalyzer, fieldName);
            }
            else
            {
                return fallbackStrategy.GetReusableComponents(analyzer, fieldName);
            }
        }

        public override void SetReusableComponents(Analyzer analyzer, string fieldName, TokenStreamComponents components)
        {
            if (analyzer == wrapper)
            {
                Analyzer wrappedAnalyzer = wrapper.GetWrappedAnalyzer(fieldName);
                wrappedAnalyzer.GetReuseStrategy().SetReusableComponents(wrappedAnalyzer, fieldName, components);
            }
            else
            {
                fallbackStrategy.SetReusableComponents(analyzer, fieldName, components);
            }
        }
    }
}