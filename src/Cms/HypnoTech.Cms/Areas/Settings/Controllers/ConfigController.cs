using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Common.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace HypnoTech.Cms.Areas.Settings.Controllers
{
    [Area("Settings")]
    [RoleAuthorize("config")]
    public class ConfigController : Controller
    {
        private readonly IConfigAdminRepository _configAdminRepository;
        private readonly IConfiguration _configuration;

        public ConfigController(IConfigAdminRepository configAdminRepository, IConfiguration configuration)
        {
            _configAdminRepository = configAdminRepository;
            _configuration = configuration;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _configAdminRepository.GetAdminConfigAsync(_configuration, HttpContext.RequestAborted));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Reveal(string field)
        {
            var value = await _configAdminRepository.GetPaymentSecretAsync(field, _configuration, HttpContext.RequestAborted);
            return string.IsNullOrEmpty(value) ? BadRequest() : Json(new { value });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(Config config)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest();
            }

            await _configAdminRepository.SaveConfigAsync(config, _configuration, HttpContext.RequestAborted);
            return Ok();
        }
    }
}
