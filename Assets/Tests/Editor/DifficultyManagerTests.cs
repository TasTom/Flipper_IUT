using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DifficultyManagerTests
{
    private static readonly Type ManagerType =
        Type.GetType("DifficultyManager, Assembly-CSharp", throwOnError: true);

    private static readonly Type DifficultyType =
        ManagerType.GetNestedType("Difficulte", BindingFlags.Public);

    private static readonly FieldInfo KeyField =
        ManagerType.GetField("PreferenceKey", BindingFlags.Public | BindingFlags.Static);

    private static readonly MethodInfo LoadMethod =
        ManagerType.GetMethod("LoadSavedDifficulty", BindingFlags.Static | BindingFlags.Public);

    private static readonly MethodInfo SaveMethod =
        ManagerType.GetMethod("SaveDifficulty", BindingFlags.Static | BindingFlags.Public);

    private static readonly MethodInfo NextMethod =
        ManagerType.GetMethod("Next", BindingFlags.Static | BindingFlags.Public);

    private static string Key => (string)KeyField.GetRawConstantValue();
    private bool hadSavedValue;
    private int savedValue;

    [SetUp]
    public void SetUp()
    {
        hadSavedValue = PlayerPrefs.HasKey(Key);
        savedValue = hadSavedValue ? PlayerPrefs.GetInt(Key) : 0;
        PlayerPrefs.DeleteKey(Key);
    }

    [TearDown]
    public void TearDown()
    {
        if (hadSavedValue) PlayerPrefs.SetInt(Key, savedValue);
        else PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }

    [Test]
    public void CycleNoviceStandardExpert()
    {
        Assert.AreEqual("Standard", Next(Level("Novice")).ToString());
        Assert.AreEqual("Expert", Next(Level("Standard")).ToString());
        Assert.AreEqual("Novice", Next(Level("Expert")).ToString());
    }

    [Test]
    public void SauvegardeEtRelitLeNiveau()
    {
        Assert.AreEqual("Standard", Load(Level("Standard")).ToString());
        Save(Level("Expert"));
        Assert.AreEqual("Expert", Load(Level("Standard")).ToString());
        Save(Level("Novice"));
        Assert.AreEqual("Novice", Load(Level("Expert")).ToString());
    }

    [Test]
    public void ValeurCorrompueRetombeSurLeRepli()
    {
        PlayerPrefs.SetInt(Key, 99);
        Assert.AreEqual("Standard", Load(Level("Standard")).ToString());
        Assert.AreEqual("Expert", Load(Level("Expert")).ToString());
    }

    [Test]
    public void ValeurInvalideNonEnregistree()
    {
        Save(Enum.ToObject(DifficultyType, 99));
        Assert.IsFalse(PlayerPrefs.HasKey(Key));
    }

    private static object Level(string name) => Enum.Parse(DifficultyType, name);
    private static object Load(object fallback) => LoadMethod.Invoke(null, new object[] { fallback });
    private static void Save(object value) => SaveMethod.Invoke(null, new object[] { value });
    private static object Next(object value) => NextMethod.Invoke(null, new object[] { value });
}
