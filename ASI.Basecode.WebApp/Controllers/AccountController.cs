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

        public AccountController(
                            SignInManager signInManager,
                            IHttpContextAccessor httpContextAccessor,
                            ILoggerFactory loggerFactory,
                            IConfiguration configuration,
                            IMapper mapper,
                            IUserService userService,
                            TokenValidationParametersFactory tokenValidationParametersFactory,
                            TokenProviderOptionsFactory tokenProviderOptionsFactory) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            this._sessionManager = new SessionManager(this._session);
            this._signInManager = signInManager;
            this._tokenProviderOptionsFactory = tokenProviderOptionsFactory;
            this._tokenValidationParametersFactory = tokenValidationParametersFactory;
            this._appConfiguration = configuration;
            this._userService = userService;
        }

        /// <summary>
        /// Login Method (Student ID Number or Organization ID only).
        /// </summary>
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

        /// <summary>
        /// Authenticates user by Student ID or Organization ID, identifies whether the ID belongs
        /// to a Student, Staff, or Organizer account, and redirects to the proper workspace.
        /// </summary>
        [HttpPost]
        [AllowAnonymous]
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

                if (string.Equals(accountRole, "Organizer", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["SuccessMessage"] = $"Signed in as Organizer Account ({organizationName ?? displayName}).";
                    return RedirectToAction("Index", "Organizer");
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
                TempData["ErrorMessage"] = "Incorrect Student ID / Organization ID or Password.";
                return View(model);
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public IActionResult Register(UserViewModel model)
        {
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
                TempData["SuccessMessage"] = $"Student account created! Sign in using your Student ID ({model.StudentIdNumber}).";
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
                TempData["SuccessMessage"] = $"Organization account created! Your Organization ID is {generatedOrgId}.";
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

        /// <summary>
        /// Identifies whether an entered ID is a Student, Staff, or Organizer account for the Login UI.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public IActionResult CheckAccountType(string id)
        {
            var accountType = _userService.IdentifyAccountById(id, out var label);
            return Json(new { accountType = accountType ?? "", label = label ?? "" });
        }

        /// <summary>
        /// Sign Out current account and return login view.
        /// </summary>
        [AllowAnonymous]
        public async Task<IActionResult> SignOutUser()
        {
            this._sessionManager.Clear();
            await this._signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
    }
}
