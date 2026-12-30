using UnityEngine;

namespace Rewind.Game
{
    public static class SaveSystem
    {
        const string BestKey = "rewind.best";

        public static int BestMetres
        {
            get => PlayerPrefs.GetInt(BestKey, 0);
            set { PlayerPrefs.SetInt(BestKey, value); PlayerPrefs.Save(); }
        }
    }
}
