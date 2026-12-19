using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Common.Security;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace HypnoTech.Cms.Areas.Settings.Controllers
{
    [Area("Settings")]
    [RoleAuthorize("config")]
    public class ConfigController : Controller
    {
        private readonly IConfigAdminRepository _configAdminRepository;

        public ConfigController(IConfigAdminRepository configAdminRepository)
        {
            _configAdminRepository = configAdminRepository;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _configAdminRepository.GetConfigAsync(HttpContext.RequestAborted));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(Config config)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest();
            }

            // A configuration page opened before the upgrade must not disable STARTTLS.
            if (config.Email != null)
            {
                var hasPort = ModelState.ContainsKey("config.email.smtpPort") || ModelState.ContainsKey("email.smtpPort");
                var hasTls = ModelState.ContainsKey("config.email.useStartTls") || ModelState.ContainsKey("email.useStartTls");
                if (!hasPort || !hasTls)
                {
                    var current = await _configAdminRepository.GetConfigAsync(HttpContext.RequestAborted);
                    if (!hasPort && current?.Email != null)
                    {
                        config.Email.SmtpPort = current.Email.SmtpPort;
                    }
                    if (!hasTls && current?.Email != null)
                    {
                        config.Email.UseStartTls = current.Email.UseStartTls;
                    }
                }
            }

            await _configAdminRepository.SetConfigAsync(config, HttpContext.RequestAborted);
            return Ok();
        }
    }
}
