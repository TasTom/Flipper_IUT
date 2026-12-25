using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Les huit tirs de la table, de gauche à droite.</summary>
public enum HorizonShot { OrbitLeft, Comet, Wormhole, LoopLeft, BlackHole, LoopRight, Station, OrbitRight }

public enum HorizonMission { None = -1, Mercure, Venus, Mars, Jupiter, Saturne }

public enum HorizonMultiball { None, Amarrage, Singularite, Meteores, BigBang }

/// <summary>Ce que réclame l'insert d'un tir, du plus discret au plus précieux.</summary>
public enum HorizonLamp { Off, Ready, Mission, Fronde, Jackpot, Super }

/// <summary>
/// Règles de « Galaxie — Horizon », sans aucune dépendance à Unity : la table signale ce que fait la
/// bille, les règles répondent par des points, des messages et des ordres aux mécanismes.
/// </summary>
public sealed class HorizonRules
{
    public const int ShotCount = 8, MissionCount = 5, LocksForMultiball = 3, CapturesForMultiball = 2, MeteorHits = 30;
    public const float MissionSeconds = 75f, ComboSeconds = 6f, SkillSeconds = 10f;

    public static readonly string[] PlanetNames = { "MERCURE", "VÉNUS", "MARS", "JUPITER", "SATURNE" };

    /// <summary>(points, multipliés par le multiplicateur de bille ?)</summary>
    public event Action<int, bool> Scored;
    public event Action<string, float> Said;
    /// <summary>(type, nombre total de billes voulu en jeu)</summary>
    public event Action<HorizonMultiball, int> MultiballStarted;
    public event Action MultiballEnded;
    public event Action ExtraBall;
    public event Action<int> MultiplierRaised;
    /// <summary>Les boucliers sont tous tombés : le trou noir est ouvert.</summary>
    public event Action ShieldOpened;
    public event Action<HorizonMission, bool> MissionEnded;

    public HorizonMission Mission { get; private set; } = HorizonMission.None;
    public HorizonMission NextMission { get; private set; } = HorizonMission.Mercure;
    public HorizonMultiball Multiball { get; private set; }
    public int Progress { get; private set; }
    public int Goal { get; private set; }
    public float MissionEnds { get; private set; }
    public int Locks { get; private set; }
    public bool LockLit { get; private set; }
    public int Captures { get; private set; }
    public int Multiplier { get; private set; } = 1;
    public bool FrondeLit { get; private set; }
    public bool KickbackLit { get; private set; }
    public bool ExtraBallLit { get; private set; }
    public bool BigBangReady { get; private set; }
    public int LanesLit { get; private set; }
    public int SkillLane { get; private set; }
    public bool SkillActive { get; private set; }
    public bool ShieldDown => shield == 7;
    public int Shield => shield;
    public int Combo { get; private set; }
    public int PlanetsDone => done.Count(d => d);
    public bool PlanetDone(int planet) => done[planet];

    private readonly bool[] done = new bool[MissionCount];
    private readonly bool[] hitShots = new bool[ShotCount];
    private int shield, meteors, jackpots, loopsThisBall, shotsThisBall, inlanes;
    private bool superLit, extraBallGiven, lastRampWasComet, marsReady, anyRamp;
    private float comboEnds, skillEnds;
    private HorizonShot frondeTarget;
    private bool frondeFlying;
    private float frondeEnds;

    public void NewGame()
    {
        Array.Clear(done, 0, done.Length);
        Mission = HorizonMission.None; NextMission = HorizonMission.Mercure; Multiball = HorizonMultiball.None;
        Locks = Captures = LanesLit = shield = meteors = 0;
        LockLit = ExtraBallLit = BigBangReady = extraBallGiven = superLit = false;
    }

    public void NewBall()
    {
        if (Mission != HorizonMission.None) EndMission(false);
        Multiplier = 1; LanesLit = 0; Combo = loopsThisBall = shotsThisBall = inlanes = 0;
        FrondeLit = KickbackLit = true;
        SkillLane = (SkillLane + 1) % 3;
        SkillActive = false;
        frondeFlying = false;
    }

