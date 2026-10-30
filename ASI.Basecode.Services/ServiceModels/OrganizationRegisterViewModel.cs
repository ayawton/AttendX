using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ASI.Basecode.Services.ServiceModels
{
    public class OrganizationRegisterViewModel
    {
        /// <summary>
        /// Auto-generated Organization ID (used for login).
        /// </summary>
        public string GeneratedOrganizationId { get; set; }

        [Required(ErrorMessage = "Organization name is required.")]
        [StringLength(150, ErrorMessage = "Organization name cannot exceed 150 characters.")]
        public string OrganizationName { get; set; }

        [Required(ErrorMessage = "Course / Program is required.")]
        public string Course { get; set; }

        [Required(ErrorMessage = "Mission and description is required.")]
        public string Description { get; set; }

        [Required(ErrorMessage = "Representative first name is required.")]
        public string FirstName { get; set; }

        [Required(ErrorMessage = "Representative last name is required.")]
        public string LastName { get; set; }

        [Required(ErrorMessage = "Contact email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        public string ContactEmail { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
        public string Password { get; set; }

        [Required(ErrorMessage = "Confirmation password is required.")]
        [Compare("Password", ErrorMessage = "Password and Confirmation Password must match.")]
        public string ConfirmPassword { get; set; }

        public bool AgreeToTerms { get; set; }

        /// <summary>
        /// List of courses that already have an organization registered.
        /// </summary>
        public List<string> TakenCourses { get; set; } = new List<string>();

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

