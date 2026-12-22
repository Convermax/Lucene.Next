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

namespace Lucene.Tests.Util;
public sealed class CustomMethodOrderer : MethodOrderer
{
    public void OrderMethods(MethodOrdererContext context)
    {
        var seed = SeedChain.Parse(context.GetConfigurationParameter(SysProps.TESTS_SEED.propertyKey).OrElse(new Seed(Hashing.Hash(context.GetTestClass().GetName())).ToString())).Seeds()[0].Value();
        Collections.Shuffle(context.GetMethodDescriptors(), new Xoroshiro128PlusRandom(seed));
    }

    public Optional<ExecutionMode> GetDefaultExecutionMode()
    {
        return Optional<ExecutionMode>.Of(ExecutionMode.SAME_THREAD);
    }
}