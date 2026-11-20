using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels;
using ASI.Basecode.Services.ServiceModels.Security;
using ASI.Basecode.WebApp.Authentication;
using ASI.Basecode.WebApp.Models;
using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.WebApp.Controllers
{
    public class AccountController : ControllerBase<AccountController>
    {
        private const string ResetTypeKey = "PasswordReset.AccountType";
        private const string ResetIdKey = "PasswordReset.AccountId";
        private const string ResetLoginKey = "PasswordReset.LoginId";
        private const string ResetNameKey = "PasswordReset.DisplayName";
        private const string ResetEmailKey = "PasswordReset.Email";
        private const string ResetQuestionIdsKey = "PasswordReset.QuestionIds";

        private readonly SessionManager _sessionManager;
        private readonly SignInManager _signInManager;
        private readonly TokenValidationParametersFactory _tokenValidationParametersFactory;
        private readonly TokenProviderOptionsFactory _tokenProviderOptionsFactory;
        private readonly IConfiguration _appConfiguration;
        private readonly IUserService _userService;
        private readonly IAuditService _audit;
        private readonly ISecurityQuestionService _securityQuestions;
        private readonly IPasswordResetService _passwordReset;

        public AccountController(
                            SignInManager signInManager,
                            IHttpContextAccessor httpContextAccessor,
                            ILoggerFactory loggerFactory,
                            IConfiguration configuration,
                            IMapper mapper,
                            IUserService userService,
                            IAuditService auditService,
                            ISecurityQuestionService securityQuestions,
                            IPasswordResetService passwordReset,
                            TokenValidationParametersFactory tokenValidationParametersFactory,
                            TokenProviderOptionsFactory tokenProviderOptionsFactory) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            this._sessionManager = new SessionManager(this._session);
            this._signInManager = signInManager;
            this._tokenProviderOptionsFactory = tokenProviderOptionsFactory;
            this._tokenValidationParametersFactory = tokenValidationParametersFactory;
            this._appConfiguration = configuration;
            this._userService = userService;
            this._audit = auditService;
            this._securityQuestions = securityQuestions;
            this._passwordReset = passwordReset;
        }

        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login()
        {
            TempData["returnUrl"] = System.Net.WebUtility.UrlDecode(HttpContext.Request.Query["ReturnUrl"]);
            this._sessionManager.Clear();
            this._session.SetString("SessionId", System.Guid.NewGuid().ToString());

            return this.View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl)
        {
            this._session.SetString("HasSession", "Exist");

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            User user = null;
            var loginResult = _userService.AuthenticateUser(model.UserId, model.Password, ref user);
            if (loginResult == LoginResult.Success && user != null)
            {
                var accountRole = _userService.ResolveAccountRole(user, out var organizationName);
                user.UserId = accountRole;

                await this._signInManager.SignInAsync(user, model.RememberMe);

                var displayName = $"{user.FirstName} {user.LastName}".Trim();
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = user.StudentNumber ?? user.UserId;
                }

                this._session.SetString("UserName", displayName);
                this._session.SetString("UserId", user.StudentNumber ?? user.Id.ToString());
                this._session.SetString("UserRole", accountRole);
                this._session.SetString("OrganizationName", organizationName ?? string.Empty);

                // Organization accounts have no dbo.users row: their synthetic id is the organization id.
                var isOrganizationAccount = string.Equals(accountRole, "Organizer", StringComparison.OrdinalIgnoreCase);
                var actorId = isOrganizationAccount ? (int?)null : user.Id;
                _audit.Record("Security", "Signed in", actorId ?? 0,
                    $"User {displayName} ({user.StudentNumber}) signed in as {accountRole}.",
                    actorId,
                    isOrganizationAccount ? user.StudentNumber : null);

                if (string.Equals(accountRole, "Organizer", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["OrganizerSignInMessage"] = $"Signed in as {organizationName ?? displayName}. Your organization ID is {user.StudentNumber}.";
                    return RedirectToAction("Index", "Organizer");
                }

                if (string.Equals(accountRole, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["SuccessMessage"] = $"Signed in as System Administrator ({displayName}).";
                    return RedirectToAction("Dashboard", "Admin");
                }

                if (string.Equals(accountRole, "Staff", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["OrganizerSignInMessage"] = $"Signed in as Organization Staff ({displayName}).";
                    return RedirectToAction("Index", "Organizer");
                }

                TempData["SuccessMessage"] = $"Signed in as Student ({displayName}).";

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Index", "Student");
            }
            else
            {
                var blockReason = _userService.GetLoginBlockReason(model.UserId, model.Password);
                TempData["ErrorMessage"] = blockReason ?? "The sign-in details did not match an account.";
                _audit.Record("Security", "Sign-in failed", 0,
                    $"Failed sign-in attempt for '{model.UserId}'. Reason: {blockReason ?? "Incorrect credentials"}.", null);
                return View(model);
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            var model = new UserViewModel
            {
                RegisteredCourseOrganizations = _userService.GetRegisteredCourseOrganizations()
            };
            PrepareRecoveryQuestions(model);
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult Register(UserViewModel model)
        {
            model.RegisteredCourseOrganizations = _userService.GetRegisteredCourseOrganizations();
            PrepareRecoveryQuestions(model);

            if (ModelState.IsValid)
            {
                var recovery = _securityQuestions.ValidateAnswers(model.SecurityAnswers);
                foreach (var error in recovery.Errors)
                {
                    var key = string.IsNullOrWhiteSpace(error.Key)
                        ? "SecurityAnswers"
                        : error.Key.Replace("Answers", "SecurityAnswers");
                    ModelState.AddModelError(key, error.Value);
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                if (string.IsNullOrWhiteSpace(model.UserId) && !string.IsNullOrWhiteSpace(model.StudentIdNumber))
                {
                    model.UserId = model.StudentIdNumber;
                }
                if (string.IsNullOrWhiteSpace(model.Name))
                {
                    model.Name = $"{model.FirstName} {model.LastName}".Trim();
                }

                _userService.AddUser(model);
                TempData["SuccessMessage"] = $"Student registration submitted! Your account ({model.StudentIdNumber}) is pending approval from your course organization before you can sign in.";
                return RedirectToAction("Login", "Account");
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = Resources.Messages.Errors.ServerError;
            }
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult RegisterOrganization()
        {
            var model = new OrganizationRegisterViewModel
            {
                TakenCourses = _userService.GetTakenCourses()
            };
            PrepareRecoveryQuestions(model);
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult RegisterOrganization(OrganizationRegisterViewModel model)
        {
            model.TakenCourses = _userService.GetTakenCourses();
            PrepareRecoveryQuestions(model);

            if (ModelState.IsValid)
            {
                var recovery = _securityQuestions.ValidateAnswers(model.SecurityAnswers);
                foreach (var error in recovery.Errors)
                {
                    var key = string.IsNullOrWhiteSpace(error.Key)
                        ? "SecurityAnswers"
                        : error.Key.Replace("Answers", "SecurityAnswers");
                    ModelState.AddModelError(key, error.Value);
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                _userService.AddOrganizationAccount(model);
                TempData["SuccessMessage"] = "Organization registration submitted. Once approved, sign in with your organization contact email and password.";
                return RedirectToAction("Login", "Account");
            }
            catch (InvalidDataException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = Resources.Messages.Errors.ServerError;
            }

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ------------------------------------------------------- forgot password

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            return View(new ResetIdentifyModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult ForgotPassword(ResetIdentifyModel model)
        {
            model ??= new ResetIdentifyModel();
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var identity = _passwordReset.Identify(model.LoginId, model.Email);
            if (!identity.Found)
            {
                // Same message whether the account exists or not.
                model.Message = "If those details match an account, you can continue. Check your ID and email, or contact the administrator.";
                return View(model);
            }

            if (identity.CanUseQuestions)
            {
                StartResetSession(identity);
                return RedirectToAction(nameof(SecurityQuestions));
            }

            model.FallbackAvailable = true;
            model.FallbackLoginId = (model.LoginId ?? string.Empty).Trim();
            model.FallbackEmail = (model.Email ?? string.Empty).Trim();
            model.Message = identity.Message ?? "Answer-based recovery is unavailable for this account. Submit an administrator request below.";
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult SecurityQuestions()
        {
            var type = _session.GetString(ResetTypeKey);
            var idText = _session.GetString(ResetIdKey);
            if (string.IsNullOrWhiteSpace(type) || !int.TryParse(idText, out var accountId) || accountId <= 0)
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            var questions = _passwordReset.GetChallenge(type, accountId);
            if (questions.Count == 0)
            {
                TempData["ErrorMessage"] = "That account cannot use security questions. Submit an administrator request below.";
                return RedirectToAction(nameof(ResetFallback));
            }

            _session.SetString(ResetQuestionIdsKey, string.Join(",", questions.Select(q => q.QuestionId)));
            return View(BuildChallengeModel(type, accountId, questions));
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult SecurityQuestions(ResetChallengeModel model)
        {
            var type = _session.GetString(ResetTypeKey);
            var idText = _session.GetString(ResetIdKey);
            var ids = ParseQuestionIds(_session.GetString(ResetQuestionIdsKey));
            if (string.IsNullOrWhiteSpace(type) || !int.TryParse(idText, out var accountId) || accountId <= 0 || ids.Count == 0)
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            // Use the question order saved in the session, not the posted hidden fields.
            var posted = model?.Answers ?? new List<SecurityAnswerInput>();
            var answers = new List<SecurityAnswerInput>();
            for (var i = 0; i < ids.Count; i++)
            {
                answers.Add(new SecurityAnswerInput
                {
                    QuestionId = ids[i],
                    Answer = i < posted.Count ? posted[i].Answer : null
                });
            }

            var result = _passwordReset.SubmitReset(type, accountId, answers, model?.NewPassword, model?.ConfirmPassword, null);
            if (result.Success)
            {
                ClearResetSession();
                TempData["ResetReference"] = result.ReferenceCode;
                return result.RequiresApproval
                    ? RedirectToAction(nameof(ResetPending), new { reference = result.ReferenceCode })
                    : RedirectToAction(nameof(ResetComplete), new { reference = result.ReferenceCode });
            }

            ViewBag.ErrorMessage = result.Error;
            var questions = _passwordReset.GetChallenge(type, accountId, ids);
            if (questions.Count == 0)
            {
                return RedirectToAction(nameof(ResetFallback));
            }

            var rebuilt = BuildChallengeModel(type, accountId, questions);
            rebuilt.NewPassword = null;
            rebuilt.ConfirmPassword = null;
            return View(rebuilt);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetFallback(string loginId = null, string email = null)
        {
            return View(new ResetFallbackModel
            {
                LoginId = loginId ?? _session.GetString(ResetLoginKey),
                Email = email ?? _session.GetString(ResetEmailKey)
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult ResetFallback(ResetFallbackModel model)
        {
            model ??= new ResetFallbackModel();
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = _passwordReset.SubmitFallbackRequest(model.LoginId, model.Email, model.NewPassword, model.ConfirmPassword, model.Note);
            if (result.Success)
            {
                ClearResetSession();
                return RedirectToAction(nameof(ResetPending), new { reference = result.ReferenceCode });
            }

            ViewBag.ErrorMessage = result.Error;
            model.NewPassword = null;
            model.ConfirmPassword = null;
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPending(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                return RedirectToAction(nameof(ForgotPassword));
            }

            ViewBag.Reference = reference.Trim().ToUpperInvariant();
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetComplete(string reference)
        {
            ViewBag.Reference = reference;
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetStatus()
        {
            return View(new ResetStatusLookupModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult ResetStatus(ResetStatusLookupModel model)
        {
            model ??= new ResetStatusLookupModel();
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var status = _passwordReset.GetStatus(model.ReferenceCode, model.LoginId);
            if (!status.Found)
            {
                ModelState.AddModelError(string.Empty, "We could not find a request with those details. Check the reference and ID.");
                return View(model);
            }

            ViewBag.Status = status;
            return View(model);
        }

        // ------------------------------------------------------- reset helpers

        private void PrepareRecoveryQuestions(UserViewModel model) =>
            PrepareRecoveryQuestions(model.SecurityQuestionOptions, model.SecurityAnswers, RecoveryAccountTypes.User);

        private void PrepareRecoveryQuestions(OrganizationRegisterViewModel model) =>
            PrepareRecoveryQuestions(model.SecurityQuestionOptions, model.SecurityAnswers, RecoveryAccountTypes.Organization);

        private void PrepareRecoveryQuestions(List<SecurityQuestionOption> options, List<SecurityAnswerInput> answers, string accountType = null)
        {
            options.Clear();
            options.AddRange(_securityQuestions.GetCatalog(accountType));
            while (answers.Count < 5)
            {
                answers.Add(new SecurityAnswerInput());
            }
        }

        private void StartResetSession(ResetIdentityResult identity)
        {
            _session.SetString(ResetTypeKey, identity.AccountType);
            _session.SetString(ResetIdKey, identity.AccountId.ToString());
            _session.SetString(ResetLoginKey, identity.LoginId ?? string.Empty);
            _session.SetString(ResetNameKey, identity.DisplayName ?? string.Empty);
            _session.SetString(ResetEmailKey, identity.Email ?? string.Empty);
            _session.Remove(ResetQuestionIdsKey);
        }

        private void ClearResetSession()
        {
            _session.Remove(ResetTypeKey);
            _session.Remove(ResetIdKey);
            _session.Remove(ResetLoginKey);
            _session.Remove(ResetNameKey);
            _session.Remove(ResetEmailKey);
            _session.Remove(ResetQuestionIdsKey);
        }

        private ResetChallengeModel BuildChallengeModel(string accountType, int accountId,
            IList<AccountSecurityQuestionViewModel> questions)
        {
            return new ResetChallengeModel
            {
                AccountType = accountType,
                AccountId = accountId,
                DisplayName = _session.GetString(ResetNameKey),
                LoginId = _session.GetString(ResetLoginKey),
                Questions = questions,
                Answers = questions.Select(q => new SecurityAnswerInput { QuestionId = q.QuestionId }).ToList()
            };
        }

        private static IList<int> ParseQuestionIds(string value)
        {
            return (value ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => int.TryParse(part, out var id) ? id : 0)
                .Where(id => id > 0)
                .ToList();
        }

        [AllowAnonymous]
        public async Task<IActionResult> SignOutUser()
        {
            var loginId = this._session?.GetString("UserId");
            var displayName = this._session?.GetString("UserName") ?? loginId;
            var actorId = _audit.ResolveActorId(loginId);
            _audit.Record("Security", "Signed out", actorId ?? 0,
                $"User {displayName} signed out.", actorId);

            TempData.Remove("SuccessMessage");
            TempData.Remove("OrganizerSignInMessage");
            this._sessionManager.Clear();
            await this._signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
    }
}
