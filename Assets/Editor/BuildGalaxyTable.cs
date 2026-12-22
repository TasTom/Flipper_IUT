using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Construit la table Galaxie (thème espace / étoiles) à partir du socle physique validé de
/// Vosges Mania, puis l'ajoute au menu principal et aux Build Settings.
///
/// Le script est idempotent : relancé, il réapplique le thème sur la scène Galaxie existante sans
/// recréer le projet ni casser les réglages déjà posés. Il enregistre les scènes générées.
/// Menu : Flipper > Galaxie > Construire la table Galaxie.
/// </summary>
public static class BuildGalaxyTable
{
    private const string SourceScene = "Assets/Scenes/VosgesMania.unity";
    private const string GalaxyScene = "Assets/Scenes/Galaxie.unity";
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const string ArtFolder = "Assets/Art/Galaxie";
    private const string AudioFolder = "Assets/Audio/Galaxie";
    private const string MusicAsset = AudioFolder + "/AmbianceGalaxie.wav";
    private const string GeneratedFolder = "Assets/Generated/Galaxie";
    private const string ErrorLog = "Tools/unity/out/galaxie-build-error.txt";

    private sealed class GalaxyMaterials
    {
        public Material playfield;
        public Material cabinet;
        public Material enamel;
        public Material accentCyan;
        public Material deepSpace;
        public Material ivory;
        public Material flipper;
        public Material target;
        public Material bumperGold;
        public Material bumperCyan;
        public Material bumperMagenta;
        public Material controlsCard;
        public Material rulesCard;
        public Material sky;
        public Material planet;
        public Material ringGold;
        public Material ringCyan;
        public Material moonCyan;
        public Material moonMagenta;
        public Material starCream;
        public Material starCyan;
    }

    [MenuItem("Flipper/Galaxie/Construire la table Galaxie")]
    public static void BuildFromMenu()
    {
        try
        {
            BuildAll();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    public static void BuildBatch()
    {
        int code = 0;
        try
        {
            BuildAll();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Directory.CreateDirectory(Path.GetDirectoryName(ErrorLog) ?? ".");
            File.AppendAllText(ErrorLog, exception + Environment.NewLine);
            code = 1;
        }

        EditorApplication.Exit(code);
    }

    public static void BuildAll()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] Quitter le mode Play avant de construire Galaxie.");
        }

        Directory.CreateDirectory(GeneratedFolder);
        Directory.CreateDirectory("Tools/unity/out");
        AssetDatabase.Refresh();

        ConfigureArt();
        ConfigureAudio();
        GalaxyMaterials materials = CreateMaterials();

        if (!File.Exists(GalaxyScene))
        {
            bool copied = AssetDatabase.CopyAsset(SourceScene, GalaxyScene);
            if (!copied)
            {
                throw new InvalidOperationException("[BuildGalaxyTable] Impossible de copier VosgesMania vers Galaxie.");
            }

            AssetDatabase.Refresh();
        }

