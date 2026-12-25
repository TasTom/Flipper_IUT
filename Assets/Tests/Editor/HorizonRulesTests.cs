using System.Collections.Generic;
using NUnit.Framework;

/// <summary>Règles de « Galaxie — Horizon » jouées sans table.</summary>
public sealed class HorizonRulesTests
{
    private HorizonRules rules;
    private long score;
    private int extraBalls;
    private readonly List<(HorizonMultiball, int)> multiballs = new List<(HorizonMultiball, int)>();

    [SetUp]
    public void Begin()
    {
        rules = new HorizonRules(); score = 0; extraBalls = 0; multiballs.Clear();
        rules.Scored += (p, _) => score += p;
        rules.ExtraBall += () => extraBalls++;
        rules.MultiballStarted += (k, n) => multiballs.Add((k, n));
        rules.NewGame(); rules.NewBall();
    }

    private float now;
    private void Shoot(params HorizonShot[] shots) { foreach (var s in shots) rules.Shot(s, now += 10f); }

    private void Win(HorizonMission mission)
    {
        for (int i = 0; i < 5 && rules.NextMission != mission; i++) rules.Asteroid();
        Assert.AreEqual(mission, rules.NextMission);
        Shoot(HorizonShot.Wormhole);
        Assert.AreEqual(mission, rules.Mission);
        switch (mission)
        {
            case HorizonMission.Mercure: Shoot(HorizonShot.Comet, HorizonShot.Station, HorizonShot.Comet, HorizonShot.Station); break;
            case HorizonMission.Venus: Shoot(HorizonShot.OrbitLeft, HorizonShot.OrbitRight, HorizonShot.OrbitLeft); for (int i = 0; i < 3; i++) rules.Spin(); break;
            case HorizonMission.Mars: for (int i = 0; i < 10; i++) rules.Asteroid(); Shoot(HorizonShot.Station); break;
            case HorizonMission.Jupiter: Shoot(HorizonShot.LoopLeft, HorizonShot.LoopRight, HorizonShot.LoopLeft, HorizonShot.LoopLeft); break;
            case HorizonMission.Saturne: now += 1; for (int i = 0; i < 8; i++) rules.Shot((HorizonShot)i, now += 1f); break;
        }
        Assert.IsTrue(rules.PlanetDone((int)mission), mission + " devrait être conquise");
    }

    [Test]
    public void FiveMissionsLeadToBigBang()
    {
        Win(HorizonMission.Mercure); Win(HorizonMission.Venus); Win(HorizonMission.Jupiter);
        Assert.IsTrue(rules.ExtraBallLit);
        Win(HorizonMission.Mars); Win(HorizonMission.Saturne);
        Assert.AreEqual(1, extraBalls, "la bille bonus se prend au trou de ver");
        Assert.IsTrue(rules.BigBangReady);
        Shoot(HorizonShot.Wormhole);
        CollectionAssert.Contains(multiballs, (HorizonMultiball.BigBang, 4));
        for (int i = 0; i < 8; i++) Assert.AreEqual(HorizonLamp.Jackpot, rules.Lamp((HorizonShot)i));
        rules.EndMultiball();
        Assert.AreEqual(0, rules.PlanetsDone);
        Assert.AreEqual(HorizonMission.Mercure, rules.NextMission);
    }

    [Test]
    public void MercuryRefusesTheSameRampTwice()
    {
        Shoot(HorizonShot.Wormhole, HorizonShot.Comet, HorizonShot.Comet);
        Assert.AreEqual(1, rules.Progress);
        Assert.AreEqual(HorizonLamp.Mission, rules.Lamp(HorizonShot.Station));
    }

    [Test]
    public void MissionTimesOutAndCanBeRetried()
    {
        Shoot(HorizonShot.Wormhole);
        rules.Tick(now + HorizonRules.MissionSeconds + 1f);
        Assert.AreEqual(HorizonMission.None, rules.Mission);
        Assert.IsFalse(rules.PlanetDone(0));
        Assert.AreNotEqual(HorizonMission.None, rules.NextMission);
    }

    [Test]
    public void ThreeDockedBallsStartAmarrage()
    {
        Assert.IsFalse(rules.TryLock(), "la Station est fermée au départ");
        for (int i = 0; i < 3; i++) { Shoot(HorizonShot.Comet, HorizonShot.Station); Assert.IsTrue(rules.TryLock()); }
        CollectionAssert.AreEqual(new[] { (HorizonMultiball.Amarrage, 3) }, multiballs);
        long before = score;
        Shoot(HorizonShot.Comet, HorizonShot.Station, HorizonShot.Comet);
        Assert.AreEqual(HorizonLamp.Super, rules.Lamp(HorizonShot.BlackHole));
        Shoot(HorizonShot.BlackHole);
        Assert.Greater(score - before, 400000);
    }

    [Test]
    public void ShieldProtectsTheHoleAndTwoCapturesOpenTheSingularity()
    {
        bool opened = false; rules.ShieldOpened += () => opened = true;
        rules.ShieldHit(0); rules.ShieldHit(0); rules.ShieldHit(1);
        Assert.IsFalse(opened);
        rules.ShieldHit(2);
        Assert.IsTrue(opened && rules.ShieldDown);
        Shoot(HorizonShot.BlackHole);
        Assert.IsFalse(rules.ShieldDown, "le bouclier se referme après la capture");
        Shoot(HorizonShot.BlackHole);
        CollectionAssert.AreEqual(new[] { (HorizonMultiball.Singularite, 3) }, multiballs);
    }

    [Test]
    public void LanesRaiseTheBonusAndRotateWithTheFlippers()
    {
        rules.FrondeCaught();
        Assert.IsFalse(rules.FrondeLit);
        rules.Lane(0); rules.RotateLanes(true); rules.Lane(0); rules.Lane(2);
        Assert.AreEqual(2, rules.Multiplier);
        Assert.IsTrue(rules.FrondeLit);
    }

    [Test]
    public void KickbackWorksOnceThenNeedsBothInlanes()
    {
        Assert.IsTrue(rules.TryKickback());
        Assert.IsFalse(rules.TryKickback());
        rules.Inlane(true); rules.Inlane(true);
        Assert.IsFalse(rules.KickbackLit);
        rules.Inlane(false);
        Assert.IsTrue(rules.TryKickback());
    }

    [Test]
    public void SkillShotPaysOnlyInTheLitLane()
    {
        rules.Launched(now); long before = score;
        rules.Lane((rules.SkillLane + 1) % 3);
        Assert.Less(score - before, 5000);
        rules.NewBall(); rules.Launched(now); before = score;
        rules.Lane(rules.SkillLane);
        Assert.GreaterOrEqual(score - before, 30000);
    }

    [Test]
    public void SlingOnTargetPaysMore()
    {
        rules.FrondeCaught(); rules.FrondeFired(HorizonShot.OrbitRight, now);
        long before = score;
        rules.Shot(HorizonShot.OrbitRight, now + 1f);
        Assert.Greater(score - before, 40000);
    }
}
