namespace Picofon.Core.MapPath.Models
{
    public class TherapyTemplate
    {
        public int SkillId { get; init; }

        public int Id { get; init; }

        public bool IsActive { get; init; }

        public int TaskTypeId { get; init; }

        public const int SpsSkillId = 4;

        public bool IsSps => SkillId == SpsSkillId;

        // Combinar sílabas (CS judge, punto 56). El backend lo manda con
        // mechanic BASKET; Unity lo abre en su propia escena.
        public const int CombineSyllablesSkillId = 5;

        public bool IsCombineSyllables => SkillId == CombineSyllablesSkillId;
    }
}