        Scene scene = EditorSceneManager.OpenScene(GalaxyScene, OpenSceneMode.Single);
        ApplyTheme(scene, materials);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        UpdateMainMenu();
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BuildGalaxyTable] Galaxie construite, thème spatial appliqué, menu et Build Settings mis à jour.");
    }

    // ------------------------------------------------------------------ art & matériaux

    private static void ConfigureArt()
    {
        ConfigureTexture("GalaxiePlayfield.png", TextureImporterType.Default, TextureWrapMode.Clamp, true, 2048, 8);
        ConfigureTexture("GalaxieSky.png", TextureImporterType.Default, TextureWrapMode.Repeat, false, 2048, 1);
        ConfigureTexture("GalaxieBackglass.png", TextureImporterType.Sprite, TextureWrapMode.Clamp, false, 2048, 1);
        ConfigureTexture("GalaxieControlsCard.png", TextureImporterType.Default, TextureWrapMode.Clamp, true, 2048, 4);
        ConfigureTexture("GalaxieRulesCard.png", TextureImporterType.Default, TextureWrapMode.Clamp, true, 2048, 4);
    }

    private static void ConfigureTexture(string file, TextureImporterType type, TextureWrapMode wrap,
                                         bool mipmaps, int maxSize, int aniso)
    {
        string path = ArtFolder + "/" + file;
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("[BuildGalaxyTable] Texture manquante : " + path +
                                            ". Lancer Tools/galaxie/generate_art.py.");
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] Importeur introuvable pour " + path);
        }

        importer.textureType = type;
        importer.sRGBTexture = true;
        importer.wrapMode = wrap;
        importer.mipmapEnabled = mipmaps;
        importer.maxTextureSize = maxSize;
        importer.anisoLevel = aniso;
        importer.textureCompression = file.Contains("Card")
            ? TextureImporterCompression.Uncompressed
            : TextureImporterCompression.CompressedHQ;
        importer.alphaIsTransparency = false;
        if (type == TextureImporterType.Sprite)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
        }

        importer.SaveAndReimport();
    }

    private static void ConfigureAudio()
    {
        if (!File.Exists(MusicAsset))
        {
            throw new FileNotFoundException("[BuildGalaxyTable] Ambiance Galaxie manquante : " + MusicAsset +
                                            ". Lancer Tools/galaxie/generate_audio.py.");
        }

        AssetDatabase.ImportAsset(MusicAsset, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(MusicAsset) as AudioImporter;
        if (importer != null)
        {
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
    }

    private static void ThemeMusic(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicAsset);
        AudioManager manager = UnityEngine.Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
        if (clip == null || manager == null)
        {
            Debug.LogWarning("[BuildGalaxyTable] Ambiance Galaxie ou AudioManager introuvable : musique d'origine conservée.");
            return;
        }

        var serialized = new SerializedObject(manager);
        SerializedProperty music = serialized.FindProperty("musicClip");
        if (music != null)
        {
            music.objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);
        }

        // L'ancienne source de Vosges ne doit pas jouer en même temps que la piste Galaxie.
        Transform legacy = FindTransform(scene, "BackgroundMusic");
        AudioSource legacySource = legacy != null ? legacy.GetComponent<AudioSource>() : null;
        if (legacySource != null)
        {
            legacySource.playOnAwake = false;
            EditorUtility.SetDirty(legacySource);
        }
    }

    private static GalaxyMaterials CreateMaterials()
    {
        Texture2D playfield = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/GalaxiePlayfield.png");
        Texture2D controls = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/GalaxieControlsCard.png");
        Texture2D rules = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/GalaxieRulesCard.png");
        Texture2D skyTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/GalaxieSky.png");
        if (playfield == null || controls == null || rules == null || skyTexture == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] Textures Galaxie non importées (art manquant ou réimport en échec).");
        }

        var m = new GalaxyMaterials
        {
            playfield = Lit("GalaxiePlayfield_Mat", Color.white, 0.02f, 0.42f, new Color(0.28f, 0.28f, 0.28f), playfield, playfield),
            cabinet = Lit("GalaxieCabinet_Mat", new Color(0.035f, 0.03f, 0.11f), 0.05f, 0.30f),
            enamel = Lit("GalaxieEnamel_Mat", new Color(0.09f, 0.055f, 0.26f), 0.10f, 0.38f),
            accentCyan = Lit("GalaxieAccentCyan_Mat", new Color(0.05f, 0.26f, 0.42f), 0.10f, 0.40f),
            deepSpace = Lit("GalaxieDeepSpace_Mat", new Color(0.020f, 0.016f, 0.065f), 0.04f, 0.28f),
            ivory = Lit("GalaxieIvory_Mat", new Color(0.60f, 0.64f, 0.88f), 0.05f, 0.38f),
            flipper = Lit("GalaxieFlipper_Mat", new Color(1.0f, 0.56f, 0.16f), 0.15f, 0.48f, new Color(0.16f, 0.06f, 0.01f)),
            target = Lit("GalaxieTarget_Mat", new Color(0.16f, 0.82f, 1.0f), 0.15f, 0.50f, new Color(0.05f, 0.36f, 0.52f)),
            bumperGold = Lit("GalaxieBumperGold_Mat", new Color(1.0f, 0.62f, 0.20f), 0.35f, 0.72f, new Color(0.72f, 0.30f, 0.05f) * 1.6f),
            bumperCyan = Lit("GalaxieBumperCyan_Mat", new Color(0.18f, 0.78f, 1.0f), 0.35f, 0.72f, new Color(0.08f, 0.48f, 0.82f) * 1.6f),
            bumperMagenta = Lit("GalaxieBumperMagenta_Mat", new Color(1.0f, 0.28f, 0.66f), 0.35f, 0.72f, new Color(0.72f, 0.12f, 0.48f) * 1.6f),
            controlsCard = Lit("GalaxieControlsCard_Mat", Color.white, 0.0f, 0.25f, new Color(0.35f, 0.35f, 0.35f), controls, controls),
            rulesCard = Lit("GalaxieRulesCard_Mat", Color.white, 0.0f, 0.25f, new Color(0.35f, 0.35f, 0.35f), rules, rules),
            planet = Lit("GalaxiePlanet_Mat", new Color(0.34f, 0.24f, 0.82f), 0.3f, 0.78f, new Color(0.10f, 0.06f, 0.30f)),
            ringGold = Lit("GalaxieRingGold_Mat", new Color(0.98f, 0.74f, 0.28f), 0.45f, 0.72f, new Color(0.65f, 0.42f, 0.12f) * 1.4f),
            ringCyan = Lit("GalaxieRingCyan_Mat", new Color(0.22f, 0.82f, 1.0f), 0.35f, 0.72f, new Color(0.10f, 0.50f, 0.78f) * 1.3f),
            moonCyan = Lit("GalaxieMoonCyan_Mat", new Color(0.30f, 0.85f, 1.0f), 0.25f, 0.68f, new Color(0.12f, 0.55f, 0.80f) * 1.3f),
            moonMagenta = Lit("GalaxieMoonMagenta_Mat", new Color(1.0f, 0.36f, 0.72f), 0.25f, 0.68f, new Color(0.72f, 0.18f, 0.48f) * 1.3f),
            starCream = Lit("GalaxieStarCream_Mat", new Color(1.0f, 0.94f, 0.78f), 0.2f, 0.5f, new Color(1.0f, 0.86f, 0.58f) * 2.2f),
            starCyan = Lit("GalaxieStarCyan_Mat", new Color(0.72f, 0.94f, 1.0f), 0.2f, 0.5f, new Color(0.44f, 0.82f, 1.0f) * 2.2f),
            sky = Sky("GalaxieSky_Mat", skyTexture)
        };
        return m;
    }

    private static Material Lit(string name, Color color, float metallic, float smoothness,
                                Color? emission = null, Texture2D baseMap = null, Texture2D emissionMap = null)
    {
        string path = GeneratedFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
        }

        material.name = name;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (baseMap != null)
        {
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_MainTex", baseMap);
        }

        if (emission.HasValue && emission.Value.maxColorComponent > 0.001f)
        {
            material.SetColor("_EmissionColor", emission.Value);
            if (emissionMap != null)
            {
                material.SetTexture("_EmissionMap", emissionMap);
            }

            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material Sky(string name, Texture2D texture)
    {
        string path = GeneratedFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Skybox/Panoramic");
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        material.name = name;
        material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Exposure")) material.SetFloat("_Exposure", 0.95f);
        if (material.HasProperty("_Rotation")) material.SetFloat("_Rotation", 0f);
        if (material.HasProperty("_Mapping")) material.SetFloat("_Mapping", 1f);
        if (material.HasProperty("_ImageType")) material.SetFloat("_ImageType", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // ------------------------------------------------------------------ thème de la scène

    private static void ApplyTheme(Scene scene, GalaxyMaterials m)
    {
        // Motifs montagneux / forêt / campus : masqués au profit du décor spatial.
        SetActive(scene, "PinballTable/MiniatureScenery", false);
        SetActive(scene, "PinballTable/QualityScenery", false);
        SetActive(scene, "PinballTable/ReferencePlayfield/VosgesRidgelines", false);
        foreach (string path in new[]
                 {
                     "PinballTable/VosgesPresentation/01_NavyPrint",
                     "PinballTable/VosgesPresentation/02_TopographicContours",
                     "PinballTable/VosgesPresentation/03_VosgesSilhouette",
                     "PinballTable/VosgesPresentation/04_IceMarkings",
                     "PinballTable/VosgesPresentation/05_AmberMarkings",
                     "PinballTable/VosgesPresentation/06_SnowPeaks",
                     "PinballTable/VosgesPresentation/StudioGround"
                 })
        {
            SetRenderersEnabled(scene, path, false);
        }

        RemapMaterials(scene, m);
        ThemeBumperCaps(scene, m);
        LocalizeTexts(scene);
        ThemeBackglass(scene);
        ThemeLightGroups(scene);
        BuildCenterpiece(scene, m);
        BuildOriginalMechanics(scene, m);
        ThemeMusic(scene);
        ThemeLighting(scene, m);
        LocalizeComponents(scene);
        VerifyTheme(scene);
    }

    private static void RemapMaterials(Scene scene, GalaxyMaterials m)
    {
        var map = new Dictionary<string, Material>
        {
            ["PlayfieldPrint_PBR"] = m.playfield,
            ["EnamelMidnight_PBR"] = m.cabinet,
            ["EnamelMidnight"] = m.cabinet,
            ["EnamelShell_PBR"] = m.cabinet,
            ["ForestEnamel_PBR"] = m.enamel,
            ["ForestEnamel"] = m.enamel,
            ["EnamelPetrol"] = m.enamel,
            ["ForestPlastic_PBR"] = m.enamel,
            ["Teal"] = m.accentCyan,
            ["PlayfieldBlue_Mat"] = m.deepSpace,
            ["Playfield_Mat"] = m.deepSpace,
            ["Playfield"] = m.deepSpace,
            ["Ice_Mat"] = m.deepSpace,
            ["Snow"] = m.deepSpace,
            ["FlipperOrange_Mat_PBR"] = m.flipper,
            ["FlipperOrange_Mat"] = m.flipper,
            ["TargetYellow_Mat"] = m.target,
            ["NeutralControlsCard"] = m.controlsCard,
            ["NeutralRulesCard"] = m.rulesCard,
            ["Flipper_Left_Base_Finish"] = m.cabinet,
            ["Flipper_Right_Base_Finish"] = m.cabinet,
            ["WarmIvory_PBR"] = m.ivory,
            ["WarmIvory"] = m.ivory,
            ["IvoryPrint_PBR"] = m.ivory,
            ["Ivory"] = m.ivory,
        };

        int changedRenderers = 0;
        foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material[] mats = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material old = mats[i];
                if (old == null)
                {
                    continue;
                }

                Material replacement;
                if (old.name.StartsWith("BumperRed_Mat", StringComparison.Ordinal))
                {
                    replacement = BumperMaterial(renderer.transform, m);
                }
                else if (old.name == "FrontonEcran_Mat")
                {
                    replacement = m.cabinet;
                }
                else
                {
                    map.TryGetValue(old.name, out replacement);
                }

                if (replacement != null && replacement != old)
                {
                    mats[i] = replacement;
                    changed = true;
                }
            }

            if (changed)
            {
                renderer.sharedMaterials = mats;
                changedRenderers++;
            }
        }

        Debug.Log($"[BuildGalaxyTable] Matériaux remappés sur {changedRenderers} renderers.");
    }

    private static void ThemeBumperCaps(Scene scene, GalaxyMaterials m)
    {
        (string path, Material material)[] bumpers =
        {
            ("PinballTable/Gameplay/Bumper_01", m.bumperGold),
            ("PinballTable/Gameplay/Bumper_02", m.bumperCyan),
            ("PinballTable/Gameplay/Bumper_03", m.bumperMagenta),
        };

        foreach (var bumper in bumpers)
        {
            Transform host = FindTransform(scene, bumper.path);
            if (host == null) continue;
            foreach (Renderer renderer in host.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.IndexOf("Bumper Cap", StringComparison.OrdinalIgnoreCase) < 0) continue;
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == m.ivory)
                    {
                        mats[i] = bumper.material;
                    }
                }

                renderer.sharedMaterials = mats;
            }
        }
    }

    private static Material BumperMaterial(Transform transform, GalaxyMaterials m)
    {
        for (Transform t = transform; t != null; t = t.parent)
        {
            string name = t.name;
            if (name.StartsWith("Bumper_01")) return m.bumperGold;
            if (name.StartsWith("Bumper_02")) return m.bumperCyan;
            if (name.StartsWith("Bumper_03")) return m.bumperMagenta;
        }

        return m.bumperMagenta;
    }

    private static void LocalizeTexts(Scene scene)
    {
        var replacements = new Dictionary<string, string>
        {
            ["PinballTable/VosgesPresentation/Brand"] = "GALAXIE",
            ["PinballTable/VosgesPresentation/BrandSubtitle"] = "O D Y S S É E",
            ["PinballTable/VosgesPresentation/Origin"] = "SECTEUR 7  /  VOIE LACTÉE",
            ["PinballTable/VosgesPresentation/Semestre"] = "UN VOYAGE. TROIS BILLES.",
            ["PinballTable/VosgesPresentation/Instructions"] = "VISEZ LES ÉTOILES ALLUMÉES\nENCHAÎNEZ LES ORBITES",
            ["PinballTable/VosgesPresentation/LaunchHint"] = "MAINTENIR\nRELÂCHER\nLANCER",
            ["PinballTable/VosgesPresentation/VosgesShot"] = "NÉBULEUSE",
            ["PinballTable/VosgesPresentation/IutShot"] = "SUPERNOVA",
            ["PinballTable/VosgesPresentation/BumperBank"] = "LES TROIS SOLEILS",
            ["PinballTable/VosgesPresentation/ProjetFinal"] = "TROU NOIR",
            ["PinballTable/VosgesPresentation/TargetLabel_0"] = "SIRIUS",
            ["PinballTable/VosgesPresentation/TargetLabel_1"] = "VÉGA",
            ["PinballTable/VosgesPresentation/TargetLabel_2"] = "RIGEL",
            ["PinballTable/VosgesPresentation/TargetLabel_3"] = "ORION",
            ["PinballTable/VosgesPresentation/TargetLabel_4"] = "SUPERNOVA",
            ["PinballTable/VosgesPresentation/TargetLabel_5"] = "COMÈTE",
            ["PinballTable/VosgesPresentation/ReturnLabel_Left"] = "ORBITE",
            ["PinballTable/VosgesPresentation/ReturnLabel_Right"] = "ORBITE",
            ["PinballTable/VosgesPresentation/OutlaneLabel_Left"] = "VIDE",
            ["PinballTable/VosgesPresentation/OutlaneLabel_Right"] = "VIDE",

            ["PinballTable/ReferencePlayfield/Title"] = "GALAXIE\n<size=62%>O D Y S S É E</size>",
            ["PinballTable/ReferencePlayfield/Rules"] = "6 ÉTOILES  •  2 ORBITES  •  3 BILLES",
            ["PinballTable/ReferencePlayfield/ApronTitle"] = "GALAXIE  /  SECTEUR 7",
            ["PinballTable/ReferencePlayfield/Return_Left"] = "ORBITE",
            ["PinballTable/ReferencePlayfield/Return_Right"] = "ORBITE",
            ["PinballTable/ReferencePlayfield/Out_Left"] = "VIDE",
            ["PinballTable/ReferencePlayfield/Out_Right"] = "VIDE",
            ["PinballTable/ReferencePlayfield/Shot_Vosges"] = "NÉBULEUSE",
            ["PinballTable/ReferencePlayfield/Shot_IUT"] = "SUPERNOVA",
            ["PinballTable/ReferencePlayfield/ProfessionalArt/FinalProjectLegend"] = "TROU NOIR",
            ["PinballTable/ReferencePlayfield/ProfessionalArt/SlingLegend_Left"] = "G A L A X I E",
            ["PinballTable/ReferencePlayfield/ProfessionalArt/SlingLegend_Right"] = "O D Y",
            ["PinballTable/ReferencePlayfield/ProfessionalArt/ApronEdition"] = "GALAXIE  /  ÉDITION COSMIQUE",
            ["PinballTable/ReferencePlayfield/FlowRefinement/ApronBrand"] = "GALAXIE  /  ODYSSÉE",
            ["PinballTable/ReferencePlayfield/FlowRefinement/ApronRules"] = "6 ÉTOILES     2 ORBITES     3 BILLES",
            ["PinballTable/ReferencePlayfield/FlowRefinement/ApronControls"] = "Q / A : GAUCHE          D : DROITE",

            ["PinballTable/Gameplay/Slingshot_Left/SlingLegend_Left"] = "NÉBULEUSE",
            ["PinballTable/Gameplay/Slingshot_Right/SlingLegend_Right"] = "GALAXIE",
            ["PinballTable/Gameplay/TopLanes/Rollover_01/LaneLetter"] = "G",
            ["PinballTable/Gameplay/TopLanes/Rollover_02/LaneLetter"] = "A",
            ["PinballTable/Gameplay/TopLanes/Rollover_03/LaneLetter"] = "L",
            ["PinballTable/Gameplay/Target_Matieres_01/RewardLabel"] = "SIRIUS",
            ["PinballTable/Gameplay/Target_Matieres_02/RewardLabel"] = "VÉGA",
            ["PinballTable/Gameplay/Target_Matieres_03/RewardLabel"] = "RIGEL",
            ["PinballTable/Gameplay/Target_Java_01/RewardLabel"] = "COMÈTE",
            ["PinballTable/Gameplay/Target_Projet_01/RewardLabel"] = "SUPERNOVA",
            ["PinballTable/Gameplay/Target_Cafe_01/RewardLabel"] = "ORION",
            ["PinballTable/Gameplay/Matieres_Integration/Matières"] = "ÉTOILES À ALLUMER",
            ["PinballTable/Gameplay/Objectifs_Integration/Objectifs"] = "OBJECTIFS",
            ["PinballTable/Rails/MechanismRevision/LockLegend"] = "SAS / LOCK",
            ["PinballTable/Rails/MechanismRevision/MagnetLegend"] = "AIMANT • ORION",

            ["PinballTable/Backglass/MissionsLabel"] = "DÉCOLLAGE",
            ["PinballTable/Backglass/MessageValue"] = "ESPACE : CHARGER ET LANCER",
            ["Canvas/GameOver_Panel/GameOver_Title"] = "FIN DE VOYAGE",
            ["Canvas/GameOver_Panel/GameOver_Prompt"] = "APPUYER SUR ENTRÉE POUR REPARTIR !",
        };

        foreach (var pair in replacements)
        {
            Transform target = FindTransform(scene, pair.Key);
            if (target == null)
            {
                Debug.LogWarning("[BuildGalaxyTable] Texte introuvable : " + pair.Key);
                continue;
            }

            TMP_Text text = target.GetComponent<TMP_Text>();
            if (text == null)
            {
                Debug.LogWarning("[BuildGalaxyTable] Aucun TMP_Text sur : " + pair.Key);
                continue;
            }

            text.text = pair.Value;
            EditorUtility.SetDirty(text);
        }

        // Les libellés hérités « Matières » et « Objectifs » occupent exactement la même
        // position dans la scène Vosges : superposés, ils forment un texte illisible.
        // Galaxie n'en garde qu'un, explicite, et désactive l'autre.
        SetActive(scene, "PinballTable/Gameplay/Objectifs_Integration/Objectifs", false);
        SetTextColor(scene, "PinballTable/Gameplay/Matieres_Integration/Matières", new Color32(246, 196, 96, 255));

        // Quelques accents de couleur pour détacher les libellés du fond spatial.
        SetTextColor(scene, "PinballTable/VosgesPresentation/Brand", new Color32(246, 196, 96, 255));
        SetTextColor(scene, "PinballTable/VosgesPresentation/BrandSubtitle", new Color32(140, 232, 255, 255));
        SetTextColor(scene, "PinballTable/VosgesPresentation/Origin", new Color32(190, 196, 255, 255));
        SetTextColor(scene, "PinballTable/VosgesPresentation/VosgesShot", new Color32(140, 232, 255, 255));
        SetTextColor(scene, "PinballTable/VosgesPresentation/IutShot", new Color32(255, 150, 210, 255));
        SetTextColor(scene, "PinballTable/VosgesPresentation/ProjetFinal", new Color32(255, 150, 210, 255));
        SetTextColor(scene, "PinballTable/ReferencePlayfield/Shot_Vosges", new Color32(140, 232, 255, 255));
        SetTextColor(scene, "PinballTable/ReferencePlayfield/Shot_IUT", new Color32(255, 150, 210, 255));
    }

    private static void ThemeBackglass(Scene scene)
    {
        Transform fond = FindTransform(scene, "PinballTable/Backglass/Fond");
        Image fondImage = fond != null ? fond.GetComponent<Image>() : null;
        Sprite galaxySprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "/GalaxieBackglass.png");
        if (fondImage != null)
        {
            if (galaxySprite != null)
            {
                fondImage.sprite = galaxySprite;
                fondImage.color = Color.white;
            }
            else
            {
                fondImage.color = new Color(0.045f, 0.03f, 0.13f, 1f);
            }

            EditorUtility.SetDirty(fondImage);
        }

        Color panel = new Color(0.11f, 0.09f, 0.29f, 0.92f);
        Color lavender = new Color32(166, 198, 255, 255);
        Color cream = new Color32(245, 240, 255, 255);
        Color gold = new Color32(248, 200, 98, 255);
        Color cyan = new Color32(98, 232, 255, 255);

        SetImageColor(scene, "PinballTable/Backglass/FiletAccent", cyan);
        foreach (string card in new[] { "CarteMission", "CarteBilles", "CarteRecord" })
        {
            SetImageColor(scene, "PinballTable/Backglass/" + card, panel);
        }

        SetTextColor(scene, "PinballTable/Backglass/ScoreGhost", new Color(0.08f, 0.06f, 0.22f, 1f));
        foreach (string label in new[] { "HighScoreLabel", "BallsLabel", "MissionsLabel", "MultiplierValue" })
        {
            SetTextColor(scene, "PinballTable/Backglass/" + label, lavender);
        }

        foreach (string value in new[] { "HighScoreValue", "MessageValue", "MissionsValue" })
        {
            SetTextColor(scene, "PinballTable/Backglass/" + value, cream);
        }

        foreach (string value in new[] { "ScoreValue", "BallsValue", "ScoreFeedbackValue" })
        {
            SetTextColor(scene, "PinballTable/Backglass/" + value, gold);
        }
    }

    private static void ThemeLightGroups(Scene scene)
    {
        int tinted = 0;
        foreach (PinballLightGroup group in UnityEngine.Object.FindObjectsByType<PinballLightGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var serialized = new SerializedObject(group);
            SerializedProperty colorProperty = serialized.FindProperty("color");
            if (colorProperty == null)
            {
                continue;
            }

            Color color = colorProperty.colorValue;
            if (color.g > color.r * 1.25f && color.g > color.b * 1.05f)
            {
                colorProperty.colorValue = new Color(0.25f, 0.85f, 1f, 1f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(group);
                tinted++;
            }
        }

        if (tinted > 0)
        {
            Debug.Log($"[BuildGalaxyTable] {tinted} groupe(s) de lampes passés du vert au cyan spatial.");
        }
    }

    private static void BuildCenterpiece(Scene scene, GalaxyMaterials m)
    {
        Transform table = FindTransform(scene, "PinballTable");
        if (table == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] PinballTable introuvable dans Galaxie.");
        }

        Transform previous = FindChild(table, "GalaxieCenterpiece");
        if (previous != null)
        {
            UnityEngine.Object.DestroyImmediate(previous.gameObject);
        }

        var root = new GameObject("GalaxieCenterpiece");
        root.transform.SetParent(table, false);
        root.transform.localPosition = new Vector3(0.9f, 1.12f, 15.48f);
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        GameObject planet = VisualPrimitive(root.transform, "Planete", PrimitiveType.Sphere,
            Vector3.zero, new Vector3(12f, 18f, 0f), new Vector3(0.9f, 0.9f, 0.9f), m.planet);

        Mesh ringMesh = EnsureRingMesh();
        GameObject ringGold = VisualMesh(root.transform, "Anneau_Or", ringMesh, m.ringGold,
            new Vector3(0f, 0.02f, 0f), new Vector3(22f, 0f, 16f), new Vector3(0.86f, 0.78f, 0.86f));
        VisualMesh(root.transform, "Anneau_Cyan", ringMesh, m.ringCyan,
            new Vector3(0f, 0.02f, 0f), new Vector3(25f, 0f, 12f), new Vector3(1.04f, 0.62f, 1.04f));

        var orbit = new GameObject("Orbite_Lunes");
        orbit.transform.SetParent(root.transform, false);
        VisualPrimitive(orbit.transform, "Lune_Cyan", PrimitiveType.Sphere,
            new Vector3(0.86f, 0.25f, 0.10f), Vector3.zero, Vector3.one * 0.15f, m.moonCyan);
        VisualPrimitive(orbit.transform, "Lune_Magenta", PrimitiveType.Sphere,
            new Vector3(-0.76f, -0.12f, 0.30f), Vector3.zero, Vector3.one * 0.11f, m.moonMagenta);
        VisualPrimitive(orbit.transform, "Lune_Cristal", PrimitiveType.Sphere,
            new Vector3(0.05f, -0.20f, -0.82f), Vector3.zero, Vector3.one * 0.085f, m.ivory);

        var twinklers = new List<Transform>();
        (Vector3 position, float size, Material material)[] stars =
        {
            (new Vector3(-1.25f, 0.30f, -0.15f), 0.075f, m.starCream),
            (new Vector3(1.28f, -0.10f, 0.10f), 0.060f, m.starCyan),
            (new Vector3(-0.60f, 0.62f, -0.48f), 0.052f, m.starCyan),
            (new Vector3(0.55f, 0.55f, 0.52f), 0.058f, m.starCream),
            (new Vector3(-0.22f, -0.44f, 0.78f), 0.045f, m.starCyan),
            (new Vector3(0.72f, -0.32f, -0.68f), 0.042f, m.starCream),
        };
        for (int i = 0; i < stars.Length; i++)
        {
            GameObject star = VisualPrimitive(root.transform, "Etoile_" + (i + 1), PrimitiveType.Sphere,
                stars[i].position, Vector3.zero, Vector3.one * stars[i].size, stars[i].material);
            twinklers.Add(star.transform);
        }

        var cosmetic = root.AddComponent<GalaxyCosmetic>();
        var so = new SerializedObject(cosmetic);
        so.FindProperty("planet").objectReferenceValue = planet.transform;
        so.FindProperty("moonOrbit").objectReferenceValue = orbit.transform;
        SerializedProperty twinkleProp = so.FindProperty("twinklers");
        twinkleProp.arraySize = twinklers.Count;
        for (int i = 0; i < twinklers.Count; i++)
        {
            twinkleProp.GetArrayElementAtIndex(i).objectReferenceValue = twinklers[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cosmetic);

        // Aucun collider dans la colonie décorative : la physique de la bille reste intacte.
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }

        if (ringGold == null) Debug.LogWarning("[BuildGalaxyTable] Anneau décoratif non créé.");
    }

    /// <summary>
    /// Pose les mécaniques propres à Galaxie, absentes de Vosges Mania et d'Industries :
    /// les trois balises d'alignement autour de la planète, le trou de ver entre l'entrée et la
    /// sortie du loop, et le compteur de comète branché sur le spinner. Aucun collider n'est
    /// ajouté : les déclencheurs existants du loop et des bumpers restent la seule physique.
    /// </summary>
    private static void BuildOriginalMechanics(Scene scene, GalaxyMaterials m)
    {
        Transform table = FindTransform(scene, "PinballTable");
        if (table == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] PinballTable introuvable pour les mécaniques Galaxie.");
        }

        Transform previous = FindChild(table, "GalaxieMechanics");
        if (previous != null)
        {
            UnityEngine.Object.DestroyImmediate(previous.gameObject);
        }

        var root = new GameObject("GalaxieMechanics");
        root.transform.SetParent(table, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        // Trois soleils = trois balises autour de la planète, alignées sur les couleurs des bumpers.
        (string path, Color color, Vector3 beaconPosition, Material material)[] suns =
        {
            ("PinballTable/Gameplay/Bumper_01", new Color(1.00f, 0.62f, 0.20f), new Vector3(0.10f, 1.45f, 14.95f), m.bumperGold),
            ("PinballTable/Gameplay/Bumper_02", new Color(0.18f, 0.78f, 1.00f), new Vector3(0.90f, 1.85f, 14.55f), m.bumperCyan),
            ("PinballTable/Gameplay/Bumper_03", new Color(1.00f, 0.28f, 0.66f), new Vector3(1.70f, 1.45f, 14.95f), m.bumperMagenta),
        };

        var sunComponents = new Bumper[suns.Length];
        var beaconRenderers = new Renderer[suns.Length];
        for (int i = 0; i < suns.Length; i++)
        {
            Transform host = FindTransform(scene, suns[i].path);
            sunComponents[i] = host != null ? host.GetComponent<Bumper>() : null;
            if (sunComponents[i] == null)
            {
                Debug.LogWarning("[BuildGalaxyTable] Soleil introuvable pour la supernova : " + suns[i].path);
            }

            GameObject beacon = VisualPrimitive(root.transform, "Balise_" + (i + 1), PrimitiveType.Sphere,
                suns[i].beaconPosition, Vector3.zero, Vector3.one * 0.20f, suns[i].material);
            beaconRenderers[i] = beacon.GetComponent<Renderer>();
        }

        var supernova = root.AddComponent<GalaxySupernova>();
        var supernovaSerialized = new SerializedObject(supernova);
        SetObjectArray(supernovaSerialized.FindProperty("suns"), sunComponents);
        SetObjectArray(supernovaSerialized.FindProperty("beacons"), beaconRenderers);
        SerializedProperty colors = supernovaSerialized.FindProperty("beaconColors");
        if (colors != null)
        {
            colors.arraySize = suns.Length;
            for (int i = 0; i < suns.Length; i++)
            {
                colors.GetArrayElementAtIndex(i).colorValue = suns[i].color;
            }
        }

        supernovaSerialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(supernova);

        // Trou de ver : deux anneaux lumineux aux deux bouches du loop, sans aucun collider.
        Transform entryHost = FindTransform(scene, "PinballTable/Gameplay/Loop_At_Entry");
        Transform exitHost = FindTransform(scene, "PinballTable/Gameplay/Loop_At_Exit");
        LoopGate entryGate = entryHost != null ? entryHost.GetComponent<LoopGate>() : null;
        LoopGate exitGate = exitHost != null ? exitHost.GetComponent<LoopGate>() : null;
        Mesh ringMesh = EnsureRingMesh();

        Vector3 entryPosition = entryHost != null ? entryHost.localPosition + Vector3.up * 0.08f : new Vector3(-3.70f, 0.36f, 14.40f);
        Vector3 exitPosition = exitHost != null ? exitHost.localPosition + Vector3.up * 0.08f : new Vector3(2.98f, 0.36f, 14.40f);
        GameObject entryRing = VisualMesh(root.transform, "Portail_Entree", ringMesh, m.ringCyan,
            entryPosition, Vector3.zero, Vector3.one * 0.62f);
        GameObject exitRing = VisualMesh(root.transform, "Portail_Sortie", ringMesh, m.moonMagenta,
            exitPosition, Vector3.zero, Vector3.one * 0.62f);

        var wormhole = root.AddComponent<GalaxyWormhole>();
        var wormholeSerialized = new SerializedObject(wormhole);
        wormholeSerialized.FindProperty("entryGate").objectReferenceValue = entryGate;
        wormholeSerialized.FindProperty("exitGate").objectReferenceValue = exitGate;
        wormholeSerialized.FindProperty("entryRing").objectReferenceValue = entryRing.GetComponent<Renderer>();
        wormholeSerialized.FindProperty("exitRing").objectReferenceValue = exitRing.GetComponent<Renderer>();
        wormholeSerialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(wormhole);
        if (entryGate == null || exitGate == null)
        {
            Debug.LogWarning("[BuildGalaxyTable] Bouches du loop introuvables : trou de ver incomplet.");
        }

        // Comète de feu : le spinner existant alimente la mission dédiée de Galaxie.
        Transform spinnerHost = FindTransform(scene, "PinballTable/Gameplay/Spinner/Spinner_Blade");
        Spinner spinner = spinnerHost != null ? spinnerHost.GetComponent<Spinner>() : null;
        var comet = root.AddComponent<GalaxyCometTracker>();
        var cometSerialized = new SerializedObject(comet);
        cometSerialized.FindProperty("spinner").objectReferenceValue = spinner;
        cometSerialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(comet);
        if (spinner == null)
        {
            Debug.LogWarning("[BuildGalaxyTable] Spinner introuvable : comète de feu inactive.");
        }

        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }
    }

    private static void SetObjectArray(SerializedProperty property, UnityEngine.Object[] values)
    {
        if (property == null)
        {
            return;
        }

        property.arraySize = values != null ? values.Length : 0;
        for (int i = 0; i < property.arraySize; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values != null ? values[i] : null;
        }
    }

    private static Mesh EnsureRingMesh()
    {
        string path = GeneratedFolder + "/GalaxieAnneau.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            return existing;
        }

        const int majorSegments = 72;
        const int minorSegments = 10;
        const float majorRadius = 1f;
        const float minorRadius = 0.055f;

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        for (int i = 0; i <= majorSegments; i++)
        {
            float u = i / (float)majorSegments;
            float theta = u * Mathf.PI * 2f;
            Vector3 center = new Vector3(Mathf.Cos(theta) * majorRadius, 0f, Mathf.Sin(theta) * majorRadius);
            Vector3 normalOut = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
            for (int j = 0; j <= minorSegments; j++)
            {
                float v = j / (float)minorSegments;
                float phi = v * Mathf.PI * 2f;
                Vector3 normal = normalOut * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi);
                vertices.Add(center + normal * minorRadius);
                normals.Add(normal.normalized);
                uvs.Add(new Vector2(u * 8f, v));
            }
        }

        int stride = minorSegments + 1;
        for (int i = 0; i < majorSegments; i++)
        {
            for (int j = 0; j < minorSegments; j++)
            {
                int a = i * stride + j;
                int b = a + stride;
                int c = a + 1;
                int d = b + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }
        }

        var mesh = new Mesh { name = "GalaxieAnneau" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject VisualPrimitive(Transform parent, string name, PrimitiveType type,
        Vector3 localPosition, Vector3 localEuler, Vector3 localScale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Collider collider = go.GetComponent<Collider>();
        if (collider != null)
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }

        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return go;
    }

    private static GameObject VisualMesh(Transform parent, string name, Mesh mesh, Material material,
        Vector3 localPosition, Vector3 localEuler, Vector3 localScale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;
        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go;
    }

    private static void ThemeLighting(Scene scene, GalaxyMaterials m)
    {
        RenderSettings.skybox = m.sky;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.32f, 0.50f);
        RenderSettings.fog = false;

        Camera camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (camera != null)
        {
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.012f, 0.008f, 0.045f, 1f);
            EditorUtility.SetDirty(camera);
        }
    }

    private static void LocalizeComponents(Scene scene)
    {
        foreach (string path in new[] { "PinballTable/Gameplay/Ramp_Vosges_In", "PinballTable/Gameplay/Ramp_Vosges_Out" })
        {
            Transform target = FindTransform(scene, path);
            RampGate gate = target != null ? target.GetComponent<RampGate>() : null;
            if (gate != null) SetPrivateString(gate, "displayName", "RAMPE NÉBULEUSE");
        }

        foreach (string path in new[] { "PinballTable/Gameplay/Ramp_IUT_In", "PinballTable/Gameplay/Ramp_IUT_Out" })
        {
            Transform target = FindTransform(scene, path);
            RampGate gate = target != null ? target.GetComponent<RampGate>() : null;
            if (gate != null) SetPrivateString(gate, "displayName", "RAMPE SUPERNOVA");
        }

        foreach (string path in new[] { "PinballTable/Gameplay/Loop_At_Entry", "PinballTable/Gameplay/Loop_At_Exit" })
        {
            Transform target = FindTransform(scene, path);
            LoopGate loop = target != null ? target.GetComponent<LoopGate>() : null;
            if (loop != null) SetPrivateString(loop, "displayName", "TROU DE VER");
        }

        Transform topLanes = FindTransform(scene, "PinballTable/Gameplay/TopLanes");
        RolloverSet set = topLanes != null ? topLanes.GetComponent<RolloverSet>() : null;
        if (set != null) SetPrivateString(set, "nom", "VOIES STELLAIRES");

        Transform kickback = FindTransform(scene, "PinballTable/Gameplay/Kickback_Left");
        Kickback kick = kickback != null ? kickback.GetComponent<Kickback>() : null;
        if (kick != null) SetPrivateString(kick, "message", "GRAVITÉ SAUVÉE !");
    }

    private static void VerifyTheme(Scene scene)
    {
        string[] forbidden = { "VOSGES", "IUT", "CAFÉ", "MATIÈRES", "SEMESTRE", "CAMPUS", "SOMMETS", "SAINT-DIÉ" };
        var leftovers = new List<string>();
        foreach (TMP_Text text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (text == null || string.IsNullOrEmpty(text.text)) continue;
            string upper = text.text.ToUpperInvariant();
            if (forbidden.Any(word => upper.Contains(word)))
            {
                leftovers.Add(PathOf(text.transform) + " = " + text.text.Replace("\n", "\\n"));
            }
        }

        if (leftovers.Count > 0)
        {
            Debug.LogWarning("[BuildGalaxyTable] Textes encore marqués Vosges/IUT :\n" + string.Join("\n", leftovers));
        }

        foreach (Collider collider in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (collider != null && collider.transform.IsChildOf(FindTransform(scene, "PinballTable/GalaxieCenterpiece")))
            {
                Debug.LogWarning("[BuildGalaxyTable] Collider inattendu dans le décor Galaxie : " + PathOf(collider.transform));
            }
        }
    }

    // ------------------------------------------------------------------ menu & build settings

    private static void UpdateMainMenu()
    {
        Scene menu = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        MainMenuController controller = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        if (controller == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] MainMenuController introuvable dans MainMenu.");
        }

        var controllerSo = new SerializedObject(controller);
        SerializedProperty sceneField = controllerSo.FindProperty("galaxyScene");
        if (sceneField != null)
        {
            sceneField.stringValue = "Galaxie";
            controllerSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        Transform panel = FindTransform(menu, "Canvas/MenuPrincipal");
        if (panel == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] Canvas/MenuPrincipal introuvable dans MainMenu.");
        }

        Transform galaxy = FindChild(panel, "Btn_Galaxy");
        if (galaxy == null)
        {
            Transform template = FindChild(panel, "Btn_Scores");
            if (template == null)
            {
                throw new InvalidOperationException("[BuildGalaxyTable] Bouton modèle Btn_Scores introuvable.");
            }

            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, panel);
            clone.name = "Btn_Galaxy";
            galaxy = clone.transform;
        }

        Transform play = FindChild(panel, "Btn_Play");
        if (play != null)
        {
            galaxy.SetSiblingIndex(Mathf.Min(play.GetSiblingIndex() + 1, panel.childCount - 1));
        }

        galaxy.SetAsLastSibling();
        // StyleMainMenu repositionne les enfants par nom ; l'ordre n'influe que sur le rendu.
        var button = galaxy.GetComponent<Button>();
        if (button == null)
        {
            throw new InvalidOperationException("[BuildGalaxyTable] Btn_Galaxy n'a pas de composant Button.");
        }

        button.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(button.onClick, controller.PlayGalaxy);
        EditorUtility.SetDirty(button);

        StyleMainMenu.Apply();
        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);
    }

    private static void UpdateBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => string.Equals(s.path, GalaxyScene, StringComparison.OrdinalIgnoreCase)))
        {
            scenes.Add(new EditorBuildSettingsScene(GalaxyScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[BuildGalaxyTable] Scène Galaxie ajoutée aux Build Settings.");
        }
    }

    // ------------------------------------------------------------------ utilitaires scène

    private static void SetActive(Scene scene, string path, bool active)
    {
        Transform target = FindTransform(scene, path);
        if (target == null)
        {
            Debug.LogWarning("[BuildGalaxyTable] Objet introuvable : " + path);
            return;
        }

        if (target.gameObject.activeSelf != active)
        {
            target.gameObject.SetActive(active);
        }
    }

    private static void SetRenderersEnabled(Scene scene, string path, bool enabled)
    {
        Transform target = FindTransform(scene, path);
        if (target == null)
        {
            Debug.LogWarning("[BuildGalaxyTable] Objet introuvable : " + path);
            return;
        }

        foreach (Renderer renderer in target.GetComponents<Renderer>())
        {
            renderer.enabled = enabled;
            EditorUtility.SetDirty(renderer);
        }
    }

    private static void SetImageColor(Scene scene, string path, Color color)
    {
        Transform target = FindTransform(scene, path);
        Image image = target != null ? target.GetComponent<Image>() : null;
        if (image == null) return;
        image.color = color;
        EditorUtility.SetDirty(image);
    }

    private static void SetTextColor(Scene scene, string path, Color color)
    {
        Transform target = FindTransform(scene, path);
        TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;
        if (text == null) return;
        text.color = color;
        EditorUtility.SetDirty(text);
    }

    private static void SetPrivateString(UnityEngine.Object target, string property, string value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty prop = serialized.FindProperty(property);
        if (prop == null)
        {
            Debug.LogWarning($"[BuildGalaxyTable] Champ '{property}' introuvable sur {target.GetType().Name}.");
            return;
        }

        prop.stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static Transform FindTransform(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        Transform current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0])
            {
                current = root.transform;
                break;
            }
        }

        if (current == null)
        {
            return null;
        }

        for (int i = 1; i < parts.Length; i++)
        {
            current = FindChild(current, parts[i]);
            if (current == null)
            {
                return null;
            }
        }

        return current;
    }

    private static Transform FindChild(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == name)
            {
                return child;
            }
        }

        return null;
    }

    private static string PathOf(Transform transform)
    {
        var parts = new List<string>();
        for (Transform t = transform; t != null; t = t.parent)
        {
            parts.Add(t.name);
        }

        parts.Reverse();
        return string.Join("/", parts);
    }
}
