using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VisualPinball.Unity;

/// <summary>Habillage de « Galaxie — Horizon » : règles, interface du projet, visuels et lumières.</summary>
public static partial class BuildHorizonTable
{
    private const string InterfaceScene = "Assets/Scenes/Galaxie.unity";

    static partial void Dress(GameObject root, Transform playfield, HorizonLayout layout, TextAsset json)
    {
        AdoptInterface(root.scene);
        ConfigureEngine(root, playfield, layout, json);
        Decorate(root, playfield, layout);
    }

    static partial void Decorate(GameObject root, Transform playfield, HorizonLayout layout);

    /// <summary>Reprend les gestionnaires et l'interface communs du projet ; la scène source n'est pas enregistrée.</summary>
    private static void AdoptInterface(Scene target)
    {
        var source = EditorSceneManager.OpenScene(InterfaceScene, OpenSceneMode.Additive);
        try
        {
            foreach (var go in source.GetRootGameObjects().Where(g => g.name == "Managers" || g.name == "GalaxiePresentation"))
            {
                SceneManager.MoveGameObjectToScene(go, target);
                if (go.TryGetComponent<IndustriesPresentation>(out var presentation)) UnityEngine.Object.DestroyImmediate(presentation);
            }
        }
        finally { EditorSceneManager.CloseScene(source, true); }
        SceneManager.SetActiveScene(target);
    }

    private static void ConfigureEngine(GameObject root, Transform playfield, HorizonLayout layout, TextAsset json)
    {
        foreach (var old in root.GetComponents<DefaultGamelogicEngine>()) UnityEngine.Object.DestroyImmediate(old);
        var engine = root.AddComponent<HorizonVpeGame>();
        var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        TMP_Text Text(string name) => UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == name);
        Assign(engine, ("layoutJson", json), ("game", game), ("score", UnityEngine.Object.FindAnyObjectByType<ScoreManager>()),
            ("input", UnityEngine.Object.FindAnyObjectByType<InputRouter>()), ("missionTitle", Text("MissionsLabel")), ("missionGoal", Text("MissionsValue")));

        var audio = root.AddComponent<IndustriesAudio>();
        Assign(audio, ("config", AssetDatabase.LoadAssetAtPath<IndustriesConfig>("Assets/Generated/Galaxie/GalaxieConfig.asset")),
            ("game", game), ("audioManager", UnityEngine.Object.FindAnyObjectByType<AudioManager>()));
        var replay = new SerializedObject(game);
        replay.FindProperty("replayScene").stringValue = "GalaxieHorizon";
        replay.ApplyModifiedPropertiesWithoutUndo();
    }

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
}
