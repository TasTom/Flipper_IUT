using System;
using UnityEngine;

/// <summary>
/// Cotes de la table « Galaxie — Horizon », en millimètres, origine en haut à gauche du plateau et
/// y vers le joueur. Produites et contrôlées par <c>Tools/galaxie/plan_table.py</c> : ne pas éditer
/// le JSON à la main.
/// </summary>
[Serializable]
public sealed class HorizonLayout
{
    /// <summary>Unités VPX par millimètre.</summary>
    public const float Vpx = 1.85271f;

    [Serializable] public sealed class Wall { public string name; public float height; public float[] pts; public int face = -1; }
    [Serializable] public sealed class Ramp { public string name; public float w0, w1; public float[] pts; }
    [Serializable] public sealed class Shot { public string name; public float x, y; }

    /// <summary>Un cran de la fronde : tir visé et angle depuis l'aimant (0 vers le fond, sens horaire).</summary>
    [Serializable] public sealed class Aim { public int shot; public float angle; public HorizonShot Shot => (HorizonShot)shot; }

    public Aim[] fronde;
    public float width, height, bumperRadius, discRadius;
    public Wall[] walls, slings;
    public Ramp[] ramps;
    public Shot[] shots;
    public float[] bumpers, hole, scoop, magnet, drops;

    public static HorizonLayout Parse(TextAsset json) => JsonUtility.FromJson<HorizonLayout>(json.text);

    /// <summary>Point du plateau (mm) vers le repère local du plateau VPE (mètres).</summary>
    public static Vector3 Local(float x, float y, float h = 0f) => new Vector3(x, h, -y) * .001f;

    /// <summary>Repère local du plateau vers les cotes du plan : (x, y, hauteur) en mm.</summary>
    public static Vector3 ToPlan(Vector3 local) => new Vector3(local.x, -local.z, local.y) * 1000f;
}
