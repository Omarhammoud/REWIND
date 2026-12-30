using System;
using System.IO;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Keeps the profile as JSON on the device. Each save is written to a temporary file and swapped
    /// in, and the previous one is kept as a backup, so a crash or full disk cannot lose progress.
    /// </summary>
    public static class SaveSystem
    {
        static string s_path;
        static Profile s_profile;

        static string FilePath => s_path ??= Path.Combine(Application.persistentDataPath, "profile.json");

        public static Profile Profile => s_profile ??= Load();

        /// <summary>Switches to another file, for tests.</summary>
        public static void UseFile(string path)
        {
            s_path = path;
            s_profile = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => s_profile = null; // when domain reload is off

        public static void Save()
        {
            string temporary = FilePath + ".tmp", backup = FilePath + ".bak";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(Profile));
                if (File.Exists(FilePath))
                {
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(FilePath, backup);
                }
                File.Move(temporary, FilePath); // if this never happens, loading finds the backup
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Progress could not be saved: " + e.Message);
            }
        }

        static Profile Load()
        {
            Profile profile = Read(FilePath) ?? Read(FilePath + ".bak");
            if (profile != null) return profile;
            // Carry over what the first prototypes stored.
            return new Profile { BestScore = PlayerPrefs.GetInt("rewind.bestScore", 0), Shards = PlayerPrefs.GetInt("rewind.shards", 0) };
        }

        static Profile Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                Profile p = JsonUtility.FromJson<Profile>(File.ReadAllText(path));
                return p != null && p.Version > 0 ? p : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning($"Could not read {Path.GetFileName(path)}: {e.Message}");
                return null;
            }
        }
    }
}
