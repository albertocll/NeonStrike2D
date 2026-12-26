using NUnit.Framework;

public class KillComboTests
{
    private static int Kill(KillCombo combo, int times)
    {
        int multiplier = 1;
        for (int i = 0; i < times; i++) multiplier = combo.RegisterKill();
        return multiplier;
    }

    [TestCase(1, 1)]
    [TestCase(4, 1)]
    [TestCase(5, 2)]
    [TestCase(11, 2)]
    [TestCase(12, 3)]
    [TestCase(200, 3)]
    public void RegisterKill_MultipliesByStreak(int kills, int expected) =>
        Assert.AreEqual(expected, Kill(new KillCombo(), kills));

    [Test]
    public void Tick_BreaksTheComboOnlyAfterTheWindow()
    {
        var combo = new KillCombo();
        Kill(combo, 5);

        Assert.IsFalse(combo.Tick(KillCombo.Window - 0.1f));
        Assert.AreEqual(2, combo.Multiplier);
        Assert.IsTrue(combo.Tick(0.2f));
        Assert.AreEqual(1, combo.Multiplier);
        Assert.IsFalse(combo.Tick(1f));
    }

    [Test]
    public void Break_StartsAgainFromZero()
    {
        var combo = new KillCombo();
        Kill(combo, 12);
        combo.Break();
        Assert.AreEqual(1, combo.RegisterKill());
        Assert.AreEqual(1, combo.Kills);
    }

    [TestCase(0, 100, 0)]
    [TestCase(500, 501, 0)]
    [TestCase(500, 500, 1)]
    [TestCase(500, 380, 121)]
    public void PersonalBest_MissingPoints(int best, int score, int expected) =>
        Assert.AreEqual(expected, PersonalBest.MissingFor(best, score));
}
