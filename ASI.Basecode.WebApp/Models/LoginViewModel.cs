using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ASI.Basecode.WebApp.Models
{
    /// <summary>
    /// Login details for individual and organization accounts.
    /// </summary>
    public class LoginViewModel
    {
        /// <summary>Student ID Number, Organization ID, or organization contact email</summary>
        [JsonPropertyName("userId")]
        [Required(ErrorMessage = "Enter your student ID, organization ID, or organization contact email.")]
        public string UserId { get; set; }

        /// <summary>Password</summary>
        [JsonPropertyName("password")]
        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; }

        /// <summary>Remember Me</summary>
        [JsonPropertyName("rememberMe")]
        public bool RememberMe { get; set; }
    }
}
