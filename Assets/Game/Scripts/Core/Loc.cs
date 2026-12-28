using UnityEngine;

namespace Akik
{
    /// <summary>Two-language text. Each string carries both versions where it is used.</summary>
    public static class Loc
    {
        const string Key = "akik.english";
        static bool? english;

        public static bool English
        {
            get => english ??= PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                english = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
            }
        }

        public static string T(string id, string en) => English ? en : id;
    }

    /// <summary>A stored string in Indonesian and English.</summary>
    public readonly struct Text2
    {
        readonly string id, en;

        public Text2(string id, string en)
        {
            this.id = id;
            this.en = en;
        }

        public static implicit operator string(Text2 t) => Loc.T(t.id, t.en);
        public override string ToString() => this;
    }
}
