using UnityEngine;

/// <summary>
/// Vocabulaire d'une table VPE. Les valeurs par défaut sont celles d'Industries : sans thème
/// assigné, <see cref="IndustriesVpeGame"/> parle exactement comme avant.
/// </summary>
[CreateAssetMenu(menuName = "Vosges Mania/Thème de table VPE", fileName = "TableTheme")]
public sealed class VpeTableTheme : ScriptableObject
{
    public string tableName = "Vosges Mania — Industries";
    [Header("Les deux banques de trois cibles")]
    public string firstBank = "BOIS";
    public string secondBank = "TEXTILE";
    public string bothBanks = "BOIS ET TEXTILE";
    [Tooltip("{0} = nom de la banque")] public string bankLoaded = "{0} CHARGÉ · VISER LA RAMPE";
    [Header("Rampe et scoop")]
    [Tooltip("{0} = nom de la banque")] public string bankProcessed = "{0} TRANSFORMÉ · VISER LIVRAISON";
    public string bothProcessed = "{0} TRANSFORMÉS · VISER LIVRAISON";
    [Tooltip("{0} = points")] public string delivered = "LIVRAISON +{0}";
    [Header("Multiball")]
    public string multiballStart = "DOUBLE LIVRAISON · MULTIBALL";
    public string multiballGoal = "MULTIBALL · VISEZ LE SCOOP";
    public string multiballEnd = "FIN DU MULTIBALL · UNE BILLE EN JEU";
    [Tooltip("{0} = points")] public string jackpot = "JACKPOT +{0}";
    [Header("Boss (Bumper3)")]
    public string bossStart = "AUTOMATE DÉRÉGLÉ · VISEZ LE BUMPER ROUGE";
    public string bossHit = "AUTOMATE TOUCHÉ";
    public string bossDefeated = "AUTOMATE ARRÊTÉ";
    [Header("Divers")]
    public string ballSaved = "BILLE SAUVÉE !";
}
