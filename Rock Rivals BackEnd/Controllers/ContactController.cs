using Hangfire.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;

namespace Rock_Rivals_BackEnd.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ContactController : ControllerBase
    {
        private readonly Common _common;
        private readonly ILogger<ContactController> _logger;

        public ContactController(IConfiguration configuration, IHttpContextAccessor httpContextAccessor, IWebHostEnvironment webHostEnvironment, ILogger<ContactController> logger)
        {
            _common = new Common(configuration, httpContextAccessor, webHostEnvironment, logger as ILogger<Common>);
            _logger = logger;

        }

        [Route("submitcontact")]
        [HttpPost]
        public async Task<IActionResult> SubmitContact(ContactDto model, [FromQuery] string lang = "en")
        {
            var errorMessage = lang == "en" ?
                "Error occurred while sending contact information" :
                "حدث خطأ أثناء إرسال معلومات الاتصال";

            try
            {
                bool result = await _common.MailContact(model, lang);
                if (result)
                {
                    return Ok(new { success = true, message = "Contact information sent successfully" });
                }
                else
                {
                    return StatusCode(500, new { success = false, message = errorMessage });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Action: {ActionName}",
                nameof(SubmitContact), nameof(SubmitContact));

                return StatusCode(500, new
                {
                    success = false,
                    message = $"Internal server error: {ex.Message}"
                });
            }
        }

    }
}
