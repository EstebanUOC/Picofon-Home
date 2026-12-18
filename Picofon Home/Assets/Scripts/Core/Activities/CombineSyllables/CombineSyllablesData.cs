namespace Picofon.Activities.CombineSyllables
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Respuesta de GET /questions/{plan}/{niño} para Combinar sílabas (skill 5,
    /// CS judge, backend 2.5.13). Contrato en
    /// docs/generate_activities/cs-combine-syllables.md del backend.
    /// </summary>
    public class CombineSyllablesData
    {
        [JsonInclude]
        public CombineSyllablesGeneralData GeneralData { get; set; }

        [JsonInclude]
        public CombineSyllablesActivity[] Activities { get; set; }
    }

    public class CombineSyllablesGeneralData
    {
        [JsonInclude]
        public int SkillId { get; set; }

        [JsonInclude]
        public int TaskTypeId { get; set; }

        [JsonInclude]
        public int? LanguageId { get; set; }
    }

    public class CombineSyllablesActivity
    {
        [JsonInclude]
        public int ItemId { get; set; }

        /// <summary>Las dos cartas de arriba, en orden (order 1 y 2).</summary>
        [JsonInclude]
        public CombineSyllablesWord[] Parts { get; set; }

        /// <summary>Las dos opciones, ya barajadas por el backend.</summary>
        [JsonInclude]
        public CombineSyllablesWord[] Options { get; set; }
    }

    public class CombineSyllablesWord
    {
        [JsonInclude]
        public int Id { get; set; }

        [JsonInclude]
        public int Order { get; set; }

        [JsonInclude]
        public string Word { get; set; }

        [JsonInclude]
        public string SyllabifiedWord { get; set; }

        [JsonInclude]
        public string Path { get; set; }

        [JsonInclude]
        public string WordSound { get; set; }

        [JsonInclude]
        public string WordRole { get; set; }

        [JsonInclude]
        public bool IsCorrect { get; set; }
    }
}
