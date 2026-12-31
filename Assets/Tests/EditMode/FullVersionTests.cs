using NUnit.Framework;

public class FullVersionTests
{
    [TestCase("Violet", false, true)]
    [TestCase("Cyrus", false, false)]
    [TestCase("Nyx", false, false)]
    [TestCase("Atlas", false, false)]
    [TestCase("Violet", true, true)]
    [TestCase("Atlas", true, true)]
    public void CanPlay_OnlyVioletIsFree(string character, bool owned, bool expected) =>
        Assert.AreEqual(expected, FullVersion.CanPlay(character, owned));

    [TestCase("full.buy")]
    [TestCase("full.note")]
    [TestCase("full.connecting")]
    [TestCase("full.buying")]
    [TestCase("full.pending")]
    [TestCase("full.retry")]
    [TestCase("full.androidOnly")]
    public void Texts_ExistInBothLanguages(string key)
    {
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var spanish));
        Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var english));
        Assert.IsNotEmpty(spanish);
        Assert.IsNotEmpty(english);
    }
}
