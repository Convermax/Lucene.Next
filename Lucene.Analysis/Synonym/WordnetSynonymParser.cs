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

namespace Lucene.Analysis.Synonym;
public class WordnetSynonymParser : SynonymMap.Parser
{
    private readonly bool expand;
    public WordnetSynonymParser(bool dedup, bool expand, Analyzer analyzer) : base(dedup, analyzer)
    {
        this.expand = expand;
    }

    public override void Parse(System.IO.TextReader @in)
    {
        LineNumberReader br = new LineNumberReader(@in);
        try
        {
            string line = null;
            string lastSynSetID = "";
            CharsRef[] synset = new CharsRef[8];
            int synsetSize = 0;
            while ((line = br.ReadLine()) != null)
            {
                string synSetID = line.Substring(2, 9);
                if (!synSetID.Equals(lastSynSetID))
                {
                    AddInternal(synset, synsetSize);
                    synsetSize = 0;
                }

                synset = ArrayUtil.Grow(synset, synsetSize + 1);
                synset[synsetSize] = ParseSynonym(line, new CharsRefBuilder());
                synsetSize++;
                lastSynSetID = synSetID;
            }

            // final synset in the file
            AddInternal(synset, synsetSize);
        }
        catch (ArgumentException e)
        {
            ParseException ex = new ParseException("Invalid synonym rule at line " + br.GetLineNumber(), 0);
            ex.InitCause(e);
            throw ex;
        }
        finally
        {
            br.Dispose();
        }
    }

    private CharsRef ParseSynonym(string line, CharsRefBuilder reuse)
    {
        if (reuse == null)
        {
            reuse = new CharsRefBuilder();
        }

        int start = line.IndexOf('\'') + 1;
        int end = line.LastIndexOf('\'');
        string text = line.Substring(start, end - start).Replace("''", "'");
        return Analyze(text, reuse);
    }

    private void AddInternal(CharsRef[] synset, int size)
    {
        if (size <= 1)
        {
            // nothing to do
            return;
        }

        if (expand)
        {
            for (int i = 0; i < size; i++)
            {
                for (int j = 0; j < size; j++)
                {
                    if (i != j)
                    {
                        Add(synset[i], synset[j], true);
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < size; i++)
            {
                Add(synset[i], synset[0], false);
            }
        }
    }
}