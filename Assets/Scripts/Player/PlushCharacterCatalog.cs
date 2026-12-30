using System;
using UnityEngine;

namespace PlushWorld.Core
{
    /// <summary>
    /// Central catalog of all playable PlushWorld characters (Gira, Bento, Dino, Pipoca, Tico).
    /// Stored in Assets/Resources/PlushCharacterCatalog.asset so Lobby, Wardrobe, Networking,
    /// and Arena scenes can resolve prefabs, portraits, and metadata reliably.
    /// </summary>
    [CreateAssetMenu(fileName = "PlushCharacterCatalog", menuName = "PlushWorld/Character Catalog")]
    public class PlushCharacterCatalog : ScriptableObject
    {
        public const string ResourcesPath = "PlushCharacterCatalog";

        [Serializable]
        public class CharacterEntry
        {
            public string id;
            public string displayName;
            public string speciesLabel;
            public Color cardAccentColor = Color.white;
            public Sprite portraitSprite;
            public GameObject localPrefab;
            public GameObject networkPrefab;

            public string FullLabel => string.IsNullOrEmpty(speciesLabel)
                ? displayName
                : $"{displayName} ({speciesLabel})";
        }

        [SerializeField] private CharacterEntry[] characters = Array.Empty<CharacterEntry>();

        private static PlushCharacterCatalog _cached;

        public CharacterEntry[] Characters => characters;
        public int Count => characters != null ? characters.Length : 0;

        public static PlushCharacterCatalog LoadDefault()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<PlushCharacterCatalog>(ResourcesPath);
            }
            return _cached;
        }

        public static void ClearCache()
        {
            _cached = null;
        }

        public CharacterEntry GetEntry(int index)
        {
            if (characters == null || characters.Length == 0) return null;
            int clamped = ((index % characters.Length) + characters.Length) % characters.Length;
            return characters[clamped];
        }

        public void SetEntries(CharacterEntry[] entries)
        {
            characters = entries ?? Array.Empty<CharacterEntry>();
            _cached = this;
        }
    }
}
