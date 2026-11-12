using ASI.Basecode.WebApp.Mvc;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;

namespace ASI.Basecode.WebApp.Controllers
{
    /// <summary>
    /// Home Controller - routes signed-in users to their workspace based on account role (Student, Staff, or Organizer).
    /// </summary>
    public class HomeController : ControllerBase<HomeController>
    {
        public HomeController(IHttpContextAccessor httpContextAccessor,
                              ILoggerFactory loggerFactory,
                              IConfiguration configuration,
                              IMapper mapper = null) : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
        }

        /// <summary>
        /// Public product landing page shown at the site root.
        /// </summary>
        [AllowAnonymous]
        public IActionResult Landing()
        {
            return View();
        }

        /// <summary>
        /// Sends the signed-in user to the appropriate workspace (Organizer for Organizer/Staff, Student for Student).
        /// </summary>
        public IActionResult Index()
        {
            var sessionRole = this._session.GetString("UserRole");
            if (string.Equals(sessionRole, "Organizer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sessionRole, "Staff", StringComparison.OrdinalIgnoreCase) ||
                User.IsInRole("Organizer") ||
                User.IsInRole("Staff"))
            {
                return RedirectToAction("Index", "Organizer");
            }

            return RedirectToAction("Index", "Student");
        }
    }
}
