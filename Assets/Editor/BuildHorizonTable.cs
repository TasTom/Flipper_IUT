using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VisualPinball.Engine.Math;
using Mesh = UnityEngine.Mesh;
using VisualPinball.Engine.VPT.Table;
using VisualPinball.Unity;
using VisualPinball.Unity.Editor;
using BumperItem = VisualPinball.Engine.VPT.Bumper.Bumper;
using BumperData = VisualPinball.Engine.VPT.Bumper.BumperData;
using FlipperItem = VisualPinball.Engine.VPT.Flipper.Flipper;
using FlipperData = VisualPinball.Engine.VPT.Flipper.FlipperData;
using GateItem = VisualPinball.Engine.VPT.Gate.Gate;
using GateData = VisualPinball.Engine.VPT.Gate.GateData;
using KickerItem = VisualPinball.Engine.VPT.Kicker.Kicker;
using KickerData = VisualPinball.Engine.VPT.Kicker.KickerData;
using PlungerItem = VisualPinball.Engine.VPT.Plunger.Plunger;
using PlungerData = VisualPinball.Engine.VPT.Plunger.PlungerData;
using RampItem = VisualPinball.Engine.VPT.Ramp.Ramp;
using RampData = VisualPinball.Engine.VPT.Ramp.RampData;
using SpinnerItem = VisualPinball.Engine.VPT.Spinner.Spinner;
using SpinnerData = VisualPinball.Engine.VPT.Spinner.SpinnerData;
using SurfaceItem = VisualPinball.Engine.VPT.Surface.Surface;
using SurfaceData = VisualPinball.Engine.VPT.Surface.SurfaceData;
using TargetItem = VisualPinball.Engine.VPT.HitTarget.HitTarget;
using TargetData = VisualPinball.Engine.VPT.HitTarget.HitTargetData;

/// <summary>
/// Construit « Galaxie — Horizon » depuis un plateau vide : la table est décrite en code à partir des
/// cotes de <see cref="HorizonLayout"/>, puis convertie par VPE comme un fichier importé. Aucune
/// géométrie ne vient d'une table d'exemple.
/// </summary>
public static partial class BuildHorizonTable
{
    public const string ScenePath = "Assets/Scenes/GalaxieHorizon.unity";
    public const string LayoutPath = "Assets/Data/HorizonLayout.json";
    private const string TableName = "Galaxie Horizon";
    private const float SceneScale = 15.61f; // largeur de plateau identique à Industries : même cadrage
    private const float K = HorizonLayout.Vpx;

    [MenuItem("Flipper/Galaxie/Construire Galaxie Horizon", false, 40)]
    private static void Menu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    public static void Build()
    {
        AssetDatabase.ImportAsset(LayoutPath, ImportAssetOptions.ForceUpdate);
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
        if (json == null)
        {
            Debug.LogError("[Horizon] Cotes absentes : lancer « python Tools/galaxie/plan_table.py ».");
            return;
        }
        var layout = HorizonLayout.Parse(json);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = VpxImportEngine.ImportIntoScene(Describe(layout), tableName: TableName,
            options: new ConvertOptions { SkipExistingMeshes = false, ImportSounds = false });
        root.transform.localScale = Vector3.one * SceneScale;
        root.transform.position = new Vector3(-4.05f, 0f, 18.9f);
        var playfield = root.GetComponentInChildren<PlayfieldComponent>().transform;
        AddMechanisms(playfield, layout);
        // Les billes sont servies par les règles de la table : le magasin par défaut ne sert pas.
        foreach (var trough in root.GetComponentsInChildren<TroughComponent>()) Object.DestroyImmediate(trough.gameObject);

        // Les sons viennent de la table elle-même : ceux que VPE pose par défaut feraient doublon.
        foreach (var sound in root.GetComponentsInChildren<SoundComponent>(true)) Object.DestroyImmediate(sound);

        Dress(root, playfield, layout, json);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[Horizon] Table construite : " + layout.walls.Length + " murs, " + layout.ramps.Length + " rampes.");
    }

    static partial void Dress(GameObject root, Transform playfield, HorizonLayout layout, TextAsset json);

