using UnityEngine;

namespace CrankToEleven
{
    public enum SwarType
    {
        Sa = 0,
        Re = 1,
        Ga = 2,
        Ma = 3,
        Pa = 4,
        Dha = 5,
        Ni = 6
    }

    public enum ComboType
    {
        None = 0,
        Ascension = 1,
        Descent = 2,
        Chord = 3
    }

    public readonly struct SwarMetadata
    {
        public readonly SwarType Type;
        public readonly string PureName;
        public readonly string VikritName;
        public readonly bool HasVikritVariant;
        public readonly float VikritPitch;
        public readonly Color PureColor;
        public readonly Color VikritColor;

        public SwarMetadata(
            SwarType type,
            string pureName,
            string vikritName,
            bool hasVikritVariant,
            float vikritPitch,
            Color pureColor,
            Color vikritColor)
        {
            Type = type;
            PureName = pureName;
            VikritName = vikritName;
            HasVikritVariant = hasVikritVariant;
            VikritPitch = vikritPitch;
            PureColor = pureColor;
            VikritColor = vikritColor;
        }
    }

    public static class SwarDatabase
    {
        public static readonly SwarMetadata[] All =
        {
            new SwarMetadata(
                SwarType.Sa, "Sa", "Resonant Sa", false, 1.0f,
                new Color(1.00f, 0.84f, 0.20f), new Color(1.00f, 0.65f, 0.10f)),
            new SwarMetadata(
                SwarType.Re, "Re", "Komal Re", true, 0.9438f,
                new Color(1.00f, 0.55f, 0.15f), new Color(1.00f, 0.25f, 0.20f)),
            new SwarMetadata(
                SwarType.Ga, "Ga", "Komal Ga", true, 0.9438f,
                new Color(0.30f, 0.92f, 0.45f), new Color(0.95f, 0.20f, 0.55f)),
            new SwarMetadata(
                SwarType.Ma, "Ma", "Tivra Ma", true, 1.0594f,
                new Color(0.20f, 0.85f, 0.95f), new Color(0.75f, 0.25f, 1.00f)),
            new SwarMetadata(
                SwarType.Pa, "Pa", "Resonant Pa", false, 1.0f,
                new Color(0.30f, 0.55f, 1.00f), new Color(0.55f, 0.35f, 1.00f)),
            new SwarMetadata(
                SwarType.Dha, "Dha", "Komal Dha", true, 0.9438f,
                new Color(0.72f, 0.35f, 1.00f), new Color(1.00f, 0.22f, 0.40f)),
            new SwarMetadata(
                SwarType.Ni, "Ni", "Resonant Ni", false, 1.0f,
                new Color(1.00f, 0.40f, 0.80f), new Color(1.00f, 0.20f, 0.50f))
        };

        public static SwarMetadata Get(SwarType swar)
        {
            int index = Mathf.Clamp((int)swar, 0, All.Length - 1);
            return All[index];
        }
    }
}
