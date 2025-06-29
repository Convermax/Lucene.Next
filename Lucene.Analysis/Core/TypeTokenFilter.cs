using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Core;
public sealed class TypeTokenFilter : FilteringTokenFilter
{
    private readonly ISet<string> stopTypes;
    private readonly TypeAttribute typeAttribute;
    private readonly bool useWhiteList;
    /// <summary>
    /// Create a new {@link TypeTokenFilter}.
    /// </summary>
    /// <param name = "input">the {@link TokenStream} to consume</param>
    /// <param name = "stopTypes">the types to filter</param>
    /// <param name = "useWhiteList">if true, then tokens whose type is in stopTypes will be kept, otherwise
    ///     they will be filtered out</param>
    public TypeTokenFilter(TokenStream input, ISet<string> stopTypes, bool useWhiteList) : base(input)
    {
        typeAttribute = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        this.stopTypes = Objects.RequireNonNull(stopTypes, "stopTypes");
        this.useWhiteList = useWhiteList;
    }

    /// <summary>
    /// Create a new {@link TypeTokenFilter} that filters tokens out (useWhiteList=false).
    /// </summary>
    public TypeTokenFilter(TokenStream input, ISet<string> stopTypes) : this(input, stopTypes, false)
    {
    }

    /// <summary>
    /// By default accept the token if its type is not a stop type. When the useWhiteList parameter is
    /// set to true then accept the token if its type is contained in the stopTypes
    /// </summary>
    protected override bool Accept()
    {
        return useWhiteList == stopTypes.Contains(typeAttribute.Type());
    }
}