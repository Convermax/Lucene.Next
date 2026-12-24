using System.Reflection;
using J2N;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

public class TestPrefetchableFlatVectorScorer : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        ImplTestDeclaredMethodsOverridden(typeof(FlatVectorsScorer), typeof(PrefetchableFlatVectorScorer));
        ImplTestDeclaredMethodsOverridden(typeof(RandomVectorScorerSupplier), typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorerSupplier));
        ImplTestDeclaredMethodsOverridden(typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorer).GetSuperclass(), typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorer));
        ImplTestDeclaredMethodsOverridden(typeof(PrefetchableFlatVectorScorer.PrefetchableUpdatableRandomVectorScorer).GetSuperclass(), typeof(PrefetchableFlatVectorScorer.PrefetchableUpdatableRandomVectorScorer));
    }

    public virtual void TestUpdatableScorerDelegatesBulkScore()
    {
        FloatVectorValues values = FloatVectorValues.FromFloats(ListUtils.Of(new float[] { 1F }, new float[] { 2F }), 1);
        int[] bulkScoreCalls = new int[1];
        int[] scoreCalls = new int[1];
        UpdateableRandomVectorScorer @delegate = new AnonymousUpdateableRandomVectorScorer(scoreCalls, bulkScoreCalls, values);
        new PrefetchableFlatVectorScorer.PrefetchableUpdatableRandomVectorScorer(@delegate, values).BulkScore(new int[] { 0, 1 }, new float[2], 2);
        AssertEquals(1, bulkScoreCalls[0]);
        AssertEquals(0, scoreCalls[0]);
    }

    private sealed class AnonymousUpdateableRandomVectorScorer(int[] scoreCalls, int[] bulkScoreCalls, FloatVectorValues values) : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer(values), UpdateableRandomVectorScorer
    {
        public override void SetScoringOrdinal(int node)
        {
        }

        public override float Score(int node)
        {
            scoreCalls[0]++;
            return 0F;
        }

        public float BulkScore(int[] nodes, float[] scores, int numNodes)
        {
            bulkScoreCalls[0]++;
            return 0F;
        }
    }

    private void ImplTestDeclaredMethodsOverridden(Type interfaceClass, Type implClass)
    {
        foreach (MethodInfo superClassMethod in interfaceClass.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (superClassMethod.IsFinal || superClassMethod.IsStatic)
                continue;
            MethodInfo subClassMethod = implClass.GetMethod(superClassMethod.Name, BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, superClassMethod.GetParameters().Select(p => p.ParameterType).ToArray(), null);
            if (subClassMethod == null)
            {
                Fail(implClass + " needs to override '" + superClassMethod + "'");
            }
            else
            {
                AssertEquals("getReturnType() difference", superClassMethod.ReturnType, subClassMethod.ReturnType);
            }
        }
    }
}
