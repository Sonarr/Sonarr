using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using NzbDrone.Core.Authentication;

namespace Sonarr.Http.Authentication
{
    [AttributeUsage(AttributeTargets.Method)]
    public class RefreshFormsSessionAttribute : ActionFilterAttribute
    {
        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var httpContext = context.HttpContext;
            var session = await httpContext.AuthenticateAsync(nameof(AuthenticationType.Forms));
            var executed = await next();

            if (!session.Succeeded || executed.Exception != null)
            {
                return;
            }

            var user = httpContext.RequestServices.GetRequiredService<IUserService>().FindUser();

            if (user == null)
            {
                return;
            }

            var securityStamp = httpContext.RequestServices.GetRequiredService<ISecurityStampService>().GetSecurityStamp(user);

            if (session.Principal.FindFirst(FormsPrincipal.SecurityStampClaim)?.Value == securityStamp)
            {
                return;
            }

            await httpContext.SignInAsync(
                nameof(AuthenticationType.Forms),
                FormsPrincipal.Create(user, securityStamp),
                new AuthenticationProperties { IsPersistent = session.Properties.IsPersistent });
        }
    }
}
