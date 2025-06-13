using Lucene.Index;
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

namespace Lucene.Analysis.Synonym.Word2vec;
public class Word2VecModel : FloatVectorValues
{
    private readonly int dictionarySize;
    private readonly int vectorDimension;
    private readonly TermAndVector[] termsAndVectors;
    private readonly BytesRefHash word2Vec;
    private int loadedCount = 0;
    public Word2VecModel(int dictionarySize, int vectorDimension)
    {
        this.dictionarySize = dictionarySize;
        this.vectorDimension = vectorDimension;
        this.termsAndVectors = new TermAndVector[dictionarySize];
        this.word2Vec = new BytesRefHash();
    }

    private Word2VecModel(int dictionarySize, int vectorDimension, TermAndVector[] termsAndVectors, BytesRefHash word2Vec)
    {
        this.dictionarySize = dictionarySize;
        this.vectorDimension = vectorDimension;
        this.termsAndVectors = termsAndVectors;
        this.word2Vec = word2Vec;
    }

    public virtual void AddTermAndVector(TermAndVector modelEntry)
    {
        modelEntry = modelEntry.NormalizeVector();
        this.termsAndVectors[loadedCount++] = modelEntry;
        this.word2Vec.Add(modelEntry.Term());
    }

    public override float[] VectorValue(int targetOrd)
    {
        return termsAndVectors[targetOrd].Vector();
    }

    public virtual float[] VectorValue(BytesRef term)
    {
        int termOrd = this.word2Vec.Find(term);
        if (termOrd < 0)
            return null;
        TermAndVector entry = this.termsAndVectors[termOrd];
        return (entry == null) ? null : entry.Vector();
    }

    public virtual BytesRef TermValue(int targetOrd)
    {
        return termsAndVectors[targetOrd].Term();
    }

    public override int Dimension()
    {
        return vectorDimension;
    }

    public override int Size()
    {
        return dictionarySize;
    }

    public override Word2VecModel Copy()
    {
        return new Word2VecModel(this.dictionarySize, this.vectorDimension, this.termsAndVectors, this.word2Vec);
    }
}