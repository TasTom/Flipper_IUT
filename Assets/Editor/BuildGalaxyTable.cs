using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VisualPinball.Unity;

/// <summary>
/// Construit la table Galaxie à partir d'Industries : même plateau VPE, mêmes colliders, mais des
/// matériaux, un décor, un vocabulaire et des règles propres (<see cref="GalaxyOdyssey"/>).
///
/// Deux menus :
/// <list type="bullet">
/// <item><b>Réappliquer l'habillage</b> : idempotent, ne touche qu'à l'habillage ;</item>
/// <item><b>Repartir d'Industries</b> : recopie la scène Industries, donc perd les réglages faits à
/// la main dans Galaxie. Demande confirmation.</item>
/// </list>
/// Industries n'est jamais modifiée. Tout le décor est sans collider.
/// </summary>
public static class BuildGalaxyTable
{
    private const string SourceScene = "Assets/Scenes/Industries.unity";
    private const string GalaxyScene = "Assets/Scenes/Galaxie.unity";
    private const string Art = "Assets/Art/Galaxie/Galaxie";
    private const string Generated = "Assets/Generated/Galaxie";
    private const string MusicAsset = "Assets/Audio/Galaxie/AmbianceGalaxie.wav";
    private const string DecorName = "GalaxieDecor", OdysseyName = "GalaxieOdyssee";

    private static readonly Color Gold = Rgb(255, 184, 84), Magenta = Rgb(255, 96, 178),
        Cyan = Rgb(84, 220, 255), Violet = Rgb(168, 128, 255), Orange = Rgb(255, 118, 44),
        Cream = Rgb(255, 243, 220), Night = Rgb(12, 9, 34);

    /// <summary>Une planète par bumper, dans l'ordre attendu par <see cref="GalaxyOdyssey"/>.</summary>
    private static readonly (string bumper, string art, Color color)[] Planets =
    {
        ("Bumper1", "Or", Gold), ("Bumper2", "Magenta", Magenta),
        ("Bumper4", "Cyan", Cyan), ("Bumper5", "Violet", Violet),
    };

    /// <summary>Machines d'atelier d'Industries, sans objet dans l'espace.</summary>
    private static readonly string[] WorkshopDecor =
        { "MiniatureScenery", "QualityScenery", "KineticWorkshop", "OriginalWorkshopLayout" };

    [MenuItem("Flipper/Galaxie/Réappliquer l'habillage")]
    public static void ApplyFromMenu() => Build(false);

