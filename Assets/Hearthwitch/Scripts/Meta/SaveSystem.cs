using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Saves the profile as JSON in PlayerPrefs (GDD section 13). In WebGL builds Unity keeps PlayerPrefs
    /// in the browser's IndexedDB; PlayerPrefs.Save() flushes the write so it survives closing the tab.
    /// </summary>
    public static class SaveSystem
    {
        public const string Key = "Hearthwitch.Profile.v1";

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static void Save(ProfileData profile)
        {
            if (profile == null) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            PlayerPrefs.Save();
        }

        /// <summary>Loads into a fresh profile. Returns a new empty profile when nothing is saved or the save is unreadable.</summary>
        public static ProfileData Load()
        {
            var profile = new ProfileData();
            if (!HasSave) return profile;
            try
            {
                JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), profile);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Hearthwitch: save data could not be read, starting fresh. " + e.Message);
                profile = new ProfileData();
            }
            Sanitize(profile);
            return profile;
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        /// <summary>Guards against old or hand-edited saves.</summary>
        static void Sanitize(ProfileData p)
        {
            if (p.buildingLevels == null || p.buildingLevels.Length != 5)
            {
                var fixedLevels = new int[5];
                if (p.buildingLevels != null)
                    for (int i = 0; i < Mathf.Min(5, p.buildingLevels.Length); i++) fixedLevels[i] = p.buildingLevels[i];
                p.buildingLevels = fixedLevels;
            }
            for (int i = 0; i < 5; i++) p.buildingLevels[i] = Mathf.Clamp(p.buildingLevels[i], 0, 3);
            p.herbs = Mathf.Max(0, p.herbs); p.mushrooms = Mathf.Max(0, p.mushrooms); p.crystals = Mathf.Max(0, p.crystals);
            p.population = Mathf.Max(0, p.population);
            p.infectedWaiting = Mathf.Max(0, p.infectedWaiting);
            p.assignedVillagers = Mathf.Clamp(p.assignedVillagers, 0, p.population);
        }
    }
}
