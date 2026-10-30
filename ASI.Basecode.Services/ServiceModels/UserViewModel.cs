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
        public string FirstName { get; set; }

        [Required(ErrorMessage = "Last name is required.")]
        public string LastName { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid Email Address.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Student ID Number is required.")]
        public string StudentIdNumber { get; set; }

        public string StudentNumber => StudentIdNumber;

        [Required(ErrorMessage = "Course / Program is required.")]
        public string Program { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; }

        [Required(ErrorMessage = "Confirmation Password is required.")]
        [Compare("Password", ErrorMessage = "Password and Confirmation Password must match.")]
        public string ConfirmPassword { get; set; }

        public bool AgreeToTerms { get; set; }

        /// <summary>
        /// Registered course organizations shown in the Student Registration Course dropdown.
        /// </summary>
        public List<RegisteredCourseOrgItem> RegisteredCourseOrganizations { get; set; } = new List<RegisteredCourseOrgItem>();
    }
}
