using System.Collections.Generic;
using UnityEngine;

/// <summary>Passages reconnus sur la table Horizon.</summary>
public enum HorizonGate
{
    OrbitLeft, OrbitTop, OrbitRight, Comet, Station, LoopLeft, LoopRight,
    Lane1, Lane2, Lane3, InlaneLeft, InlaneRight, OutlaneLeft, OutlaneRight, JetExit, Launched, Drain
}

/// <summary>
/// Détecteurs de passage : chaque porte est un segment du plan (mm) franchi par le trajet de la bille
/// entre deux images. Le test porte sur le segment parcouru : une bille rapide ne peut pas le sauter.
/// </summary>
public sealed class HorizonSensors
{
    private readonly struct Gate
    {
        public readonly HorizonGate Id; public readonly Vector2 A, B; public readonly float MinHeight, MaxHeight;
        public Gate(HorizonGate id, float ax, float ay, float bx, float by, float min, float max)
        { Id = id; A = new Vector2(ax, ay); B = new Vector2(bx, by); MinHeight = min; MaxHeight = max; }
    }

    // Hauteurs du centre de la bille : 13,5 mm au niveau du plateau.
    private static readonly Gate[] Gates =
    {
        new Gate(HorizonGate.OrbitLeft, 2, 250, 62, 250, 0, 45),
        new Gate(HorizonGate.OrbitTop, 330, 2, 330, 80, 0, 45),
        new Gate(HorizonGate.OrbitRight, 420, 300, 473, 300, 0, 45),
        new Gate(HorizonGate.Comet, 63, 285, 63, 215, 60, 200),
        new Gate(HorizonGate.Station, 422, 100, 422, 170, 70, 200),
        new Gate(HorizonGate.LoopLeft, 188, 350, 234, 350, 0, 45),
        new Gate(HorizonGate.LoopRight, 310, 350, 356, 350, 0, 45),
        new Gate(HorizonGate.Lane1, 134, 104, 177, 104, 0, 45),
        new Gate(HorizonGate.Lane2, 177, 104, 220, 104, 0, 45),
        new Gate(HorizonGate.Lane3, 220, 104, 263, 104, 0, 45),
        new Gate(HorizonGate.InlaneLeft, 46, 810, 90, 810, 0, 60),
        new Gate(HorizonGate.InlaneRight, 380, 810, 424, 810, 0, 60),
        new Gate(HorizonGate.OutlaneLeft, 2, 810, 46, 810, 0, 60),
        new Gate(HorizonGate.OutlaneRight, 424, 810, 473, 810, 0, 60),
        new Gate(HorizonGate.JetExit, 395, 560, 435, 560, 25, 90),
        new Gate(HorizonGate.Launched, 473, 200, 512, 200, 0, 60),
        new Gate(HorizonGate.Drain, 0, 1035, 473, 1035, -200, 200),
    };

    private readonly Dictionary<int, Vector3> last = new Dictionary<int, Vector3>();

    public void Forget(int ball) => last.Remove(ball);
    public void Clear() => last.Clear();

    /// <summary>Ajoute à <paramref name="crossed"/> les portes franchies depuis l'appel précédent.
    /// <c>forward</c> est vrai dans le sens du tir : vers le fond pour une entrée, vers la sortie pour une rampe.</summary>
    public void Track(int ball, Vector3 plan, List<(HorizonGate gate, bool forward)> crossed)
    {
        bool known = last.TryGetValue(ball, out var previous);
        last[ball] = plan;
        // Au-delà de 300 mm en une image, la bille a été déplacée par un mécanisme, pas par un tir.
        if (!known || ((Vector2)(plan - previous)).sqrMagnitude > 90000f) return;
        foreach (var gate in Gates)
        {
            if (!Crosses(previous, plan, gate.A, gate.B, out float t, out bool forward)) continue;
            float height = Mathf.Lerp(previous.z, plan.z, t);
            if (height >= gate.MinHeight && height <= gate.MaxHeight) crossed.Add((gate.Id, forward));
        }
    }

    private static bool Crosses(Vector2 p, Vector2 q, Vector2 a, Vector2 b, out float t, out bool forward)
    {
        Vector2 r = q - p, s = b - a;
        float d = r.x * s.y - r.y * s.x;
        t = 0f; forward = d > 0f;
        if (Mathf.Abs(d) < 1e-6f) return false;
        Vector2 o = a - p;
        t = (o.x * s.y - o.y * s.x) / d;
        float u = (o.x * r.y - o.y * r.x) / d;
        return t > 0f && t <= 1f && u >= 0f && u <= 1f;
    }
}
