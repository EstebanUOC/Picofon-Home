namespace Picofon.Core.MapPath
{
    public enum ActivitySkill : byte
    {
        Initial = 1,
        Medial = 2,
        Final = 3,

        // 4 = SPS (segmentación): sus escenas no usan LevelPayload.Skill.

        /// <summary>Combinar sílabas (CS, punto 56). Su feedback es el de Segmentation.</summary>
        CombineSyllables = 5,
    }
}
