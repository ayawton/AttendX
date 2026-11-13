using ASI.Basecode.Services.ServiceModels.Security;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ASI.Basecode.Services.ServiceModels
{
    public class OrganizationRegisterViewModel
    {
        [Required(ErrorMessage = "Organization name is required.")]
        [StringLength(150, ErrorMessage = "Organization name cannot exceed 150 characters.")]
        public string OrganizationName { get; set; }

        [Required(ErrorMessage = "Course / Program is required.")]
        [StringLength(150, ErrorMessage = "Course / Program cannot exceed 150 characters.")]
        public string Course { get; set; }

        [Required(ErrorMessage = "Mission and description is required.")]
        [StringLength(2000, ErrorMessage = "Description cannot exceed 2,000 characters.")]
        public string Description { get; set; }

        // An organization account stands on its own: it is not tied to a student or a representative.
        // These two stay optional so an organization may still record a contact person, but they are not asked at registration.
        [StringLength(100, ErrorMessage = "First name cannot exceed 100 characters.")]
        public string FirstName { get; set; }

        [StringLength(100, ErrorMessage = "Last name cannot exceed 100 characters.")]
        public string LastName { get; set; }

        [Required(ErrorMessage = "Contact email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        [StringLength(150, ErrorMessage = "Contact email cannot exceed 150 characters.")]
        public string ContactEmail { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be 8 to 100 characters.")]
        [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must contain at least one letter and one number.")]
        public string Password { get; set; }

        [Required(ErrorMessage = "Confirmation password is required.")]
        [Compare("Password", ErrorMessage = "Password and Confirmation Password must match.")]
        public string ConfirmPassword { get; set; }

        /// <summary>
        /// List of courses that already have an organization registered.
        /// </summary>
        public List<string> TakenCourses { get; set; } = new List<string>();

        /// <summary>Three to five recovery questions and hashed answers, collected at registration.</summary>
        public List<SecurityAnswerInput> SecurityAnswers { get; set; } = new List<SecurityAnswerInput>();

        /// <summary>Curated questions shown in the recovery-question dropdowns.</summary>
        public List<SecurityQuestionOption> SecurityQuestionOptions { get; set; } = new List<SecurityQuestionOption>();

        public static readonly IReadOnlyList<string> AvailableCourses = new List<string>
        {
            "Bachelor of Science in Computer Science",
            "Bachelor of Science in Information Technology",
            "Bachelor of Science in Information Systems",
            "Bachelor of Science in Software Engineering",
            "Bachelor of Science in Computer Engineering",
            "Bachelor of Science in Business Administration"
        };
    }
}
