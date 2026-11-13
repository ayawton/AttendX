using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.Services.ServiceModels.Student;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// My profile: edit details, upload an avatar and change the password.
    /// </summary>
    [Authorize(Policy = "StudentWorkspace")]
    public class ProfileController : StudentControllerBase<ProfileController>
    {
        private const long MaxAvatarBytes = 2 * 1024 * 1024;
        private const string AvatarFolder = "uploads/avatars";

        private readonly IWebHostEnvironment _environment;
        private readonly ISecurityQuestionService _securityQuestions;

        public ProfileController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IStudentService studentService,
                              IWebHostEnvironment environment,
                              ISecurityQuestionService securityQuestions,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper, studentService)
        {
            _environment = environment;
            _securityQuestions = securityQuestions;
        }

        /// <summary>My profile form.</summary>
        public IActionResult Index()
        {
            var page = StudentService.GetProfile(StudentId);
            LoadRecovery(page);
            return View(page);
        }

        /// <summary>Saves name, email, phone, academic program and (optionally) a new avatar.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Update([Bind(Prefix = "Form")] ProfileFormModel form, IFormFile avatar)
        {
            form ??= new ProfileFormModel();
            string avatarError = null;
            if (avatar != null && avatar.Length > 0)
            {
                avatarError = ValidateAvatar(avatar);
                if (avatarError != null)
                {
                    ModelState.AddModelError("Avatar", avatarError);
                }
            }

            if (ModelState.IsValid)
            {
                var result = StudentService.UpdateProfile(StudentId, form);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("Form." + error.Key, error.Value);
                }

                if (result.Success)
                {
                    if (avatar != null && avatar.Length > 0)
                    {
                        SaveAvatar(avatar);
                    }
                    Success(result.Message);
                    return RedirectToAction("Index");
                }
            }

            var page = StudentService.GetProfile(StudentId);
            page.Form = form;
            LoadRecovery(page);
            return View("Index", page);
        }

        /// <summary>Saves or replaces the three to five account-recovery questions.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveSecurityQuestions([Bind(Prefix = "SecurityRecoveryForm")] SecurityQuestionSetupModel form)
        {
            form ??= new SecurityQuestionSetupModel();
            if (ModelState.IsValid)
            {
                var result = _securityQuestions.SaveQuestions(RecoveryAccountTypes.User, StudentId, form.Answers, form.CurrentPassword);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("SecurityRecoveryForm." + error.Key, error.Value);
                }

                if (result.Success)
                {
                    Success(result.Message);
                    return RedirectToAction(nameof(Index));
                }
            }

            var page = StudentService.GetProfile(StudentId);
            page.SecurityRecovery = _securityQuestions.GetForm(RecoveryAccountTypes.User, StudentId);
            page.SecurityRecoveryForm = form;
            return View("Index", page);
        }

        /// <summary>
        /// Uploads a new profile picture on its own, as soon as the student chooses a file.
        /// Does not depend on the rest of the profile form. Answers JSON to the page script,
        /// or redirects back to the profile page for a normal form post.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Avatar(IFormFile avatar)
        {
            string error = avatar == null || avatar.Length == 0 ? "Choose an image first." : ValidateAvatar(avatar);
            string url = null;

            if (error == null)
            {
                try
                {
                    url = Url.Content("~/" + SaveAvatar(avatar));
                }
                catch (Exception ex)
                {
                    HandleExceptionLog(ex, "Upload profile picture");
                    error = "We could not save your picture. Please try again.";
                }
            }

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = error == null, message = error ?? "Your profile picture was updated.", url });
            }

            if (error == null) Success("Your profile picture was updated."); else Error(error);
            return RedirectToAction("Index");
        }

        /// <summary>Changes the password after checking the current one.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ChangePassword([Bind(Prefix = "Password")] ChangePasswordModel password)
        {
            password ??= new ChangePasswordModel();
            if (ModelState.IsValid)
            {
                var result = StudentService.ChangePassword(StudentId, password);
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("Password." + error.Key, error.Value);
                }
                if (result.Success)
                {
                    Success(result.Message);
                    return RedirectToAction("Index");
                }
            }

            // Never send a password back to the browser.
            var page = StudentService.GetProfile(StudentId);
            page.Password = new ChangePasswordModel();
            LoadRecovery(page);
            return View("Index", page);
        }

        private void LoadRecovery(ProfilePageViewModel page)
        {
            page.SecurityRecovery = _securityQuestions.GetForm(RecoveryAccountTypes.User, StudentId);
            page.SecurityRecoveryForm.Answers = page.SecurityRecovery.Questions
                .Select(question => new SecurityAnswerInput { QuestionId = question.QuestionId })
                .ToList();
        }

        private static string ValidateAvatar(IFormFile file)
        {
            if (file.Length > MaxAvatarBytes)
            {
                return "Choose an image that is 2 MB or smaller.";
            }
            if (DetectImageType(file) == null)
            {
                return "Use a PNG, JPEG or WebP image.";
            }
            return null;
        }

        /// <summary>Looks at the first bytes of the file rather than trusting its name.</summary>
        private static string DetectImageType(IFormFile file)
        {
            var header = new byte[12];
            using (var stream = file.OpenReadStream())
            {
                var read = stream.Read(header, 0, header.Length);
                if (read < 12) return null;
            }
            if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47) return ".png";
            if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) return ".jpg";
            if (header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P') return ".webp";
            return null;
        }

        /// <summary>Saves the file under wwwroot/uploads/avatars and returns its path relative to wwwroot.</summary>
        private string SaveAvatar(IFormFile file)
        {
            var extension = DetectImageType(file);
            var folder = Path.Combine(_environment.WebRootPath, "uploads", "avatars");
            Directory.CreateDirectory(folder);

            var fileName = StudentId + "-" + Guid.NewGuid().ToString("N") + extension;
            using (var target = new FileStream(Path.Combine(folder, fileName), FileMode.Create))
            {
                file.CopyTo(target);
            }

            var previous = StudentService.GetProfile(StudentId).Student.AvatarUrl;
            StudentService.SetAvatar(StudentId, AvatarFolder + "/" + fileName);

            if (!string.IsNullOrWhiteSpace(previous) && !previous.Contains("..")
                && previous.Replace('\\', '/').TrimStart('/').StartsWith(AvatarFolder + "/"))
            {
                try
                {
                    var old = Path.Combine(_environment.WebRootPath, previous.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "Could not delete the previous avatar.");
                }
            }

            return AvatarFolder + "/" + fileName;
        }
    }
}
