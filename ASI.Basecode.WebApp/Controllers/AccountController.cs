using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels;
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
using System.IO;
using System.Threading.Tasks;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.WebApp.Controllers
{
    public class AccountController : ControllerBase<AccountController>
    {
        private readonly SessionManager _sessionManager;
        private readonly SignInManager _signInManager;
        private readonly TokenValidationParametersFactory _tokenValidationParametersFactory;
        private readonly TokenProviderOptionsFactory _tokenProviderOptionsFactory;
        private readonly IConfiguration _appConfiguration;
        private readonly IUserService _userService;
        private readonly IAuditService _audit;

        public AccountController(
                            SignInManager signInManager,
                            IHttpContextAccessor httpContextAccessor,
                            ILoggerFactory loggerFactory,
                            IConfiguration configuration,
                            IMapper mapper,
                            IUserService userService,
                            IAuditService auditService,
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
        }

        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login()
        {
            TempData["returnUrl"] = System.Net.WebUtility.UrlDecode(HttpContext.Request.Query["ReturnUrl"]);
            this._sessionManager.Clear();
            this._session.SetString("SessionId", System.Guid.NewGuid().ToString());

            var model = new LoginViewModel();
            if (TempData.Peek("GeneratedOrgId") is string generatedOrgId && !string.IsNullOrWhiteSpace(generatedOrgId))
            {
                model.UserId = generatedOrgId;
            }

            return this.View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl)
        {
            this._session.SetString("HasSession", "Exist");

            if (!string.IsNullOrWhiteSpace(model?.UserId) && model.UserId.Contains("@"))
            {
                ModelState.AddModelError(nameof(model.UserId), "Email login is disabled. Please sign in using your Student ID Number or Organization ID.");
                TempData["ErrorMessage"] = "Email login is disabled. Use your Student ID or Organization ID.";
                return View(model);
            }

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
                    TempData["SuccessMessage"] = $"Signed in as Organizer Account ({organizationName ?? displayName}).";
                    return RedirectToAction("Index", "Organizer");
                }

                if (string.Equals(accountRole, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["SuccessMessage"] = $"Signed in as System Administrator ({displayName}).";
                    return RedirectToAction("Dashboard", "Admin");
                }

                if (string.Equals(accountRole, "Staff", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["SuccessMessage"] = $"Signed in as Organization Staff ({displayName}).";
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
                TempData["ErrorMessage"] = blockReason ?? "Incorrect Student ID / Organization ID or Password.";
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
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult Register(UserViewModel model)
        {
            model.RegisteredCourseOrganizations = _userService.GetRegisteredCourseOrganizations();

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
                GeneratedOrganizationId = _userService.GenerateOrganizationId("Bachelor of Science in Computer Science"),
                TakenCourses = _userService.GetTakenCourses()
            };
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult RegisterOrganization(OrganizationRegisterViewModel model)
        {
            model.TakenCourses = _userService.GetTakenCourses();
            model.GeneratedOrganizationId = _userService.GenerateOrganizationId(model.Course);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var generatedOrgId = _userService.AddOrganizationAccount(model);
                TempData["GeneratedOrgId"] = generatedOrgId;
                TempData["GeneratedOrgName"] = model.OrganizationName;
                TempData["SuccessMessage"] = $"Organization registration submitted! Your Organization ID is {generatedOrgId}. Your account is pending approval by the System Administrator before you can sign in.";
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
        public IActionResult CheckAccountType(string id)
        {
            var accountType = _userService.IdentifyAccountById(id, out var label);
            return Json(new { accountType = accountType ?? "", label = label ?? "" });
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [AllowAnonymous]
        public async Task<IActionResult> SignOutUser()
        {
            var loginId = this._session?.GetString("UserId");
            var displayName = this._session?.GetString("UserName") ?? loginId;
            var actorId = _audit.ResolveActorId(loginId);
            _audit.Record("Security", "Signed out", actorId ?? 0,
                $"User {displayName} signed out.", actorId);

            this._sessionManager.Clear();
            await this._signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
    }
}