    /// <summary>La bille quitte le lanceur : les trois tirs d'adresse s'ouvrent.</summary>
    public void Launched(float now) { SkillActive = true; skillEnds = now + SkillSeconds; }

    /// <summary>Les boutons de flipper font tourner les couloirs allumés.</summary>
    public void RotateLanes(bool right)
    {
        if (SkillActive) SkillLane = (SkillLane + (right ? 1 : 2)) % 3;
        else LanesLit = right ? ((LanesLit << 1) | (LanesLit >> 2)) & 7 : (LanesLit >> 1) | ((LanesLit & 1) << 2);
    }

    public void Tick(float now)
    {
        if (SkillActive && now > skillEnds) SkillActive = false;
        if (Combo > 0 && now > comboEnds) Combo = 0;
        if (frondeFlying && now > frondeEnds) frondeFlying = false;
        if (Mission != HorizonMission.None && now > MissionEnds) EndMission(false);
    }

    // ------------------------------------------------------------------ tirs

    public void Shot(HorizonShot shot, float now)
    {
        shotsThisBall++;
        if (SkillActive)
        {
            if (shot == HorizonShot.Station) Bonus(75000, "TIR D'ÉLITE · STATION");
            else if (shot == HorizonShot.LoopLeft || shot == HorizonShot.LoopRight) Bonus(50000, "TIR D'ÉLITE · HORIZON");
            SkillActive = false;
        }
        Combo = now <= comboEnds ? Combo + 1 : 1;
        comboEnds = now + ComboSeconds;
        if (Combo >= 2) Bonus(2500 * Math.Min(Combo, 10), "COMBO x" + Combo, 1.2f);
        if (frondeFlying)
        {
            frondeFlying = false;
            if (shot == frondeTarget) Bonus(40000, "FRONDE PARFAITE");
        }

        bool ramp = shot == HorizonShot.Comet || shot == HorizonShot.Station;
        bool loop = shot == HorizonShot.LoopLeft || shot == HorizonShot.LoopRight;
        Points(ramp ? 3000 : loop ? 2500 : 1500);
        if (loop) loopsThisBall++;

        if (Multiball != HorizonMultiball.None) { MultiballShot(shot); return; }
        AdvanceMission(shot, now);
        if (Multiball != HorizonMultiball.None) return;
        switch (shot)
        {
            case HorizonShot.Comet when !LockLit:
                LockLit = true; Say("STATION OUVERTE · AMARREZ-VOUS", 2f); break;
            case HorizonShot.BlackHole: Captured(); break;
            case HorizonShot.Wormhole: Wormhole(now); break;
        }
    }

    /// <summary>Vrai si la bille montée à la Station doit y rester amarrée.</summary>
    public bool TryLock()
    {
        if (!LockLit || Multiball != HorizonMultiball.None) return false;
        LockLit = false;
        Locks++;
        Bonus(10000, "BILLE " + Locks + " AMARRÉE", 2f);
        if (Locks < LocksForMultiball) return true;
        Locks = 0;
        StartMultiball(HorizonMultiball.Amarrage, 3, "AMARRAGE · MULTIBALL 3 BILLES");
        return true;
    }

    private void Captured()
    {
        Captures++;
        shield = 0;
        if (Captures >= CapturesForMultiball)
        {
            Captures = 0;
            StartMultiball(HorizonMultiball.Singularite, 3, "SINGULARITÉ · MULTIBALL 3 BILLES");
        }
        else Bonus(20000, "AVALÉE ! JET VERS LE FLIPPER DU HAUT", 2.2f);
    }

