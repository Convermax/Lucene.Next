using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.RandomizedTest;

namespace Lucene.Documents;

public class TestPerFieldConsistency : LuceneTestCase
{
    private static Lucene.Documents.Field RandomIndexedField(Random random, string fieldName)
    {
        FieldType fieldType = new FieldType();
        IndexOptions indexOptions = RandomPicks.RandomFrom(random, Enum.GetValues<IndexOptions>());
        while (indexOptions == IndexOptions.NONE)
        {
            indexOptions = RandomPicks.RandomFrom(random, Enum.GetValues<IndexOptions>());
        }

        fieldType.SetIndexOptions(indexOptions);
        fieldType.SetStoreTermVectors(random.NextBoolean());
        if (fieldType.StoreTermVectors)
        {
            fieldType.SetStoreTermVectorPositions(random.NextBoolean());
            if (fieldType.StoreTermVectorPositions)
            {
                fieldType.SetStoreTermVectorPayloads(random.NextBoolean());
                fieldType.SetStoreTermVectorOffsets(random.NextBoolean());
            }
        }

        fieldType.SetOmitNorms(random.NextBoolean());
        fieldType.SetStored(random.NextBoolean());
        fieldType.Freeze();
        return new Lucene.Documents.Field(fieldName, "randomValue", fieldType);
    }

    private static Lucene.Documents.Field RandomPointField(Random random, string fieldName)
    {
        switch (random.NextInt(4))
        {
            case 0:
                return new LongPoint(fieldName, RandomLong());
            case 1:
                return new IntPoint(fieldName, RandomInt());
            case 2:
                return new DoublePoint(fieldName, RandomDouble());
            default:
                return new FloatPoint(fieldName, RandomFloat());
                break;
        }
    }

    private static Lucene.Documents.Field RandomDocValuesField(Random random, string fieldName)
    {
        switch (random.NextInt(4))
        {
            case 0:
                return new BinaryDocValuesField(fieldName, new BytesRef("randomValue"));
            case 1:
                return new NumericDocValuesField(fieldName, RandomLong());
            case 2:
                return new DoubleDocValuesField(fieldName, RandomDouble());
            default:
                return new SortedSetDocValuesField(fieldName, new BytesRef("randomValue"));
                break;
        }
    }

    private static Lucene.Documents.Field RandomKnnVectorField(Random random, string fieldName)
    {
        VectorSimilarityFunction similarityFunction = RandomPicks.RandomFrom(random, Enum.GetValues<VectorSimilarityFunction>());
        float[] values = new float[RandomIntBetween(1, 10)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = RandomFloat();
        }

        return new KnnFloatVectorField(fieldName, values, similarityFunction);
    }

    private static Lucene.Documents.Field[] RandomFieldsWithTheSameName(string fieldName)
    {
        Lucene.Documents.Field textField = RandomIndexedField(Random(), fieldName);
        Lucene.Documents.Field docValuesField = RandomDocValuesField(Random(), fieldName);
        Lucene.Documents.Field pointField = RandomPointField(Random(), fieldName);
        Lucene.Documents.Field vectorField = RandomKnnVectorField(Random(), fieldName);
        return new Lucene.Documents.Field[]
        {
            textField,
            docValuesField,
            pointField,
            vectorField
        };
    }

    private static void DoTestDocWithMissingSchemaOptionsThrowsError(Lucene.Documents.Field[] fields, int missing, Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        for (int i = 0; i < fields.Length; i++)
        {
            if (i != missing)
            {
                doc.Add(fields[i]);
            }
        }

        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    private static void DoTestDocWithExtraSchemaOptionsThrowsError(Lucene.Documents.Field existing, Lucene.Documents.Field extra, Lucene.Index.IndexWriter writer, string errorMsg)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(existing);
        doc.Add(extra);
        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    public virtual void TestDocWithMissingSchemaOptionsThrowsError()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Documents.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Lucene.Documents.Document doc0 = new Lucene.Documents.Document();
            foreach (Lucene.Documents.Field field in fields)
            {
                doc0.Add(field);
            }

            writer.AddDocument(doc0);
            // the same segment: indexing a doc with a missing field throws error
            int numNotIndexedDocs = 0;
            for (int missingFieldIdx = 0; missingFieldIdx < fields.Length; missingFieldIdx++)
            {
                numNotIndexedDocs++;
                DoTestDocWithMissingSchemaOptionsThrowsError(fields, missingFieldIdx, writer, "Inconsistency of field data structures across documents for field [myfield] of doc [" + numNotIndexedDocs + "].");
            }

            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(1, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[0].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[0].Reader().NumDeletedDocs());
            }

            // diff segment, same index: indexing a doc with a missing field throws error
            numNotIndexedDocs = 0;
            for (int missingFieldIdx = 0; missingFieldIdx < fields.Length; missingFieldIdx++)
            {
                numNotIndexedDocs++;
                DoTestDocWithMissingSchemaOptionsThrowsError(fields, missingFieldIdx, writer, "cannot change field \"myfield\" from ");
            }

            // add document with correct data structures
            writer.AddDocument(doc0);
            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[1].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[1].Reader().NumDeletedDocs());
            }
        }
    }

    public virtual void TestDocWithExtraSchemaOptionsThrowsError()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Documents.Field[] fields = RandomFieldsWithTheSameName("myfield");
            Lucene.Documents.Document doc0 = new Lucene.Documents.Document();
            int existingFieldIdx = RandomIntBetween(0, fields.Length - 1);
            doc0.Add(fields[existingFieldIdx]);
            writer.AddDocument(doc0);
            // the same segment: indexing a field with extra field indexing options returns error
            int numNotIndexedDocs = 0;
            for (int extraFieldIndex = 0; extraFieldIndex < fields.Length; extraFieldIndex++)
            {
                if (extraFieldIndex == existingFieldIdx)
                    continue;
                numNotIndexedDocs++;
                DoTestDocWithExtraSchemaOptionsThrowsError(fields[existingFieldIdx], fields[extraFieldIndex], writer, "Inconsistency of field data structures across documents for field [myfield] of doc [" + numNotIndexedDocs + "].");
            }

            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(1, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[0].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[0].Reader().NumDeletedDocs());
            }

            // diff segment, same index: indexing a field with extra field indexing options returns error
            numNotIndexedDocs = 0;
            for (int extraFieldIndex = 0; extraFieldIndex < fields.Length; extraFieldIndex++)
            {
                if (extraFieldIndex == existingFieldIdx)
                    continue;
                numNotIndexedDocs++;
                DoTestDocWithExtraSchemaOptionsThrowsError(fields[existingFieldIdx], fields[extraFieldIndex], writer, "cannot change field \"myfield\" from ");
            }

            // add document with correct data structures
            writer.AddDocument(doc0);
            writer.Flush();
            using (IndexReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(1, reader.Leaves()[1].Reader().NumDocs());
                AssertEquals(numNotIndexedDocs, reader.Leaves()[1].Reader().NumDeletedDocs());
            }
        }
    }
}