    [MenuItem("Flipper/Galaxie/Repartir d'Industries…")]
    public static void RestartFromMenu()
    {
        if (EditorUtility.DisplayDialog("Repartir d'Industries",
                "La scène Galaxie sera remplacée par une copie d'Industries, puis rhabillée. " +
                "Les réglages faits à la main dans Galaxie seront perdus.", "Remplacer", "Annuler")
            && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(true);
    }

    /// <summary>Point d'entrée sans dialogue, pour le CLI.</summary>
    public static void Build(bool restartFromIndustries)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("[Galaxie] Quitter le mode Play avant de construire la table.");
        Directory.CreateDirectory(Generated);
        ImportArt();
        if (restartFromIndustries || !File.Exists(GalaxyScene))
        {
            var source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            // saveAsCopy : Industries reste intacte, et le .meta de Galaxie garde son GUID.
            if (!EditorSceneManager.SaveScene(source, GalaxyScene, true))
                throw new InvalidOperationException("[Galaxie] Copie d'Industries impossible.");
        }
        var scene = EditorSceneManager.OpenScene(GalaxyScene, OpenSceneMode.Single);
        var engine = UnityEngine.Object.FindAnyObjectByType<IndustriesVpeGame>();
        if (engine == null)
            throw new InvalidOperationException("[Galaxie] Table VPE absente : utiliser « Repartir d'Industries ».");
        var playfield = engine.GetComponentInChildren<PlayfieldComponent>().transform;

        RemoveWorkshop(playfield);
        Repaint(scene);
        var rings = DressBumpers(playfield);
        DressLights(scene);
        DressTexts(playfield);
        var texts = DressBackglass();
        BuildDecor(playfield);
        ConfigureEngine(engine, playfield);
        ConfigureOdyssey(scene, engine, rings, texts);
        ConfigureMusic();
        AddToBuildSettings();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Galaxie] Table construite sur la base d'Industries.");
    }

    // ---------------------------------------------------------------- images et matériaux

    private static void ImportArt()
    {
        AssetDatabase.Refresh();
        foreach (string file in Directory.GetFiles("Assets/Art/Galaxie", "*.png"))
        {
            string path = file.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool sprite = path.EndsWith("Backglass.png"), sky = path.EndsWith("Sky.png");
            var type = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            int size = path.EndsWith("Playfield.png") ? 4096 : 2048;
            var wrap = sky ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (importer.textureType == type && importer.maxTextureSize == size && importer.wrapMode == wrap
                && importer.mipmapEnabled == !(sprite || sky) && importer.anisoLevel == 8) continue;
            importer.textureType = type;
            if (sprite) importer.spriteImportMode = SpriteImportMode.Single;
            importer.maxTextureSize = size;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = !(sprite || sky);
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }

    private static Texture2D Image(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + ".png")
        ?? throw new FileNotFoundException("[Galaxie] Image manquante : " + name + ". Lancer Tools/galaxie/generate_art.py.");

    private static Material Lit(string name, Color color, float metallic, float smoothness,
        Color emission = default, Texture2D map = null)
    {
        var material = Asset(name + "_Mat.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        material.shader = Shader.Find("Universal Render Pipeline/Lit");
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        material.SetTexture("_BaseMap", map);
        material.SetTexture("_EmissionMap", map);
        material.SetColor("_EmissionColor", emission);
        bool emissive = emission.maxColorComponent > 0f;
        if (emissive) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
        // Sans indicateur émissif, URP retire le mot-clé à l'enregistrement du matériau.
        material.globalIlluminationFlags = emissive ? MaterialGlobalIlluminationFlags.RealtimeEmissive
            : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Image imprimée : un peu d'émission la garde lisible dans la pénombre.</summary>
    private static Material Print(string name, float glow) =>
        Lit("Galaxie" + name, Color.white, 0f, .34f, Color.white * glow, Image(name));

    /// <summary>Même matériau transparent qu'Industries, recoloré dans une copie.</summary>
    private static Material Tinted(string name, Material source, Color color)
    {
        var material = Asset(name + "_Mat.mat", () => new Material(source));
        material.CopyPropertiesFromMaterial(source);
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static T Asset<T>(string file, Func<T> create) where T : UnityEngine.Object
    {
        string path = Generated + "/" + file;
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = create();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static T CopyOf<T>(T source, string file) where T : ScriptableObject =>
        source == null ? null : Asset(file, () => UnityEngine.Object.Instantiate(source));

    // ---------------------------------------------------------------- habillage

    private static void RemoveWorkshop(Transform playfield)
    {
        foreach (string name in WorkshopDecor)
        {
            var decor = playfield.Find(name);
            if (decor != null) UnityEngine.Object.DestroyImmediate(decor.gameObject);
        }
        // Le crédit musical d'Industries ne concerne pas l'ambiance originale de Galaxie.
        var credit = UnityEngine.Object.FindAnyObjectByType<MusicCreditDisplay>();
        if (credit != null) UnityEngine.Object.DestroyImmediate(credit);
        var presentation = UnityEngine.Object.FindAnyObjectByType<IndustriesPresentation>();
        if (presentation == null) return;
        presentation.name = "GalaxiePresentation";
        var hud = presentation.transform.Find("IndustriesHUD");
        if (hud != null) UnityEngine.Object.DestroyImmediate(hud.gameObject);
        var serialized = new SerializedObject(presentation);
        var hidden = serialized.FindProperty("hiddenRenderers");
        for (int i = hidden.arraySize - 1; i >= 0; i--)
            if (hidden.GetArrayElementAtIndex(i).objectReferenceValue == null) hidden.DeleteArrayElementAtIndex(i);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Remplace les matériaux d'Industries par leur équivalent spatial, d'après leur nom. Les
    /// matériaux d'Industries eux-mêmes ne sont jamais modifiés.
    /// </summary>
    private static void Repaint(Scene scene)
    {
        var gold = Lit("GalaxieOr", Rgb(214, 150, 74), .75f, .62f);
        var trim = Lit("GalaxieLisere", Rgb(126, 100, 232), .35f, .60f, Violet * .06f);
        var steel = Lit("GalaxieAcier", Rgb(74, 72, 122), .65f, .55f);
        var silver = Lit("GalaxieArgent", Rgb(150, 158, 210), .75f, .66f);
        var enamel = Lit("GalaxieEmail", Rgb(38, 26, 92), .20f, .55f);
        var ivory = Lit("GalaxieIvoire", Rgb(226, 230, 255), .05f, .50f);
        var rubber = Lit("GalaxieCaoutchouc", Rgb(52, 26, 92), 0f, .30f);
        var night = Lit("GalaxieNuit", Rgb(11, 8, 28), .10f, .35f);
        var panel = Print("Panel", .16f);
        var map = new Dictionary<string, Func<Material, Material>>
        {
            ["WorkshopCopper"] = _ => gold, ["Brass"] = _ => gold, ["TargetIndicatorRing"] = _ => gold,
            ["WorkshopSteel"] = _ => steel, ["RampSteel"] = _ => steel, ["BrushedSteel"] = _ => silver,
            ["WorkshopEnamel"] = _ => enamel, ["EnamelTeal"] = _ => enamel, ["Lit"] = _ => enamel,
            ["WorkshopIvory"] = _ => ivory, ["WorkshopRubber"] = _ => rubber,
            ["PaintedSteel"] = _ => night, ["TargetIndicatorBackground"] = _ => night,
            ["WorkshopPanel"] = _ => panel,
            ["Carter_Wall30"] = _ => Print("PlateLeftSling", .30f), ["Carter_Wall31"] = _ => Print("PlateRightSling", .30f),
            ["Carter_Wall33"] = _ => Print("PlateRight", .30f), ["Carter_Wall34"] = _ => Print("PlateLeft", .30f),
            ["ProductionPlayfield"] = _ => Print("Playfield", .42f),
            ["ControlsCard"] = _ => Print("ControlsCard", .55f), ["ProductionInstructions"] = _ => Print("RulesCard", .55f),
            ["Ramp1Plastic"] = m => Tinted("GalaxieRampe", m, new Color(.56f, .36f, 1f, .20f)),
            ["Ramp1CeilingPlastic"] = m => Tinted("GalaxieRampeToit", m, new Color(.46f, .30f, .95f, .13f)),
            ["peg"] = m => Tinted("GalaxiePlot", m, new Color(.95f, .16f, .50f, .85f)),
        };
        foreach (var renderer in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(true)))
        {
            var materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || !map.TryGetValue(materials[i].name, out var replace)) continue;
                // Le cuivre des plaques devient un liseré violet : l'or reste réservé aux rampes.
                bool plate = materials[i].name == "WorkshopCopper" && renderer.transform.parent?.parent != null
                    && renderer.transform.parent.parent.name == "FittedCarters";
                materials[i] = plate ? trim : replace(materials[i]);
                changed = true;
            }
            if (changed) { renderer.sharedMaterials = materials; EditorUtility.SetDirty(renderer); }
        }
        RenderSettings.skybox = Sky();
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.36f, .34f, .52f);
        RenderSettings.ambientEquatorColor = new Color(.24f, .20f, .40f);
        RenderSettings.ambientGroundColor = new Color(.10f, .08f, .20f);
        var camera = Camera.main;
        if (camera != null) camera.backgroundColor = Night;
    }

    private static Material Sky()
    {
        var sky = Asset("GalaxieSky_Mat.mat", () => new Material(Shader.Find("Skybox/Panoramic")));
        sky.SetTexture("_MainTex", Image("Sky"));
        EditorUtility.SetDirty(sky);
        return sky;
    }

    /// <summary>Quatre planètes et un trou noir : le dessus des bumpers et leur anneau lumineux.</summary>
    private static Renderer[] DressBumpers(Transform playfield)
    {
        var rings = new List<Renderer>();
        foreach (var (bumper, art, color) in Planets)
            rings.Add(DressBumper(playfield, bumper, "Planet" + art, color, .12f));
        DressBumper(playfield, "Bumper3", "BlackHole", Orange, .6f);
        return rings.Where(r => r != null).ToArray();
    }

    private static Renderer DressBumper(Transform playfield, string bumper, string art, Color color, float ringGlow)
    {
        var cap = playfield.Find("Bumpers/" + bumper + "/Cap");
        if (cap == null) { Debug.LogWarning("[Galaxie] Bumper introuvable : " + bumper); return null; }
        var dial = cap.Find("PressureDial") ?? cap.Find("Dessus");
        var bezel = cap.Find("CopperBezel") ?? cap.Find("Anneau");
        dial.name = "Dessus";
        bezel.name = "Anneau";
        dial.GetComponent<Renderer>().sharedMaterial = Print(art, .75f);
        var ring = bezel.GetComponent<Renderer>();
        ring.sharedMaterial = Lit("GalaxieAnneau" + art, color * .30f, .2f, .6f, color * ringGlow);
        if (bumper == "Bumper3") return ring; // le trou noir apporte son propre disque

        // Anneau façon Saturne autour du chapeau : c'est lui qui s'allume quand la planète est alignée.
        var old = cap.Find("Orbite");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var orbit = Part(null, "Orbite", RingMesh(), ring.sharedMaterial,
            cap.GetComponent<Renderer>().bounds.center, new Vector3(.47f, .36f, .47f));
        orbit.SetParent(cap, true);
        return orbit.GetComponent<Renderer>();
    }

    private static void DressLights(Scene scene)
    {
        var lighting = UnityEngine.Object.FindAnyObjectByType<IndustriesTableLighting>();
        if (lighting == null) { Debug.LogWarning("[Galaxie] Éclairage de table absent."); return; }
        lighting.name = "GalaxieEclairage";
        var serialized = new SerializedObject(lighting);
        var configProperty = serialized.FindProperty("config");
        var config = CopyOf((IndustriesLightingConfig)configProperty.objectReferenceValue, "GalaxieEclairageConfig.asset");
        config.amber = Gold; config.turquoise = Cyan; config.ivory = Violet;
        EditorUtility.SetDirty(config);
        configProperty.objectReferenceValue = config;
        var lamps = serialized.FindProperty("lamps");
        for (int i = 0; i < lamps.arraySize; i++)
        {
            var lamp = lamps.GetArrayElementAtIndex(i);
            string source = lamp.FindPropertyRelative("sourceName").stringValue;
            int index = lamp.FindPropertyRelative("index").intValue;
            Color color = (IndustriesLampRole)lamp.FindPropertyRelative("role").intValue switch
            {
                IndustriesLampRole.Bumper => Planets.Where(p => p.bumper == source).Select(p => p.color)
                    .DefaultIfEmpty(Orange).First(),
                IndustriesLampRole.Target => index < 3 ? Gold : Cyan,
                IndustriesLampRole.Ramp => Violet,
                IndustriesLampRole.Delivery => Cyan,
                IndustriesLampRole.Slingshot => Magenta,
                _ => i % 2 == 0 ? Violet : Cyan,
            };
            lamp.FindPropertyRelative("color").colorValue = color;
        }
        var zones = serialized.FindProperty("ambientLights");
        for (int i = 0; i < zones.arraySize; i++)
            if (zones.GetArrayElementAtIndex(i).objectReferenceValue is UnityEngine.Light zone)
                zone.color = new[] { Violet, Cyan, Magenta, Gold }[i % 4];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        foreach (var light in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.Light>(true)))
        {
            if (light.name is "WorkshopKey" or "LumierePrincipale") { light.name = "LumierePrincipale"; light.color = Rgb(214, 210, 255); }
            if (light.name is "WorkshopFill" or "LumiereAppoint") { light.name = "LumiereAppoint"; light.color = Rgb(150, 120, 255); }
        }
        lighting.RefreshPreview();
    }

    private static void DressTexts(Transform playfield)
    {
        foreach (var text in playfield.GetComponentsInChildren<TextMeshPro>(true))
        {
            string value = text.name switch { "GantryName" => "ODYSSÉE GALACTIQUE", "ApronName" => "GALAXIE", _ => null };
            if (value != null)
            {
                UiTheme.Apply(text, UiTheme.DisplayFont);
                text.text = value;
                text.characterSpacing = 6f;
            }
            else if (text.name != "TargetNumber") continue;
            text.color = Cream;
            EditorUtility.SetDirty(text);
        }
    }

    private static (TMP_Text step, TMP_Text progress) DressBackglass()
    {
        var display = UnityEngine.Object.FindAnyObjectByType<BackglassDisplay>(FindObjectsInactive.Include);
        if (display == null) throw new InvalidOperationException("[Galaxie] Fronton absent.");
        StyleBackglass.Apply();
        var root = display.transform;
        var back = root.Find("Fond").GetComponent<Image>();
        back.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Backglass.png");
        back.type = UnityEngine.UI.Image.Type.Simple;
        back.color = new Color(.72f, .72f, .80f);
        foreach (string card in new[] { "CarteMission", "CarteBilles", "CarteRecord" })
            root.Find(card).GetComponent<Image>().color = new Color(.135f, .105f, .31f, .94f);
        Paint(Gold, "ScoreValue", "BallsValue", "ScoreFeedbackValue");
        Paint(Cream, "HighScoreValue", "MessageValue", "MissionsValue");
        Paint(Rgb(186, 184, 236), "HighScoreLabel", "BallsLabel", "MissionsLabel", "MultiplierValue");
        root.Find("FiletAccent").GetComponent<Image>().color = Cyan;
        var step = root.Find("MissionsLabel").GetComponent<TMP_Text>();
        var progress = root.Find("MissionsValue").GetComponent<TMP_Text>();
        step.text = GalaxyVoyage.Steps[0].Goal;
        progress.text = "0 / 1";
        progress.fontSize = 44;
        return (step, progress);

        void Paint(Color color, params string[] names)
        {
            foreach (string name in names) root.Find(name).GetComponent<TMP_Text>().color = color;
        }
    }

    // ---------------------------------------------------------------- décor sans collider

    private static void BuildDecor(Transform playfield)
    {
        var old = playfield.Find(DecorName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(DecorName).transform;
        var hull = Lit("GalaxieCoque", Rgb(232, 234, 250), .25f, .60f);
        var accent = Lit("GalaxieAccent", Magenta, .2f, .6f, Magenta * .12f);
        var glass = Lit("GalaxieHublot", Cyan, .1f, .85f, Cyan * .22f);
        var solar = Lit("GalaxieSolaire", Rgb(44, 72, 190), .45f, .7f, Rgb(44, 72, 190) * .35f);
        var gold = Lit("GalaxieOr", Rgb(214, 150, 74), .75f, .62f);

        // Planète à anneaux et ses lunes, à la place de la chaudière.
        var system = Group(root, "PlaneteAnneaux", new Vector3(-2.50f, 1.0f, 15.0f), new Vector3(-12, 0, 20));
        var planet = Part(system, "Planete", Sphere, Lit("GalaxiePlaneteDecor", Rgb(150, 96, 240), .1f, .55f, Violet * .05f), Vector3.zero, Vector3.one * .62f);
        Part(system, "AnneauOr", RingMesh(), Lit("GalaxieAnneauDecor", Gold, .4f, .6f, Gold * .10f), Vector3.zero, new Vector3(.54f, .20f, .54f));
        Part(system, "AnneauCyan", RingMesh(), glass, Vector3.zero, new Vector3(.66f, .12f, .66f));
        var orbit = Group(system, "Lunes", Vector3.zero, Vector3.zero);
        Part(orbit, "LuneIvoire", Sphere, hull, new Vector3(.80f, .10f, 0), Vector3.one * .13f);

        // Fusée, à la place de la souche.
        var rocket = Group(root, "Fusee", new Vector3(-3.06f, .52f, 9.20f), new Vector3(0, 20, -8));
        Part(rocket, "Fuselage", RocketMesh(), hull, Vector3.zero, Vector3.one * .80f);
        Part(rocket, "Hublot", Sphere, glass, new Vector3(0, .50f, -.135f), new Vector3(.13f, .13f, .06f));
        for (int i = 0; i < 3; i++)
        {
            var fin = Group(rocket, "Aileron" + (i + 1), Vector3.zero, new Vector3(0, i * 120 + 60, 0));
            Part(fin, "Aile", Cube, accent, new Vector3(0, .13f, .17f), new Vector3(.03f, .22f, .16f));
        }

        // Satellite, à la place du rouet.
        var satellite = Group(root, "Satellite", new Vector3(3.08f, .92f, 9.0f), new Vector3(28, -22, 14));
        Part(satellite, "Corps", Cube, gold, Vector3.zero, new Vector3(.20f, .20f, .26f));
        foreach (int side in new[] { -1, 1 })
            Part(satellite, side < 0 ? "PanneauGauche" : "PanneauDroit", Cube, solar, new Vector3(side * .27f, 0, 0), new Vector3(.28f, .02f, .22f));
        Part(satellite, "Antenne", Sphere, hull, new Vector3(0, .13f, 0), new Vector3(.17f, .06f, .17f));

        var cosmetic = root.gameObject.AddComponent<GalaxyCosmetic>();
        Assign(cosmetic, ("planet", planet), ("moonOrbit", orbit));
        // Enfant du plateau, qui se recale au lancement ; les cotes ci-dessus restent en unités monde.
        root.SetParent(playfield, true);
        if (root.GetComponentsInChildren<UnityEngine.Collider>(true).Length > 0)
            throw new InvalidOperationException("[Galaxie] Le décor ne doit porter aucun collider.");
    }

    private static Transform Group(Transform parent, string name, Vector3 position, Vector3 euler)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        group.localEulerAngles = euler;
        return group;
    }

    private static Mesh Sphere => Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
    private static Mesh Cube => Resources.GetBuiltinResource<Mesh>("Cube.fbx");

    private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
        part.SetParent(parent, false);
        part.localPosition = position;
        part.localScale = scale;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }

    private static Mesh RingMesh() => Lathe("GalaxieAnneau.asset", 72, Enumerable.Range(0, 13)
        .Select(i => i * Mathf.PI / 6f).Select(a => new Vector2(1f + .055f * Mathf.Cos(a), .055f * Mathf.Sin(a))).ToArray());

    private static Mesh RocketMesh() => Lathe("GalaxieFusee.asset", 28, new[]
    {
        new Vector2(0, 0), new Vector2(.10f, 0), new Vector2(.12f, .06f), new Vector2(.17f, .22f), new Vector2(.185f, .42f),
        new Vector2(.17f, .62f), new Vector2(.125f, .80f), new Vector2(.06f, .94f), new Vector2(0, 1.02f),
    });

    /// <summary>Solide de révolution autour de Y, profil du bas vers le haut (ou en boucle).</summary>
    private static Mesh Lathe(string file, int sides, Vector2[] profile)
    {
        var mesh = Asset(file, () => new Mesh());
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int s = 0; s <= sides; s++)
        {
            float angle = s * 2f * Mathf.PI / sides;
            foreach (var p in profile) vertices.Add(new Vector3(Mathf.Cos(angle) * p.x, p.y, Mathf.Sin(angle) * p.x));
        }
        int n = profile.Length;
        for (int s = 0; s < sides; s++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = s * n + i, b = a + n;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>Le boss : cœur noir, disque d'accrétion incliné. À l'échelle locale d'un bumper (mètres).</summary>
    private static GameObject BlackHolePrefab()
    {
        string path = Generated + "/GalaxieTrouNoir.prefab";
        var root = new GameObject("GalaxieTrouNoir").transform;
        try
        {
            var black = Lit("GalaxieTrouNoirCoeur", Color.black, 0f, .05f);
            var fire = Lit("GalaxieAccretion", Orange * .2f, 0f, .4f, Orange * 1.1f);
            var glow = Lit("GalaxieAccretionInterne", Gold * .2f, 0f, .4f, Gold * 1.2f);
            Part(root, "Socle", RingMesh(), fire, new Vector3(0, .004f, 0), new Vector3(.026f, .02f, .026f));
            Part(root, "Coeur", Sphere, black, new Vector3(0, .034f, 0), Vector3.one * .036f);
            // « Head » : nom animé par IndustriesAutomateFx.
            var disk = Group(root, "Head", new Vector3(0, .034f, 0), new Vector3(24, 0, 10));
            Part(disk, "DisqueInterne", RingMesh(), glow, Vector3.zero, new Vector3(.0212f, .010f, .0212f));
            Part(disk, "DisqueMedian", RingMesh(), fire, Vector3.zero, new Vector3(.0250f, .010f, .0250f));
            Part(disk, "DisqueExterne", RingMesh(), Lit("GalaxieAccretionExterne", Magenta * .2f, 0f, .4f, Magenta * .8f),
                Vector3.zero, new Vector3(.0285f, .008f, .0285f));
            return PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        }
        finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
    }

    // ---------------------------------------------------------------- règles

    private static void ConfigureEngine(IndustriesVpeGame engine, Transform playfield)
    {
        var theme = Asset("GalaxieTheme.asset", ScriptableObject.CreateInstance<VpeTableTheme>);
        theme.tableName = "Vosges Mania — Galaxie";
        theme.firstBank = "LYRE"; theme.secondBank = "ORION"; theme.bothBanks = "LYRE ET ORION";
        theme.bankLoaded = "{0} ALLUMÉE · PRENEZ LA RAMPE";
        theme.bankProcessed = "{0} EN ROUTE · VISEZ LE TROU DE VER";
        theme.bothProcessed = "{0} EN ROUTE · VISEZ LE TROU DE VER";
        theme.delivered = "TROU DE VER +{0}";
        theme.multiballStart = "ALIGNEMENT GALACTIQUE · MULTIBALL";
        theme.multiballGoal = "MULTIBALL · VISEZ LE TROU DE VER";
        theme.multiballEnd = "FIN DU MULTIBALL · UNE BILLE EN JEU";
        theme.jackpot = "JACKPOT STELLAIRE +{0}";
        theme.bossStart = "TROU NOIR OUVERT · FRAPPEZ-LE";
        theme.bossHit = "TROU NOIR TOUCHÉ";
        theme.bossDefeated = "TROU NOIR REFERMÉ";
        theme.ballSaved = "BILLE SAUVÉE !";
        EditorUtility.SetDirty(theme);

        // Une sortie au-dessus de chaque couloir du haut, tournée vers le joueur.
        var exits = playfield.Find("SortiesTrouDeVer");
        if (exits == null)
        {
            exits = Group(playfield, "SortiesTrouDeVer", Vector3.zero, Vector3.zero);
            foreach (string lane in new[] { "sw9", "sw7", "sw8", "sw6" })
            {
                var trigger = playfield.GetComponentsInChildren<TriggerComponent>(true).First(t => t.name == lane).transform;
                var local = playfield.InverseTransformPoint(trigger.position);
                Group(exits, "Sortie_" + lane, new Vector3(local.x, 0f, local.z + .022f), new Vector3(0, 180, 0));
            }
        }
        var serialized = new SerializedObject(engine);
        var config = CopyOf((IndustriesConfig)serialized.FindProperty("config").objectReferenceValue, "GalaxieConfig.asset");
        Assign(engine, ("config", config), ("theme", theme), ("automateModel", BlackHolePrefab()),
            ("objectivesText", null), ("nextShotText", null));
        serialized.Update();
        SetArray(serialized, "wormholeExits", exits.Cast<Transform>());
        var audio = engine.GetComponent<IndustriesAudio>();
        if (audio != null) Assign(audio, ("config", config));
    }

    private static void ConfigureOdyssey(Scene scene, IndustriesVpeGame engine, Renderer[] rings,
        (TMP_Text step, TMP_Text progress) texts)
    {
        var odyssey = UnityEngine.Object.FindAnyObjectByType<GalaxyOdyssey>();
        if (odyssey == null) odyssey = new GameObject(OdysseyName).AddComponent<GalaxyOdyssey>();
        Assign(odyssey, ("engine", engine), ("stepText", texts.step), ("progressText", texts.progress),
            ("game", UnityEngine.Object.FindAnyObjectByType<GameManager>()),
            ("score", UnityEngine.Object.FindAnyObjectByType<ScoreManager>()));
        var serialized = new SerializedObject(odyssey);
        SetArray(serialized, "planetRings", rings);
        var colors = serialized.FindProperty("planetColors");
        colors.arraySize = Planets.Length;
        for (int i = 0; i < Planets.Length; i++) colors.GetArrayElementAtIndex(i).colorValue = Planets[i].color;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureMusic()
    {
        var manager = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicAsset);
        if (manager == null || clip == null) { Debug.LogWarning("[Galaxie] Ambiance musicale non posée."); return; }
        Assign(manager, ("musicClip", clip));
    }

    private static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes;
        if (scenes.All(s => s.path != GalaxyScene))
            EditorBuildSettings.scenes = scenes.Append(new EditorBuildSettingsScene(GalaxyScene, true)).ToArray();
    }

    // ---------------------------------------------------------------- utilitaires

    private static void Assign(Component target, params (string field, UnityEngine.Object value)[] values)
    {
        var serialized = new SerializedObject(target);
        foreach (var (field, value) in values)
        {
            var property = serialized.FindProperty(field);
            if (property == null) throw new MissingFieldException(target.GetType().Name, field);
            property.objectReferenceValue = value;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(SerializedObject serialized, string field, IEnumerable<UnityEngine.Object> values)
    {
        var array = serialized.FindProperty(field);
        var items = values.ToArray();
        array.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
}
