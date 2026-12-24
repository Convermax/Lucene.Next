using J2N;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestHnswQueueSaturationCollector : LuceneTestCase
{
    public virtual void TestDelegate()
    {
        Random random = Random();
        int numDocs = 100;
        int k = random.NextInt(1, 10);
        KnnCollector @delegate = new TopKnnCollector(k, numDocs);
        HnswQueueSaturationCollector queueSaturationCollector = new HnswQueueSaturationCollector(@delegate, 1, int.MaxValue);
        for (int i = 0; i < random.NextInt(numDocs); i++)
        {
            queueSaturationCollector.Collect(random.NextInt(numDocs), random.NextFloat(1.0F));
        }

        AssertEquals(@delegate.K(), queueSaturationCollector.K());
        AssertEquals(@delegate.VisitedCount(), queueSaturationCollector.VisitedCount());
        AssertEquals(@delegate.VisitLimit(), queueSaturationCollector.VisitLimit());
        AssertEquals(@delegate.MinCompetitiveSimilarity(), queueSaturationCollector.MinCompetitiveSimilarity(), 1E-3);
    }

    public virtual void TestEarlyExpectedExit()
    {
        int numDocs = 1000;
        int k = 10;
        KnnCollector @delegate = new TopKnnCollector(k, numDocs);
        HnswQueueSaturationCollector queueSaturationCollector = new HnswQueueSaturationCollector(@delegate, 0.9, 10);
        for (int i = 0; i < numDocs; i++)
        {
            queueSaturationCollector.Collect(i, 1.0F - i * 1E-3F);
            if (i % 10 == 0)
            {
                queueSaturationCollector.NextCandidate();
            }

            if (queueSaturationCollector.EarlyTerminated())
            {
                AssertEquals(120, i);
                break;
            }
        }
    }

    public virtual void TestDelegateVsSaturateEarlyExit()
    {
        Random random = Random();
        int numDocs = 10000;
        int k = random.NextInt(1, 100);
        KnnCollector @delegate = new TopKnnCollector(k, numDocs);
        HnswQueueSaturationCollector queueSaturationCollector = new HnswQueueSaturationCollector(@delegate, 0.5, 1);
        for (int i = 0; i < random.NextInt(numDocs); i++)
        {
            queueSaturationCollector.Collect(random.NextInt(numDocs), random.NextFloat(1.0F));
            if (i % 10 == 0)
            {
                queueSaturationCollector.NextCandidate();
            }

            bool earlyTerminatedSaturation = queueSaturationCollector.EarlyTerminated();
            bool earlyTerminatedDelegate = @delegate.EarlyTerminated();
            AssertTrue(earlyTerminatedSaturation || !earlyTerminatedDelegate);
        }
    }

    public virtual void TestEarlyExitRelationOnSaturation()
    {
        Random random = Random();
        int numDocs = 10000;
        int k = random.NextInt(1, 100);
        KnnCollector @delegate = new TopKnnCollector(k, random.NextInt(1, numDocs));
        HnswQueueSaturationCollector queueSaturationCollector = new HnswQueueSaturationCollector(@delegate, 0.5, 1);
        for (int i = 0; i < random.NextInt(numDocs); i++)
        {
            queueSaturationCollector.Collect(random.NextInt(numDocs), random.NextFloat(1.0F));
            if (i % 10 == 0)
            {
                queueSaturationCollector.NextCandidate();
            }

            if (queueSaturationCollector.EarlyTerminated())
            {
                TopDocs topDocs = queueSaturationCollector.TopDocs();
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.relation);
                break;
            }
        }
    }

    public virtual void TestEarlyExitRelationOnExhaustedVisitLimit()
    {
        Random random = Random();
        int k = random.NextInt(1, 100);
        int visitLimit = random.NextInt(1, 100);
        KnnCollector @delegate = new TopKnnCollector(k, visitLimit);
        HnswQueueSaturationCollector queueSaturationCollector = new HnswQueueSaturationCollector(@delegate, 0.5, 1);
        for (int i = 0; i < k; i++)
        {
            queueSaturationCollector.Collect(i, random.NextFloat(1.0F));
        }

        queueSaturationCollector.NextCandidate();
        queueSaturationCollector.NextCandidate();
        queueSaturationCollector.NextCandidate();
        queueSaturationCollector.IncVisitedCount(visitLimit);

        AssertTrue(@delegate.EarlyTerminated());
        AssertTrue(queueSaturationCollector.EarlyTerminated());
        TopDocs topDocs = queueSaturationCollector.TopDocs();
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
    }
}
