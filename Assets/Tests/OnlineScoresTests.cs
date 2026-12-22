#if UNITY_EDITOR
using NUnit.Framework;

public sealed class OnlineScoresTests
{
    [TestCase("ABC")]
    [TestCase("XYZ")]
    [TestCase("QRS")]
    public void InitialsValidesAcceptees(string initials)
        => Assert.IsTrue(OnlineScores.ValidInitials(initials));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("AB")]
    [TestCase("ABCD")]
    [TestCase("abc")]
    [TestCase("A1C")]
    [TestCase("A C")]
    [TestCase("ÉAC")]
    public void FormatsInvalidesRefuses(string initials)
        => Assert.IsFalse(OnlineScores.ValidInitials(initials));

    [TestCase("CON")]
    [TestCase("FDP")]
    [TestCase("SUC")]
    [TestCase("XXX")]
    public void PseudosBloquesRefuses(string initials)
        => Assert.IsFalse(OnlineScores.ValidInitials(initials));

    [Test]
    public void AncienPseudoInsultantEstMasque()
    {
        Assert.AreEqual(OnlineScores.MaskedInitials, OnlineScores.SanitizeInitials("CON"));
        Assert.AreEqual(OnlineScores.MaskedInitials, OnlineScores.SanitizeInitials(null));
        Assert.AreEqual("ABC", OnlineScores.SanitizeInitials("ABC"));
    }
}
#endif
