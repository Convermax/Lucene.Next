using Lucene.Index;
using Lucene.Util;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// Word2VecModel is a class representing the parsed Word2Vec model containing the vectors for each
/// word in dictionary
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        this.word2Vec.Add(modelEntry.term);
    }

    public override float[] VectorValue(int targetOrd)
    {
        return termsAndVectors[targetOrd].vector;
    }

    public virtual float[] VectorValue(BytesRef term)
    {
        int termOrd = this.word2Vec.Find(term);
        if (termOrd < 0)
            return null;
        TermAndVector entry = this.termsAndVectors[termOrd];
        return (entry == null) ? null : entry.vector;
    }

    public virtual BytesRef TermValue(int targetOrd)
    {
        return termsAndVectors[targetOrd].term;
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
