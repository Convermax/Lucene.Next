using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.RandomizedTest;

namespace Lucene.Documents;

public class TestPerFieldConsistency : LuceneTestCase
{
    private static Field RandomIndexedField(Random random, string fieldName)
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
        return new Field(fieldName, "randomValue", fieldType);
    }

    private static Field RandomPointField(Random random, string fieldName)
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

    private static Field RandomDocValuesField(Random random, string fieldName)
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

    private static Field RandomKnnVectorField(Random random, string fieldName)
    {
        VectorSimilarityFunction similarityFunction = RandomPicks.RandomFrom(random, Enum.GetValues<VectorSimilarityFunction>());
        float[] values = new float[RandomIntBetween(1, 10)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = RandomFloat();
        }

        return new KnnFloatVectorField(fieldName, values, similarityFunction);
    }

    private static Field[] RandomFieldsWithTheSameName(string fieldName)
    {
        Field textField = RandomIndexedField(Random(), fieldName);
        Field docValuesField = RandomDocValuesField(Random(), fieldName);
        Field pointField = RandomPointField(Random(), fieldName);
        Field vectorField = RandomKnnVectorField(Random(), fieldName);
        return new Field[]
        {
            textField,
            docValuesField,
            pointField,
            vectorField
        };
    }

    private static void DoTestDocWithMissingSchemaOptionsThrowsError(Field[] fields, int missing, IndexWriter writer, string errorMsg)
    {
        Document doc = new Document();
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

    private static void DoTestDocWithExtraSchemaOptionsThrowsError(Field existing, Field extra, IndexWriter writer, string errorMsg)
    {
        Document doc = new Document();
        doc.Add(existing);
        doc.Add(extra);
        ArgumentException exception = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => writer.AddDocument(doc)));
        AssertTrue("'" + errorMsg + "' not found in '" + exception.GetMessage() + "'", exception.GetMessage().Contains(errorMsg));
    }

    public virtual void TestDocWithMissingSchemaOptionsThrowsError()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Field[] fields = RandomFieldsWithTheSameName("myfield");
            Document doc0 = new Document();
            foreach (Field field in fields)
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
        using (Directory dir = NewDirectory())
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Field[] fields = RandomFieldsWithTheSameName("myfield");
            Document doc0 = new Document();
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
