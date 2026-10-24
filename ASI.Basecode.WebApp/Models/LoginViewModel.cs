using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ASI.Basecode.WebApp.Models
{
    /// <summary>
    /// Login View Model
    /// </summary>
    public class LoginViewModel
    {
        /// <summary>Student ID / User ID</summary>
        [JsonPropertyName("userId")]
        [Required(ErrorMessage = "Student ID is required.")]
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
