using Org.Apache.Lucene.Tests.Search.Similarities;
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

namespace Org.Apache.Lucene.Search.Similarities;
public abstract class BasicModelTestCase : BaseSimilarityTestCase
{
    protected override Similarity GetSimilarity(Random random)
    {
        AfterEffect afterEffect;
        switch (random.NextInt(2))
        {
            case 0:
                afterEffect = new AfterEffectL();
                break;
            default:
                afterEffect = new AfterEffectB();
                break;
        }

        // normalization hyper-parameter c
        float c;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                c = 0;
                break;
            case 1:
                // tiny value
                c = float.MinValue;
                break;
            case 2:
                // maximum value
                // we just limit the test to "reasonable" c values but don't enforce this anywhere.
                c = int.MaxValue;
                break;
            default:
                // random value
                c = int.MaxValue * random.NextFloat();
                break;
        }

        // normalization hyper-parameter z
        float z;
        switch (random.NextInt(3))
        {
            case 0:
                // minimum value
                z = float.MinValue;
                break;
            case 1:
                // maximum value
                z = Math.NextDown(0.5F);
                break;
            default:
                // random value
                float zcand = random.NextFloat() / 2;
                if (zcand == 0F)
                {
                    // nextFloat returns 0 inclusive, we have to avoid it.
                    z = Math.NextUp(zcand);
                }
                else
                {
                    z = zcand;
                }

                break;
        }

        // dirichlet parameter mu
        float mu;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                mu = 0;
                break;
            case 1:
                // tiny value
                mu = float.MinValue;
                break;
            case 2:
                // maximum value
                // we just limit the test to "reasonable" mu values but don't enforce this anywhere.
                mu = int.MaxValue;
                break;
            default:
                // random value
                mu = int.MaxValue * random.NextFloat();
                break;
        }

        Normalization normalization;
        switch (random.NextInt(5))
        {
            case 0:
                normalization = new Normalization.NoNormalization();
                break;
            case 1:
                normalization = new NormalizationH1(c);
                break;
            case 2:
                normalization = new NormalizationH2(c);
                break;
            case 3:
                normalization = new NormalizationH3(mu);
                break;
            default:
                normalization = new NormalizationZ(z);
                break;
        }

        return new DFRSimilarity(GetBasicModel(), afterEffect, normalization);
    }

    /// <summary>
    /// return BasicModel under test
    /// </summary>
    protected abstract BasicModel GetBasicModel();
}