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

namespace Lucene.Analysis.Hunspell;
public class TestCaseSensitive : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("casesensitive.aff", "casesensitive.dic");
    }

    public virtual void TestAllPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("drinkS", "drink");
        AssertStemsTo("gooddrinks", "drink");
        AssertStemsTo("Gooddrinks", "drink", "drink");
        AssertStemsTo("GOODdrinks", "drink");
        AssertStemsTo("gooddrinkS", "drink");
        AssertStemsTo("GooddrinkS", "drink");
        AssertStemsTo("gooddrink", "drink");
        AssertStemsTo("Gooddrink", "drink", "drink");
        AssertStemsTo("GOODdrink", "drink");
        AssertStemsTo("Drink", "drink", "Drink");
        AssertStemsTo("Drinks", "drink", "Drink");
        AssertStemsTo("DrinkS", "Drink");
        AssertStemsTo("goodDrinks", "Drink");
        AssertStemsTo("GoodDrinks", "Drink");
        AssertStemsTo("GOODDrinks", "Drink");
        AssertStemsTo("goodDrinkS", "Drink");
        AssertStemsTo("GoodDrinkS", "Drink");
        AssertStemsTo("GOODDrinkS", "Drink");
        AssertStemsTo("goodDrink", "Drink");
        AssertStemsTo("GoodDrink", "Drink");
        AssertStemsTo("GOODDrink", "Drink");
        AssertStemsTo("DRINK", "DRINK", "drink", "Drink");
        AssertStemsTo("DRINKs", "DRINK");
        AssertStemsTo("DRINKS", "DRINK", "drink", "Drink");
        AssertStemsTo("goodDRINKs", "DRINK");
        AssertStemsTo("GoodDRINKs", "DRINK");
        AssertStemsTo("GOODDRINKs", "DRINK");
        AssertStemsTo("goodDRINKS", "DRINK");
        AssertStemsTo("GoodDRINKS", "DRINK");
        AssertStemsTo("GOODDRINKS", "DRINK", "drink", "drink");
        AssertStemsTo("goodDRINK", "DRINK");
        AssertStemsTo("GoodDRINK", "DRINK");
        AssertStemsTo("GOODDRINK", "DRINK", "drink", "drink");
    }
}