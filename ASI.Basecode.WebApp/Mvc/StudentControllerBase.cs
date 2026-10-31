using ASI.Basecode.Services.Interfaces;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace ASI.Basecode.WebApp.Mvc
{
    /// <summary>
    /// Base class of every student screen. Works out which student is signed in, makes the sidebar/top bar
    /// data (name, avatar, unread count) available to the layout, and sends the user back to the sign-in
    /// page if their account no longer exists.
    /// </summary>
    public abstract class StudentControllerBase<TController> : ControllerBase<TController> where TController : class
    {
        protected readonly IStudentService StudentService;

        protected StudentControllerBase(IHttpContextAccessor httpContextAccessor,
                                        ILoggerFactory loggerFactory,
                                        IConfiguration configuration,
                                        IMapper mapper,
                                        IStudentService studentService)
            : base(httpContextAccessor, loggerFactory, configuration, mapper)
        {
            StudentService = studentService;
        }

        /// <summary>Database id (dbo.users.id) of the signed-in student.</summary>
        protected int StudentId { get; private set; }

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            base.OnActionExecuting(context);

            var id = ResolveStudentId();
            var shell = id == null ? null : StudentService.GetShell(id.Value);
            if (id == null || shell == null)
            {
                context.Result = RedirectToAction("SignOutUser", "Account");
                return;
            }

            StudentId = id.Value;
            ViewData["Shell"] = shell;
        }

        private int? ResolveStudentId()
        {
            // New sign-ins carry the database id; older sessions only have the student number.
            var dbId = User.FindFirst("DbId")?.Value;
            if (int.TryParse(dbId, out var parsed))
            {
                return parsed;
            }
            var identifier = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return StudentService.ResolveUserId(identifier);
        }

        /// <summary>Shows a green message on the next page.</summary>
        protected void Success(string message) => TempData["SuccessMessage"] = message;

        /// <summary>Shows a red message on the next page.</summary>
        protected void Error(string message) => TempData["ErrorMessage"] = message;
    }
}
