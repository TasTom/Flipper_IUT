using System;
using System.Reflection;
using NUnit.Framework;

public sealed class OnlineScoresTests
{
    private static readonly Type ScoresType =
        Type.GetType("OnlineScores, Assembly-CSharp", throwOnError: true);

    private static readonly MethodInfo ValidInitialsMethod =
        ScoresType.GetMethod("ValidInitials", BindingFlags.Static | BindingFlags.NonPublic);

    private static readonly MethodInfo SanitizeInitialsMethod =
        ScoresType.GetMethod("SanitizeInitials", BindingFlags.Static | BindingFlags.NonPublic);

    [TestCase("ABC")]
    [TestCase("XYZ")]
    [TestCase("QRS")]
    public void InitialsValidesAcceptees(string initials)
        => Assert.IsTrue(ValidInitials(initials));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("AB")]
    [TestCase("ABCD")]
    [TestCase("abc")]
    [TestCase("A1C")]
    [TestCase("A C")]
    [TestCase("ÉAC")]
    public void FormatsInvalidesRefuses(string initials)
        => Assert.IsFalse(ValidInitials(initials));

    [TestCase("CON")]
    [TestCase("FDP")]
    [TestCase("SUC")]
    [TestCase("XXX")]
    public void PseudosBloquesRefuses(string initials)
        => Assert.IsFalse(ValidInitials(initials));

    [Test]
    public void AncienPseudoInsultantEstMasque()
    {
        Assert.AreEqual("XXX", SanitizeInitials("CON"));
        Assert.AreEqual("XXX", SanitizeInitials(null));
        Assert.AreEqual("ABC", SanitizeInitials("ABC"));
    }

    private static bool ValidInitials(string initials)
        => (bool)ValidInitialsMethod.Invoke(null, new object[] { initials });

    private static string SanitizeInitials(string initials)
        => (string)SanitizeInitialsMethod.Invoke(null, new object[] { initials });
}
