using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Classement mondial des parties terminées (GDD § High score et UI).</summary>
internal static class OnlineScores
{
    internal const int Limit = 100;
    internal const string MaskedInitials = "XXX";
    private const string Endpoint = "https://wgwiquzdppexpgjxzgcl.supabase.co/rest/v1/rpc/";
    // Clé publiable Supabase : seules les fonctions SQL accordées à anon sont accessibles.
    private const string PublishableKey = "sb_publishable_exzNw1nQBzMT0OHLlbMUrA_nhDdf4g8";

    // Trois lettres seulement : on bloque les insultes, grossièretés et injures
    // courantes plutôt qu'une liste de sous-chaînes (impossible ici).
    private static readonly HashSet<string> BlockedInitials = new HashSet<string>(StringComparer.Ordinal)
    {
        "ASS", "BIT", "COK", "CON", "CUL", "CUM", "DIC", "ENC", "FAG", "FDP",
        "FTG", "FUC", "FUK", "HOE", "JIZ", "KKK", "KYS", "MER", "NIG", "NTM",
        "NUL", "NUT", "PDS", "PED", "PUT", "SAL", "SEX", "SUC", "TDC", "TIT",
        MaskedInitials,
    };

    internal static string RunTicket { get; private set; }
    private static Guid pendingRun;

    internal static IEnumerator BeginRun()
    {
        RunTicket = null;
        var run = pendingRun = Guid.NewGuid();

        // Trois tentatives, pas une : le premier appel part pendant le chargement de la scène,
        // quand le navigateur télécharge encore 90 Mo et que le réseau peut lâcher. Un ticket
        // manquant condamne la partie entière — `RunTicket` sert de clé au score final — donc
        // on réessaie pendant que le joueur commence à jouer plutôt que d'abandonner en silence.
        for (int attempt = 0; attempt < 3 && RunTicket == null; attempt++)
        {
            if (attempt > 0) yield return new WaitForSecondsRealtime(2f);

            using var request = JsonRequest("flipper_begin_run", "{}");
            yield return request.SendWebRequest();

            if (run != pendingRun) yield break;

            if (request.result == UnityWebRequest.Result.Success &&
                Guid.TryParse((request.downloadHandler?.text ?? string.Empty).Trim().Trim('"'), out var ticket))
                RunTicket = ticket.ToString();
        }

        if (RunTicket == null)
            Debug.LogWarning("[OnlineScores] Ticket de partie indisponible : le score final ne pourra " +
                             "pas être classé.");
    }

    [Serializable]
    internal sealed class Entry
    {
        public string initials = string.Empty;
        public int score = 0;
    }

    [Serializable]
    private sealed class Entries
    {
        public Entry[] items = Array.Empty<Entry>();
    }

    [Serializable]
    private sealed class Submission
    {
        public string p_run_id;
        public string p_initials;
        public int p_score;
    }

    internal static bool Qualifies(int score, Entry[] ranking)
        => score > 0 && ranking != null && (ranking.Length < Limit || score > ranking[Limit - 1].score);

    internal static bool ValidInitials(string value)
        => value != null && value.Length == 3 && Letter(value[0]) && Letter(value[1]) && Letter(value[2])
           && !BlockedInitials.Contains(value);

    internal static bool Letter(char value) => value >= 'A' && value <= 'Z';

    /// <summary>Remplace un pseudo invalide ou insultant venu de l'ancien classement.</summary>
    internal static string SanitizeInitials(string value) => ValidInitials(value) ? value : MaskedInitials;

    internal static IEnumerator Fetch(Action<Entry[]> finished)
    {
        using var request = UnityWebRequest.Get(Endpoint + "flipper_top_scores");
        Configure(request);
        yield return request.SendWebRequest();
        Entry[] entries = null;
        if (request.result == UnityWebRequest.Result.Success)
        {
            try
            {
                entries = JsonUtility.FromJson<Entries>("{\"items\":" + request.downloadHandler.text + "}")?.items;
                if (entries != null)
                {
                    foreach (var entry in entries)
                    {
                        if (entry != null) entry.initials = SanitizeInitials(entry.initials);
                    }
                }
            }
            catch (ArgumentException)
            {
                // Une réponse inattendue est traitée comme un service indisponible.
            }
        }
        finished(entries);
    }

    internal enum SubmissionResult { Accepted, OutsideTop, RejectedInitials, Rejected, Unavailable }

    internal static IEnumerator Submit(string runId, string initials, int score, Action<SubmissionResult> finished)
    {
        if (string.IsNullOrEmpty(runId) || !ValidInitials(initials))
        {
            finished(SubmissionResult.RejectedInitials);
            yield break;
        }

        string body = JsonUtility.ToJson(new Submission { p_run_id = runId, p_initials = initials, p_score = score });
        using var request = JsonRequest("flipper_submit_score", body);
        yield return request.SendWebRequest();
        string response = request.downloadHandler?.text?.Trim() ?? string.Empty;
        if (request.result == UnityWebRequest.Result.Success && bool.TryParse(response, out bool accepted))
            finished(accepted ? SubmissionResult.Accepted : SubmissionResult.OutsideTop);
        else if (request.responseCode == 400)
            finished(response.IndexOf("initials", StringComparison.OrdinalIgnoreCase) >= 0
                ? SubmissionResult.RejectedInitials
                : SubmissionResult.Rejected);
        else
            finished(SubmissionResult.Unavailable);
    }

    private static UnityWebRequest JsonRequest(string function, string body)
    {
        var request = new UnityWebRequest(Endpoint + function, "POST");
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        Configure(request);
        return request;
    }

    private static void Configure(UnityWebRequest request)
    {
        // 6 s mesurées trop courtes en WebGL : le premier appel part pendant le chargement et
        // expire, ce qui laissait la partie sans ticket.
        request.timeout = 12;
        request.SetRequestHeader("apikey", PublishableKey);
    }
}
