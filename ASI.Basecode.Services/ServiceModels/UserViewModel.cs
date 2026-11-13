using ASI.Basecode.Services.ServiceModels.Security;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ASI.Basecode.Services.ServiceModels
{
    public class RegisteredCourseOrgItem
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; }
        public string Course { get; set; }
    }

    public class UserViewModel
    {
        public string UserId { get; set; }

        public string Name { get; set; }

        [Required(ErrorMessage = "First name is required.")]
        [StringLength(100, ErrorMessage = "First name cannot exceed 100 characters.")]
        public string FirstName { get; set; }

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(100, ErrorMessage = "Last name cannot exceed 100 characters.")]
        public string LastName { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid Email Address.")]
        [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Student ID Number is required.")]
        [StringLength(50, ErrorMessage = "Student ID Number cannot exceed 50 characters.")]
        public string StudentIdNumber { get; set; }

        public string StudentNumber => StudentIdNumber;

        [Required(ErrorMessage = "Course / Program is required.")]
        [StringLength(150, ErrorMessage = "Course / Program cannot exceed 150 characters.")]
        public string Program { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be 8 to 100 characters.")]
        [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must contain at least one letter and one number.")]
        public string Password { get; set; }

        [Required(ErrorMessage = "Confirmation Password is required.")]
        [Compare("Password", ErrorMessage = "Password and Confirmation Password must match.")]
        public string ConfirmPassword { get; set; }

        /// <summary>
        /// Registered course organizations shown in the Student Registration Course dropdown.
        /// </summary>
        public List<RegisteredCourseOrgItem> RegisteredCourseOrganizations { get; set; } = new List<RegisteredCourseOrgItem>();

        /// <summary>Three to five recovery questions and hashed answers, collected at registration.</summary>
        public List<SecurityAnswerInput> SecurityAnswers { get; set; } = new List<SecurityAnswerInput>();

        /// <summary>Curated questions shown in the recovery-question dropdowns.</summary>
        public List<SecurityQuestionOption> SecurityQuestionOptions { get; set; } = new List<SecurityQuestionOption>();
    }
}
