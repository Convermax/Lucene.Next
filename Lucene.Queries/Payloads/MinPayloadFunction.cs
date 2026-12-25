namespace Lucene.Queries.Payloads;

/// <summary>
/// Calculates the minimum payload seen
/// </summary>
public class MinPayloadFunction : PayloadFunction
{
    public override float GetCurrentScore(int docId, string field, int start, int end, int numPayloadsSeen, float currentScore, float currentPayloadScore)
    {
        if (numPayloadsSeen == 0)
        {
            return currentPayloadScore;
        }
        else
        {
            return Math.Min(currentPayloadScore, currentScore);
        }
    }

    public override float GetDocScore(int docId, string field, int numPayloadsSeen, float payloadScore)
    {
        return numPayloadsSeen > 0 ? payloadScore : 1;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + this.GetType().GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (obj == null)
        {
            return false;
        }

        if (GetType() != obj.GetType())
        {
            return false;
        }

        return true;
    }
}
