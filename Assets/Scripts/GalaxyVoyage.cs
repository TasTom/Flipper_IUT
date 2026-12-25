/// <summary>Coups qui font avancer l'odyssée de Galaxie.</summary>
public enum GalaxyShot { Ramp, Constellation, TopLanes, Comet, Wormhole, Supernova, BlackHole }

/// <summary>
/// L'odyssée de Galaxie : sept étapes dans l'ordre, une seule active à la fois (GDD §Missions),
/// et l'alignement des quatre planètes qui déclenche la supernova. Règles pures, sans Unity :
/// l'heure est fournie par l'appelant, donc tout s'arrête pendant la pause.
/// </summary>
public sealed class GalaxyVoyage
{
    public readonly struct Step
    {
        public readonly string Name, Goal;
        public readonly GalaxyShot Shot;
        public readonly int Required, Reward;
        public Step(string name, string goal, GalaxyShot shot, int required, int reward)
        { Name = name; Goal = goal; Shot = shot; Required = required; Reward = reward; }
    }

    public enum PlanetHit { Ignored, Charged, Aligned, Supernova }

    public static readonly Step[] Steps =
    {
        new Step("DÉCOLLAGE", "PRENEZ LA RAMPE", GalaxyShot.Ramp, 1, 10000),
        new Step("CONSTELLATION", "3 ÉTOILES D'UN MÊME CÔTÉ", GalaxyShot.Constellation, 1, 15000),
        new Step("PLUIE D'ÉTOILES", "LES 4 COULOIRS DU HAUT", GalaxyShot.TopLanes, 1, 20000),
        new Step("COMÈTE DE FEU", "FAITES TOURNER LE SPINNER", GalaxyShot.Comet, 12, 25000),
        new Step("TROU DE VER", "TRAVERSEZ-LE 2 FOIS", GalaxyShot.Wormhole, 2, 35000),
        new Step("SUPERNOVA", "ALIGNEZ LES 4 PLANÈTES", GalaxyShot.Supernova, 1, 50000),
        new Step("TROU NOIR", "DÉTRUISEZ-LE", GalaxyShot.BlackHole, 1, 75000),
    };

    public const int PlanetCount = 4, LaneCount = 4;
    private readonly float supernovaSeconds;
    private float supernovaEnd = float.NegativeInfinity;
    private int planets, lanes;

    public GalaxyVoyage(float supernovaSeconds) => this.supernovaSeconds = supernovaSeconds;

    public int StepIndex { get; private set; }
    public int Progress { get; private set; }
    /// <summary>Nombre d'odyssées complètes depuis le début de la partie.</summary>
    public int Voyages { get; private set; }
    public Step Current => Steps[StepIndex];
    public int PlanetMask => planets;
    public int LaneMask => lanes;
    public bool IsSupernova(float now) => now < supernovaEnd;

    /// <summary>
    /// Enregistre un coup. Renvoie vrai quand il termine l'étape active, décrite par
    /// <paramref name="completed"/>. Un coup d'une autre étape ne compte pas d'avance.
    /// </summary>
    public bool Register(GalaxyShot shot, out Step completed)
    {
        completed = Current;
        if (shot != completed.Shot || ++Progress < completed.Required) return false;
        Progress = 0;
        if (++StepIndex == Steps.Length) { StepIndex = 0; Voyages++; }
        return true;
    }

    /// <summary>Une planète s'allume ; les quatre alignées ouvrent la supernova.</summary>
    public PlanetHit HitPlanet(int index, float now)
    {
        if (index < 0 || index >= PlanetCount) return PlanetHit.Ignored;
        if (IsSupernova(now)) return PlanetHit.Supernova;
        if ((planets & (1 << index)) != 0) return PlanetHit.Ignored;
        planets |= 1 << index;
        if (planets != (1 << PlanetCount) - 1) return PlanetHit.Charged;
        planets = 0;
        supernovaEnd = now + supernovaSeconds;
        return PlanetHit.Aligned;
    }

    /// <summary>Vrai quand la bille vient de compléter les quatre couloirs du haut.</summary>
    public bool PassLane(int index)
    {
        if (index < 0 || index >= LaneCount) return false;
        lanes |= 1 << index;
        if (lanes != (1 << LaneCount) - 1) return false;
        lanes = 0;
        return true;
    }

    public void Reset()
    {
        StepIndex = Progress = Voyages = planets = lanes = 0;
        supernovaEnd = float.NegativeInfinity;
    }
}