    private static FileTableContainer Describe(HorizonLayout l)
    {
        var table = new FileTableContainer(TableName);
        var data = table.Table.Data;
        data.Right = l.width * K;
        data.Bottom = l.height * K;
        data.AngleTiltMin = data.AngleTiltMax = 6.5f;

        foreach (var wall in l.walls) table.Add(new SurfaceItem(Surface(wall)), true);
        foreach (var sling in l.slings)
        {
            var surface = Surface(sling);
            surface.DragPoints[sling.face].IsSlingshot = true;
            surface.SlingshotForce = 60f;
            surface.HitEvent = true;
            table.Add(new SurfaceItem(surface), true);
        }
        foreach (var ramp in l.ramps) table.Add(new RampItem(Ramp(ramp)), true);

        // Rotation VPX : 0 vers le fond de la table, sens horaire.
        table.Add(new FlipperItem(Flipper("Flipper_Gauche", 140, 915, 148, 120, 70)), true);
        table.Add(new FlipperItem(Flipper("Flipper_Droit", 330, 915, 148, -120, -70)), true);
        table.Add(new FlipperItem(Flipper("Flipper_Haut", 452, 625, 130, -125, -72)), true);

        for (int i = 0; i < l.bumpers.Length / 2; i++)
            table.Add(new BumperItem(new BumperData("Asteroide_" + (i + 1)) {
                Name = "Asteroide_" + (i + 1), Center = P(l.bumpers[i * 2], l.bumpers[i * 2 + 1]), Radius = l.bumperRadius * K, Force = 12f }), true);

        for (int i = 0; i < l.drops.Length / 2; i++)
            table.Add(new TargetItem(new TargetData("Bouclier_" + (i + 1), l.drops[i * 2] * K, l.drops[i * 2 + 1] * K) {
                Position = new Vertex3D(l.drops[i * 2] * K, l.drops[i * 2 + 1] * K, 0f), Size = new Vertex3D(30, 30, 30),
                TargetType = VisualPinball.Engine.VPT.TargetType.DropTargetBeveled,
                Elasticity = .35f, ElasticityFalloff = .5f, Friction = .2f, OverwritePhysics = true, Threshold = 1.5f }), true);

        table.Add(new KickerItem(new KickerData("Trou_Noir", l.hole[0] * K, l.hole[1] * K) { Radius = 30f }), true);
        table.Add(new KickerItem(new KickerData("Trou_De_Ver", l.scoop[0] * K, l.scoop[1] * K) { Radius = 27f }), true);
        table.Add(new SpinnerItem(new SpinnerData("Spinner", 32 * K, 330 * K) { Length = 46 * K, Height = 50f, Damping = .985f }), true);
        table.Add(new GateItem(Gate("Porte_Lanceur", 491.5f, 157.5f, 36, -33)), true);
        // Écarte du couloir de perte la bille qui redescend l'orbite ; s'ouvre pour la rétrofusée.
        table.Add(new GateItem(Gate("Porte_Retrofusee", 22, 668, 44, 41.6f)), true);
        table.Add(new GateItem(Gate("Porte_Orbite", 131, 41, 66, 90)), true);
        table.Add(new PlungerItem(new PlungerData("Plunger", 492.5f * K, 1050 * K) {
            Stroke = 150f, SpeedPull = .5f, SpeedFire = 100f, MechStrength = 100f, Width = 25f, IsMechPlunger = true }), true);
        return table;
    }

    private static Vertex2D P(float x, float y) => new Vertex2D(x * K, y * K);

    private static SurfaceData Surface(HorizonLayout.Wall wall)
    {
        var points = new List<DragPointData>();
        for (int i = 0; i < wall.pts.Length; i += 2) points.Add(new DragPointData(wall.pts[i] * K, wall.pts[i + 1] * K));
        return new SurfaceData(wall.name, points.ToArray()) { HeightTop = wall.height * K, Elasticity = .3f, Friction = .2f };
    }

    private static RampData Ramp(HorizonLayout.Ramp ramp)
    {
        var points = new List<DragPointData>();
        for (int i = 0; i < ramp.pts.Length; i += 3)
            points.Add(new DragPointData(new Vertex3D(ramp.pts[i] * K, ramp.pts[i + 1] * K, ramp.pts[i + 2] * K)) { IsSmooth = i > 0 && i < ramp.pts.Length - 3 });
        return new RampData(ramp.name, points.ToArray()) {
            HeightBottom = 0f, HeightTop = 0f, WidthBottom = ramp.w0 * K, WidthTop = ramp.w1 * K,
            LeftWallHeight = 60f, RightWallHeight = 60f, LeftWallHeightVisible = 22f, RightWallHeightVisible = 22f,
            Elasticity = .2f, Friction = .08f };
    }

    private static FlipperData Flipper(string name, float x, float y, float length, float start, float end) =>
        new FlipperData(name, x * K, y * K) {
            FlipperRadiusMax = length, FlipperRadiusMin = 0f, StartAngle = start, EndAngle = end, BaseRadius = 20.5f, EndRadius = 12f,
            // Réglé au banc d'essai (HorizonShotLab, « fan ») : 2,4 à 3,4 m/s sur tout l'éventail.
            Strength = 3300f, Mass = 1f, Elasticity = .8f, ElasticityFalloff = .3f, Friction = .7f, Return = .06f,
            RampUp = .5f, TorqueDamping = .75f, TorqueDampingAngle = 6f };

    private static GateData Gate(string name, float x, float y, float length, float rotation) =>
        new GateData(name, x * K, y * K) { Length = length * K, Rotation = rotation, Height = 50f, TwoWay = false, Damping = .985f };

    private static void AddMechanisms(Transform playfield, HorizonLayout l)
    {
        // VPE laisse les cibles tombantes sans collision quand elles ne viennent pas d'un prefab.
        var front = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath("562a3f08d60b8af41aed05c932480947"));
        var back = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath("53b63742021cf5d4c9a9983d670f33b8"));
        foreach (var target in playfield.GetComponentsInChildren<DropTargetColliderComponent>())
        {
            target.FrontColliderMesh = front;
            target.BackColliderMesh = back;
        }

        // L'aimant et le disque partagent leur centre : l'œil de la Galaxie.
        var eye = new GameObject("Galaxie_Aimant");
        eye.SetActive(false);
        eye.transform.SetParent(playfield, false);
        eye.transform.localPosition = HorizonLayout.Local(l.magnet[0], l.magnet[1]);
        var magnet = eye.AddComponent<MagnetComponent>();
        magnet.Radius = 95f;
        magnet.Strength = 14f;
        magnet.GrabBall = true;
        magnet.GrabRadius = 22f;
        magnet.HeightRange = 60f;
        eye.SetActive(true);

        var disc = new GameObject("Galaxie_Disque");
        disc.SetActive(false);
        disc.transform.SetParent(playfield, false);
        disc.transform.localPosition = eye.transform.localPosition;
        var table = disc.AddComponent<TurntableComponent>();
        table.Radius = l.discRadius;
        table.MaxSpeed = 60f;
        table.SpinUp = 40f;
        table.SpinDown = 25f;
        disc.SetActive(true);
    }
}
