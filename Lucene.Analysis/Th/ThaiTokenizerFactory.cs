using Lucene.Analysis;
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

namespace Lucene.Analysis.Th;
public class ThaiTokenizerFactory : TokenizerFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thai";
    private readonly string dictFile;
    private readonly int bufferSize;
    private CharArraySet dictionary;
    /// <summary>
    /// Creates a new ThaiTokenizerFactory
    /// </summary>
    public ThaiTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Get(args, "dictionary");
        bufferSize = GetInt(args, "bufferSize", ThaiTokenizer.DEFAULT_BUFFER_SIZE);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ThaiTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (dictFile != null)
        {
            dictionary = GetWordSet(loader, dictFile, false);
        }
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        return new ThaiTokenizer(factory, dictionary, bufferSize);
    }
}