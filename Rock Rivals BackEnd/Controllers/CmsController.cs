using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NLog;
using Rock_Rivals_BackEnd.Services;

namespace Rock_Rivals_BackEnd.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CmsController : ControllerBase
    {
        private readonly Common _common;
        private readonly ILogger<CmsController> _logger;

        public CmsController(IConfiguration configuration, IHttpContextAccessor httpContextAccessor, IWebHostEnvironment webHostEnvironment, ILogger<CmsController> logger)
        {
            _common = new Common(configuration, httpContextAccessor, webHostEnvironment, logger as ILogger<Common>);
            _logger = logger;
        }



        [HttpGet("getdocumentdetails/{id:int}")]
        public async Task<IActionResult> GetDocumentDetails(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid document ID");
                }

                var result = await _common.GetDocumentDetailsAsync(id);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName} for ID {DocumentId}: {ErrorMessage}",
                    nameof(GetDocumentDetails), id, ex.Message);

                return StatusCode(500, new
                {
                    error = "Internal server error",
                    message = ex.Message,
                    method = nameof(GetDocumentDetails),
                    documentId = id
                });
            }
        }
    }
}
