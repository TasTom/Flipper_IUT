using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using VisualPinball.Unity;

/// <summary>Modèles, impressions et lumières de « Galaxie — Horizon ». Décor sans collision.</summary>
public static partial class BuildHorizonTable
{
    private const string Art = "Assets/Art/Horizon/", Model = "Assets/Models/Horizon/Horizon.fbx", Generated = "Assets/Generated/Horizon/";
    private static readonly Color Ink = Rgb(7, 19, 32), Ember = Rgb(232, 92, 36), Cream = Rgb(250, 220, 172), Teal = Rgb(38, 140, 140);

    static partial void Decorate(GameObject root, Transform playfield, HorizonLayout layout)
    {
        ImportArt();
        var materials = Materials();
        HidePhysicsMeshes(playfield);
        var decor = PlaceModel(playfield, materials);
        PaintVpeParts(playfield, materials);
        var docked = DockedBalls(playfield, Find(decor, "Station_Anneau"), materials);
        var lights = Lights(playfield, layout);
        FrameCamera(root);
        PaintInterface();

        var engine = new SerializedObject(root.GetComponent<HorizonVpeGame>());
        Fill(engine.FindProperty("dockedBalls"), docked);
        engine.ApplyModifiedPropertiesWithoutUndo();

        var show = new GameObject("HorizonSpectacle").AddComponent<HorizonShow>();
        Renderer R(string name) => Find(decor, name)?.GetComponent<Renderer>();
        Assign(show, ("table", root.GetComponent<HorizonVpeGame>()), ("surface", playfield), ("disc", Find(decor, "Disque")), ("hole", Find(decor, "TrouNoir")),
            ("stationWheel", Find(decor, "Station_Anneau")), ("holeLight", lights[0]), ("discLight", lights[1]), ("asteroidLight", lights[2]),
            ("holeRenderer", R("TrouNoir")), ("discRenderer", R("Disque")), ("archRenderer", R("Arche")),
            ("ballMaterial", materials["Chrome"]), ("trailMaterial", Trail()));
        var serialized = new SerializedObject(show);
        var inserts = decor.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Insert_")).ToArray();
        var list = serialized.FindProperty("inserts"); list.arraySize = inserts.Length;
        for (int i = 0; i < inserts.Length; i++)
        {
            list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue = inserts[i].name.Substring("Insert_".Length);
            list.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue = inserts[i];
        }
        Fill(serialized.FindProperty("planets"), new[] { "Mercure", "Venus", "Mars", "Jupiter", "Saturne" }.Select(n => (Object)R("Planete_" + n)));
        Fill(serialized.FindProperty("rocks"), Enumerable.Range(1, 3).Select(i => (Object)Find(decor, $"Asteroide_{i}_Roche")));
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ matériaux

    private static void ImportArt()
    {
        AssetDatabase.Refresh();
        foreach (string file in Directory.GetFiles(Art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            bool sprite = file.EndsWith("Fronton.png"), large = file.EndsWith("Plateau.png");
            int size = large ? 4096 : 2048;
            var type = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (importer.maxTextureSize == size && importer.anisoLevel == 8 && importer.textureType == type && importer.npotScale == TextureImporterNPOTScale.None) continue;
            importer.textureType = type;
            if (sprite) importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = size; importer.anisoLevel = 8; importer.mipmapEnabled = !sprite;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }

    private static Texture2D Image(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + ".png")
        ?? throw new FileNotFoundException("[Horizon] Image manquante : " + name + ". Lancer Tools/galaxie/horizon_art.py.");

    private static Material Lit(string name, Color color, float metallic, float smoothness, Color emission = default, Texture2D map = null, float alpha = 1f)
    {
        string path = Generated + name + "_Mat.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Directory.CreateDirectory(Generated);
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        color.a = alpha;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic); material.SetFloat("_Smoothness", smoothness);
        material.SetTexture("_BaseMap", map); material.SetTexture("_EmissionMap", map);
        material.SetColor("_EmissionColor", emission);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (alpha < 1f)
        {
            material.SetFloat("_Surface", 1f); material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material Trail()
    {
        string path = Generated + "Trainee_Mat.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetFloat("_Surface", 1f); material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Dictionary<string, Material> Materials()
    {
        var m = new Dictionary<string, Material>
        {
            ["Plateau"] = Lit("Plateau", Color.white, 0f, .5f, Color.white * .34f, Image("HorizonPlateau")),
            ["Plastiques"] = Lit("Plastiques", Color.white, 0f, .72f, Color.white * .35f, Image("HorizonPlastiques")),
            ["Galaxie"] = Lit("Galaxie", Color.white, 0f, .55f, Color.white * .3f, Image("HorizonGalaxie")),
            ["Accretion"] = Lit("Accretion", Color.white, 0f, .4f, Color.white * .9f, Image("HorizonAccretion")),
            ["Marine"] = Lit("Marine", Rgb(16, 34, 52), .35f, .66f),
            ["Filet"] = Lit("Filet", Cream * .9f, .1f, .5f, Cream * .16f),
            ["Creme"] = Lit("Creme", Cream, 0f, .6f, Cream * .08f),
            ["Braise"] = Lit("Braise", Ember, 0f, .55f, Ember * .55f),
            ["Petrole"] = Lit("Petrole", Teal, .1f, .6f, Teal * .4f),
            ["Acier"] = Lit("Acier", Rgb(208, 214, 222), .95f, .82f),
            ["Laiton"] = Lit("Laiton", Rgb(214, 160, 88), .9f, .74f),
            ["Noir"] = Lit("Noir", Rgb(4, 7, 11), .1f, .3f),
            ["Chrome"] = Lit("Chrome", Rgb(244, 246, 250), .82f, .9f, Rgb(170, 178, 190) * .42f),
            ["ClairPetrole"] = Lit("ClairPetrole", Teal, 0f, .9f, Teal * .22f, null, .34f),
            ["ClairBraise"] = Lit("ClairBraise", Ember, 0f, .9f, Ember * .2f, null, .34f),
            ["Insert"] = Lit("Insert", Cream * .3f, 0f, .7f, Color.black),
        };
        for (int i = 1; i <= 3; i++) m["Roche" + i] = Lit("Roche" + i, i == 2 ? Rgb(255, 214, 178) : i == 3 ? Rgb(190, 226, 230) : Rgb(248, 236, 226), 0f, .3f, Cream * .16f, Image("Roche"));
        foreach (string planet in new[] { "Mercure", "Venus", "Mars", "Jupiter", "Saturne" })
            m["Planete" + planet] = Lit("Planete" + planet, Color.white, 0f, .45f, Color.white * .12f, Image("Planete" + planet));
        return m;
    }

    // ------------------------------------------------------------------ pièces

    private const int PhysicsOnlyLayer = 30;

    /// <summary>VPE garde ses collisions ; ses maillages de murs, rampes et cibles laissent la place aux modèles.
    /// VPE rallume ses rendus au lancement : ils vont donc sur un calque que la caméra ne voit pas.</summary>
    private static void HidePhysicsMeshes(Transform playfield)
    {
        foreach (string group in new[] { "Walls", "Ramps", "Bumpers", "Targets" })
        {
            var parent = playfield.Find(group);
            if (parent != null) foreach (var renderer in parent.GetComponentsInChildren<Renderer>(true)) Hide(renderer);
        }
        foreach (var renderer in playfield.GetComponentsInChildren<KickerComponent>().SelectMany(k => k.GetComponentsInChildren<Renderer>(true))) Hide(renderer);
        void Hide(Renderer renderer)
        {
            renderer.gameObject.layer = PhysicsOnlyLayer;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static Transform PlaceModel(Transform playfield, Dictionary<string, Material> materials)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Model) ?? throw new FileNotFoundException("[Horizon] Modèle absent : lancer Tools/blender/build_horizon.py.");
        var decor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, playfield);
        PrefabUtility.UnpackPrefabInstance(decor, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        decor.name = "HorizonDecor";
        decor.transform.localPosition = Vector3.zero;
        foreach (var renderer in decor.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m != null && materials.TryGetValue(m.name, out var own) ? own : materials["Noir"]).ToArray();
            bool flat = renderer.name.StartsWith("Insert_") || renderer.name == "Disque" || renderer.name == "TrouNoir";
            renderer.shadowCastingMode = flat || renderer.name.StartsWith("Rampe") && !renderer.name.EndsWith("Levres")
                ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        // Les plaques des boucliers descendent avec les cibles de VPE.
        foreach (var target in playfield.GetComponentsInChildren<DropTargetComponent>())
            Find(decor.transform, target.name + "_Plaque")?.SetParent(target.transform, true);
        return decor.transform;
    }

    private static void PaintVpeParts(Transform playfield, Dictionary<string, Material> materials)
    {
        void Paint(string group, params string[] names)
        {
            var parent = playfield.Find(group);
            if (parent == null) return;
            foreach (var renderer in parent.GetComponentsInChildren<Renderer>(true))
            {
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                string name = names.Length > 1 && renderer.name.ToLowerInvariant().Contains("rubber") ? names[1] : names[0];
                renderer.sharedMaterials = Enumerable.Repeat(materials[name], slots).ToArray();
            }
        }
        Paint("Flippers", "Creme", "Braise"); Paint("Plungers", "Acier"); Paint("Gates", "Acier"); Paint("Spinners", "Braise");
        var field = playfield.GetComponent<MeshRenderer>();
        if (field == null) field = playfield.gameObject.AddComponent<MeshRenderer>();
        field.sharedMaterial = materials["Plateau"];
    }

    /// <summary>Billes capturées : posées sur l'anneau de la Station, elles tournent avec lui.</summary>
    private static Object[] DockedBalls(Transform playfield, Transform ring, Dictionary<string, Material> materials)
    {
        return Enumerable.Range(0, 3).Select(i =>
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<UnityEngine.Collider>());
            ball.name = "Amarree_" + (i + 1);
            ball.transform.SetParent(playfield, false);
            float angle = i * 120f * Mathf.Deg2Rad;
            ball.transform.localPosition = HorizonLayout.Local(422.5f + 27f * Mathf.Sin(angle), 172f - 27f * Mathf.Cos(angle), 126f);
            ball.transform.localScale = Vector3.one * .027f;
            ball.GetComponent<Renderer>().sharedMaterial = materials["Chrome"];
            ball.transform.SetParent(ring, true);
            ball.SetActive(false);
            return (Object)ball;
        }).ToArray();
    }

    // ------------------------------------------------------------------ lumière et cadrage

    private static Light[] Lights(Transform playfield, HorizonLayout layout)
    {
        var parent = new GameObject("HorizonEclairage").transform;
        parent.SetParent(playfield, false);
        Light Point(string name, float x, float y, float h, Color color, float range, float intensity)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = HorizonLayout.Local(x, y, h);
            light.type = LightType.Point; light.color = color; light.range = range * SceneScale; light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }
        var lights = new[]
        {
            Point("Lueur_TrouNoir", layout.hole[0], layout.hole[1], 40, Ember, .20f, 1.2f),
            Point("Lueur_Galaxie", layout.magnet[0], layout.magnet[1], 60, Teal, .26f, .8f),
            Point("Lueur_Asteroides", 150, 235, 70, Rgb(255, 140, 70), .2f, .6f),
            Point("Lueur_Flippers", 235, 900, 130, Rgb(255, 214, 160), .36f, 1.1f),
            Point("Lueur_Planetaire", 260, 20, 190, Cream, .42f, 1.3f),
        };
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional))
        {
            bool main = light.name == "LumierePrincipale";
            light.color = main ? Rgb(255, 238, 214) : Rgb(120, 170, 200);
            light.intensity = main ? 1.45f : .5f;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Rgb(92, 104, 120); RenderSettings.ambientEquatorColor = Rgb(52, 60, 74); RenderSettings.ambientGroundColor = Rgb(18, 22, 30);
        RenderSettings.fog = false;
        return lights;
    }

    private static void FrameCamera(GameObject root)
    {
        var camera = Camera.main;
        if (camera == null) return;
        camera.backgroundColor = Rgb(4, 10, 18);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.cullingMask &= ~(1 << PhysicsOnlyLayer);
        var frame = new GameObject("HorizonCadrage").transform;
        frame.position = new Vector3(-.04f, 0f, 2.25f);
        var viewport = camera.GetComponent<CabinetViewport>();
        if (viewport == null) return;
        Assign(viewport, ("table", frame), ("tableGeometry", root.transform));
        var serialized = new SerializedObject(viewport);
        serialized.FindProperty("horizontalLimits").vector2Value = new Vector2(-4.35f, 4.35f);
        serialized.FindProperty("lengthLimits").vector2Value = new Vector2(0f, 26.4f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        viewport.Fit();
        Bloom(camera);
    }

    /// <summary>Un halo léger sur les inserts allumés, rien sur l'affiche elle-même.</summary>
    private static void Bloom(Camera camera)
    {
        string path = Generated + "HorizonPost.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        if (!profile.TryGet<Bloom>(out var bloom))
        {
            bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.threshold.Override(.92f); bloom.intensity.Override(.55f); bloom.scatter.Override(.62f);
        EditorUtility.SetDirty(profile);
        var volume = new GameObject("HorizonPostTraitement").AddComponent<Volume>();
        volume.isGlobal = true; volume.sharedProfile = profile; volume.priority = 10f;
        camera.allowHDR = true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
    }

    /// <summary>Même interface que les autres tables, imprimée aux couleurs de celle-ci.</summary>
    private static void PaintInterface()
    {
        foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Pinball_Cabinet" || t.name == "Emblem").ToArray())
            if (go != null) go.gameObject.SetActive(false);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "HorizonFronton.png");
        foreach (var image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (image.name == "Fond" && sprite != null) { image.sprite = sprite; image.color = Color.white; }
            else if (image.name == "FiletAccent") image.color = Ember;
            else if (image.name.StartsWith("Carte")) image.color = new Color(Ink.r, Ink.g, Ink.b, .86f);
        }
        foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.transform.root.name == "GalaxiePresentation"))
            text.color = text.name.EndsWith("Label") && text.name != "MissionsLabel" ? Rgb(196, 176, 146) : Cream;
    }

    private static Transform Find(Transform parent, string name) => parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    private static void Fill(SerializedProperty array, IEnumerable<Object> values)
    {
        var items = values.ToArray();
        array.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
}