    private void Wormhole(float now)
    {
        if (ExtraBallLit)
        {
            ExtraBallLit = false; extraBallGiven = true;
            ExtraBall?.Invoke();
        }
        if (BigBangReady)
        {
            BigBangReady = false;
            StartMultiball(HorizonMultiball.BigBang, 4, "ALIGNEMENT · BIG BANG");
        }
        else if (meteors >= MeteorHits)
        {
            meteors = 0;
            StartMultiball(HorizonMultiball.Meteores, 2, "PLUIE DE MÉTÉORES · 2 BILLES");
        }
        else if (Mission == HorizonMission.None) StartMission(now);
        else { MissionEnds += 15f; Say("+15 SECONDES", 1.5f); }
    }

    // ------------------------------------------------------------------ missions

    private void StartMission(float now)
    {
        Mission = NextMission;
        Progress = 0; anyRamp = true; marsReady = false;
        Array.Clear(hitShots, 0, hitShots.Length);
        Goal = Mission switch { HorizonMission.Mercure => 4, HorizonMission.Venus => 12, HorizonMission.Mars => 10,
                                HorizonMission.Jupiter => 4, _ => ShotCount };
        MissionEnds = now + MissionSeconds;
        Say(PlanetNames[(int)Mission] + " · " + Objective(), 3f);
    }

    private void AdvanceMission(HorizonShot shot, float now)
    {
        switch (Mission)
        {
            case HorizonMission.Mercure when shot == HorizonShot.Comet || shot == HorizonShot.Station:
                bool comet = shot == HorizonShot.Comet;
                if (!anyRamp && comet == lastRampWasComet) return;
                anyRamp = false; lastRampWasComet = comet;
                Step(1); break;
            case HorizonMission.Venus when shot == HorizonShot.OrbitLeft || shot == HorizonShot.OrbitRight: Step(3); break;
            case HorizonMission.Mars when marsReady && shot == HorizonShot.Station: EndMission(true); break;
            case HorizonMission.Jupiter when shot == HorizonShot.LoopLeft || shot == HorizonShot.LoopRight: Step(1); break;
            case HorizonMission.Saturne when !hitShots[(int)shot]: hitShots[(int)shot] = true; Step(1); break;
        }
    }

    private void Step(int amount)
    {
        Progress = Math.Min(Goal, Progress + amount);
        Points(5000);
        if (Progress < Goal) { Say(PlanetNames[(int)Mission] + "  " + Progress + " / " + Goal, 1.3f); return; }
        if (Mission == HorizonMission.Mars && !marsReady) { marsReady = true; Say("MARS · RENTREZ À LA STATION", 2.5f); return; }
        EndMission(true);
    }

    private void EndMission(bool success)
    {
        var ended = Mission;
        Mission = HorizonMission.None;
        if (success)
        {
            done[(int)ended] = true;
            Bonus(100000 + 50000 * PlanetsDone, PlanetNames[(int)ended] + " CONQUISE", 3f);
            if (PlanetsDone == 3 && !extraBallGiven) { ExtraBallLit = true; Say("BILLE BONUS AU TROU DE VER", 2.5f); }
        }
        else Say(PlanetNames[(int)ended] + " S'ÉLOIGNE", 2f);
        if (PlanetsDone == MissionCount) { BigBangReady = true; Say("ALIGNEMENT · VISEZ LE TROU DE VER", 3f); }
        else NextMission = Following(success ? ended : NextMission);
        MissionEnded?.Invoke(ended, success);
    }

    private HorizonMission Following(HorizonMission from)
    {
        for (int i = 1; i <= MissionCount; i++)
        {
            int next = ((int)from + i) % MissionCount;
            if (!done[next]) return (HorizonMission)next;
        }
        return HorizonMission.None;
    }

    // ------------------------------------------------------------------ multiballs

    private void StartMultiball(HorizonMultiball kind, int balls, string message)
    {
        if (Mission != HorizonMission.None) EndMission(false);
        Multiball = kind; jackpots = 0; superLit = false;
        Say(message, 3f);
        MultiballStarted?.Invoke(kind, balls);
    }

