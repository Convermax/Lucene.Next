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

namespace Lucene.Queries.Payloads;
public class MinPayloadFunction : PayloadFunction
{
    public override float CurrentScore(int docId, string field, int start, int end, int numPayloadsSeen, float currentScore, float currentPayloadScore)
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

    public override float DocScore(int docId, string field, int numPayloadsSeen, float payloadScore)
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