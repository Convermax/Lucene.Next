namespace Lucene.Analysis.Hunspell;

public class TestCaseSensitive : StemmerTestBase
{
    public TestCaseSensitive()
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