    private void MultiballShot(HorizonShot shot)
    {
        switch (Lamp(shot))
        {
            case HorizonLamp.Jackpot:
                jackpots++;
                Bonus(Multiball == HorizonMultiball.BigBang ? 150000 : 50000 + 10000 * Math.Min(jackpots, 10), "JACKPOT", 1.6f);
                if (jackpots % 3 == 0) { superLit = true; Say("SUPER JACKPOT ALLUMÉ", 2f); }
                break;
            case HorizonLamp.Super:
                superLit = false;
                Bonus(Multiball == HorizonMultiball.BigBang ? 1000000 : 250000, "SUPER JACKPOT", 3f);
                break;
        }
    }

    /// <summary>Appelé quand une seule bille reste en jeu.</summary>
    public void EndMultiball()
    {
        if (Multiball == HorizonMultiball.None) return;
        if (Multiball == HorizonMultiball.BigBang) { Array.Clear(done, 0, done.Length); NextMission = HorizonMission.Mercure; }
        Multiball = HorizonMultiball.None; superLit = false;
        Say("UNE BILLE EN JEU", 1.8f);
        MultiballEnded?.Invoke();
    }

    // ------------------------------------------------------------------ éléments

    public void Asteroid()
    {
        Points(Multiball == HorizonMultiball.Meteores ? 5000 : 500);
        if (Multiball == HorizonMultiball.None && meteors < MeteorHits && ++meteors == MeteorHits) Say("MÉTÉORES PRÊTS · TROU DE VER", 2.5f);
        if (Mission == HorizonMission.Mars && !marsReady) Step(1);
        else if (Mission == HorizonMission.None && NextMission != HorizonMission.None && Multiball == HorizonMultiball.None) NextMission = Following(NextMission);
    }

    public void Spin() { Points(200); if (Mission == HorizonMission.Venus) Step(1); }

    public void Sling() => Points(150);

    public void ShieldHit(int index)
    {
        if ((shield & (1 << index)) != 0) return;
        shield |= 1 << index;
        Points(1000);
        if (shield != 7) return;
        Bonus(5000, "BOUCLIER DÉTRUIT · VISEZ LE TROU NOIR", 2.2f);
        ShieldOpened?.Invoke();
    }

    public void Lane(int index)
    {
        Points(1000);
        if (SkillActive)
        {
            SkillActive = false;
            if (index == SkillLane) Bonus(30000, "TIR D'ÉLITE · COULOIR", 2f);
        }
        LanesLit |= 1 << index;
        if (LanesLit != 7) return;
        LanesLit = 0; FrondeLit = true;
        if (Multiplier < 6) { Multiplier++; MultiplierRaised?.Invoke(Multiplier); }
        Say("BONUS x" + Multiplier + " · FRONDE PRÊTE", 2f);
    }

    public void Inlane(bool left)
    {
        Points(500);
        inlanes |= left ? 1 : 2;
        if (inlanes != 3) return;
        inlanes = 0;
        if (KickbackLit) FrondeLit = true;
        else { KickbackLit = true; Say("RÉTROFUSÉE RECHARGÉE", 1.6f); }
    }

    /// <summary>Vrai si la rétrofusée renvoie la bille du couloir extérieur gauche.</summary>
    public bool TryKickback()
    {
        if (!KickbackLit) return false;
        KickbackLit = false; inlanes = 0;
        Bonus(5000, "RÉTROFUSÉE !", 1.6f);
        return true;
    }

    // ------------------------------------------------------------------ fronde

    /// <summary>L'aimant vient de saisir la bille : la fronde est consommée.</summary>
    public void FrondeCaught() { FrondeLit = false; Say("FRONDE · FLIPPER POUR TIRER", 2f); }

    public void FrondeFired(HorizonShot target, float now) { frondeFlying = true; frondeTarget = target; frondeEnds = now + 3f; }

    // ------------------------------------------------------------------ affichage

