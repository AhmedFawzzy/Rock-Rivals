using Hangfire.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services;

namespace Rock_Rivals_BackEnd.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminstrationController : ControllerBase
    {
        private readonly Common _common;
        private readonly ILogger<AdminstrationController> _logger;
        public AdminstrationController(IConfiguration configuration, IHttpContextAccessor httpContextAccessor, IWebHostEnvironment webHostEnvironment, ILogger<AdminstrationController> logger)
        {
            _common = new Common(configuration, httpContextAccessor, webHostEnvironment, logger as ILogger<Common>);
            _logger = logger;
        }

        [Route("verifymandatoryappversion/{vers}/{platform}")]
        [HttpGet]
        public async Task<IActionResult> VerifyMandatoryAppVersion(string vers, string platform)
        {

            try
            {
                if (platform?.ToLower() == "Android".ToLower())
                {
                    var output = await _common.RetrieveVersiondata(vers);
                    return Ok(output);
                }
                else
                {
                    var output = await _common.RetrieveVersiondataforios(vers);
                    return Ok(output);
                }
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.LogError(ex, "Error in {MethodName} for IDs {Version} {Platform}: {ErrorMessage}",
                           nameof(VerifyMandatoryAppVersion), vers, platform, ex.Message);                //End Of NLog
                return StatusCode(500, new
                {
                    error = "Internal server error",
                    message = ex.Message,
                    method = nameof(VerifyMandatoryAppVersion),
                    Version = vers,
                    Platform = platform
                });
            }
        }

    }

}
