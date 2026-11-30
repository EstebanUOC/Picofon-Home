using Picofon.Utils;

namespace Picofon.Core.Auth.DTOs
{
    public class CreateChildDTO
    {
        public string FirstName { get; set; }

        public string LastName { get; set; }

        public string BirthDate { get; set; }

        public string Disorder { get; set; }

        public int LanguagePreference { get; set; }

        // Se envía como grade_id (antes "grade", que el backend ignoraba).
        public int? GradeId { get; set; } = null;

        public int? CenterId { get; set; } = null;

        public string UserId { get; set; }

        public UserRole Relationship { get; set; }

        public bool IsAiPersonalizationEnabled { get; set; } = true;
    }
}