    public HorizonLamp Lamp(HorizonShot shot)
    {
        bool ramp = shot == HorizonShot.Comet || shot == HorizonShot.Station;
        bool loop = shot == HorizonShot.LoopLeft || shot == HorizonShot.LoopRight;
        bool orbit = shot == HorizonShot.OrbitLeft || shot == HorizonShot.OrbitRight;
        switch (Multiball)
        {
            case HorizonMultiball.Amarrage:
                if (superLit && shot == HorizonShot.BlackHole) return HorizonLamp.Super;
                return ramp ? HorizonLamp.Jackpot : HorizonLamp.Off;
            case HorizonMultiball.Singularite:
                if (superLit && shot == HorizonShot.Station) return HorizonLamp.Super;
                return loop || orbit ? HorizonLamp.Jackpot : HorizonLamp.Off;
            case HorizonMultiball.Meteores:
                if (superLit && shot == HorizonShot.Wormhole) return HorizonLamp.Super;
                return orbit || ramp ? HorizonLamp.Jackpot : HorizonLamp.Off;
            case HorizonMultiball.BigBang:
                return superLit && shot == HorizonShot.BlackHole ? HorizonLamp.Super : HorizonLamp.Jackpot;
        }
        bool wanted = Mission switch
        {
            HorizonMission.Mercure => ramp && (anyRamp || (shot == HorizonShot.Comet) != lastRampWasComet),
            HorizonMission.Venus => orbit,
            HorizonMission.Mars => marsReady && shot == HorizonShot.Station,
            HorizonMission.Jupiter => loop,
            HorizonMission.Saturne => !hitShots[(int)shot],
            _ => false
        };
        if (wanted) return HorizonLamp.Mission;
        return shot switch
        {
            HorizonShot.Wormhole => HorizonLamp.Ready,
            HorizonShot.BlackHole => ShieldDown ? HorizonLamp.Ready : HorizonLamp.Off,
            HorizonShot.Comet => LockLit ? HorizonLamp.Off : HorizonLamp.Ready,
            HorizonShot.Station => LockLit ? HorizonLamp.Ready : HorizonLamp.Off,
            _ => HorizonLamp.Off
        };
    }

    public string Title => Multiball switch
    {
        HorizonMultiball.Amarrage => "AMARRAGE", HorizonMultiball.Singularite => "SINGULARITÉ",
        HorizonMultiball.Meteores => "MÉTÉORES", HorizonMultiball.BigBang => "BIG BANG",
        _ => Mission != HorizonMission.None ? PlanetNames[(int)Mission]
            : BigBangReady ? "ALIGNEMENT" : NextMission != HorizonMission.None ? "CAP SUR " + PlanetNames[(int)NextMission] : "HORIZON"
    };

    public string Objective()
    {
        if (Multiball != HorizonMultiball.None)
            return superLit ? "SUPER JACKPOT" : Multiball switch {
                HorizonMultiball.Amarrage => "JACKPOTS AUX RAMPES", HorizonMultiball.Singularite => "JACKPOTS : BOUCLES ET ORBITES",
                HorizonMultiball.Meteores => "RAMPES, ORBITES, ASTÉROÏDES", _ => "TOUS LES TIRS" };
        return Mission switch
        {
            HorizonMission.Mercure => "ALTERNEZ LES RAMPES",
            HorizonMission.Venus => "ORBITES ET TOURNIQUET",
            HorizonMission.Mars => marsReady ? "RENTREZ À LA STATION" : "ASTÉROÏDES",
            HorizonMission.Jupiter => "BOUCLES HORIZON",
            HorizonMission.Saturne => "LES HUIT TIRS",
            _ => "VISEZ LE TROU DE VER"
        };
    }

    public int EndOfBallBonus() => (1000 * shotsThisBall + 2000 * loopsThisBall + 10000 * PlanetsDone) * Multiplier;

    private void Points(int points) => Scored?.Invoke(points, true);
    private void Say(string text, float seconds) => Said?.Invoke(text, seconds);
    private void Bonus(int points, string label, float seconds = 2f)
    {
        Scored?.Invoke(points, false);
        Say(label + "  +" + points.ToString("N0"), seconds);
    }
}
