using Hangfire.Logging;
using Newtonsoft.Json;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Sql;
using System.Data;
using System.Net.Mail;
using System.Security.AccessControl;
using System.Text;
using System.Text.Json;

namespace Rock_Rivals_BackEnd.Services
{
    public class Common
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ILogger<Common> _logger;

        public Common(IConfiguration configuration, IHttpContextAccessor httpContextAccessor, IWebHostEnvironment webHostEnvironment, ILogger<Common> logger)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _webHostEnvironment = webHostEnvironment;
            _logger = logger;
        }



        #region Cms
        public async Task<DocumentSettingsDto> RetrieveDocumentSettingsInfoAsync()
        {
            var model = new DocumentSettingsDto();

            try
            {
                var dbSysParam = new DocumentSql(_configuration, null);
                var ds = await dbSysParam.RetrieveAllDocumentInfoforAppAsync();

                if (ds?.Tables?.Count > 0)
                {
                    var dt = ds.Tables[0];

                    if (dt.Rows.Count > 0)
                    {
                        var row = dt.Rows[0];

                        model.aboutusid_en = GetIntValue(row, "About_en");
                        model.aboutusid_ar = GetIntValue(row, "About_ar");
                        model.termsid_en = GetIntValue(row, "Terms_en");
                        model.termsid_ar = GetIntValue(row, "Terms_ar");
                        model.privacyid_en = GetIntValue(row, "Privacy_en");
                        model.privacyid_ar = GetIntValue(row, "Privacy_ar");
                    }
                }

                return model;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(RetrieveDocumentSettingsInfoAsync), DateTime.Now);
                throw new ArgumentException($"Error occurred in {nameof(RetrieveDocumentSettingsInfoAsync)}: {ex.Message}", ex);
            }
        }

        public async Task<DocumentsDto> GetDocumentDetailsAsync(int docId)
        {
            var model = new DocumentsDto();

            try
            {
                var pages = new PagesSql(_configuration);
                await pages.SetPagesViewsbyid(docId);
                var ds = await pages.RetrievebyDocId(docId);

                if (ds?.Tables?.Count > 0)
                {
                    var dt = ds.Tables[0];

                    if (dt.Rows.Count > 0)
                    {
                        var row = dt.Rows[0];

                        model.doc_date = GetStringValue(row, "update_date") ?? GetStringValue(row, "doc_date");
                        model.page_desc = GetStringValue(row, "doc_formated_text")?.Replace("mailto:", "") ?? string.Empty;
                        model.doc_title = GetStringValue(row, "doc_title") ?? string.Empty;
                        model.album_id = GetIntValue(row, "album_id");

                        var friendlyUrl = GetStringValue(row, "friendly_url");
                        var autoUrl = GetStringValue(row, "auto_url");
                        var baseUrl = _configuration["BaseUrl"] ?? string.Empty;

                        if (!string.IsNullOrEmpty(friendlyUrl))
                        {
                            model.url = $"{baseUrl}{friendlyUrl}?mobileapp=1";
                        }
                        else if (!string.IsNullOrEmpty(autoUrl))
                        {
                            model.url = $"{baseUrl}{autoUrl}?mobileapp=1";
                        }
                    }
                }

                return model;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(GetDocumentDetailsAsync), DateTime.Now);
                throw new ArgumentException($"Error occurred in {nameof(GetDocumentDetailsAsync)}: {ex.Message}", ex);
            }
        }

        #endregion

        #region Contact

        public async Task<string> getParmValue(string paramName, string headerName)
        {
            string retVal = "";
            DataSet ds = new DataSet();
            DataTable dt = new DataTable();
            var dbSys = new CommonSql(_configuration, null);
            try
            {
                if (null != dbSys)
                {
                    ds = await dbSys.RetrieveByHeaderandParameterName(headerName, paramName);
                    if (null != ds && ds.Tables.Count > 0)
                    {
                        dt = ds.Tables[0];
                    }
                    if (null != dt && dt.Rows.Count > 0)
                    {
                        retVal = dt.Rows[0]["parameter_value"].ToString();
                    }
                }
                return retVal;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(getParmValue), DateTime.Now.AddHours(4));
                throw new ArgumentException($"Error occurred in {nameof(getParmValue)}: {ex.Message}", ex);
            }
        }

        public string ReadHtmlPage(string url)
        {
            try
            {
                // Use IWebHostEnvironment instead of HttpContext.Current.Server.MapPath
                string file = Path.Combine(_webHostEnvironment.WebRootPath, url.TrimStart('/'));
                string strContents = "";

                if (File.Exists(file))
                {
                    strContents = File.ReadAllText(file);
                }
                return strContents;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(ReadHtmlPage), DateTime.Now.AddHours(4));
                throw new ArgumentException($"Error occurred in {nameof(ReadHtmlPage)}: {ex.Message}", ex);
            }
        }

        public async Task<bool> MailContact(ContactDto model, string lang = "en")
        {
            string strContent = "";
            string IpAdd = "";
            string strcomp = "";
            string strReceivingEmail = "";
            string strSendingEmail = "";
            string strSubject = "";
            string strReplyTo = "";

            try
            {
                if ((await getParmValue("receiving_email_ContactUs", "MailService") != ""))
                    strReceivingEmail = await getParmValue("receiving_email_ContactUs", "MailService");
                if ((await getParmValue("CompanyNameEnglish", "CompanyInfo") != ""))
                    strcomp = await getParmValue("CompanyNameEnglish", "CompanyInfo");

                strSubject = "Email from Mobile App " + strcomp + ": " + model.subject;

                if ((await getParmValue("noreply_email", "MailService") != ""))
                    strSendingEmail = await getParmValue("noreply_email", "MailService");

                strReplyTo = model.email;

                // Get IP address from HttpContext
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    IpAdd = httpContext.Connection.RemoteIpAddress?.ToString() ?? "";
                }

                string strTemplatePath = lang switch
                {
                    "ar" => "/templates/ar/contactus.htm",
                    _ => "/templates/en/contactus.htm"
                };

                strContent = ReadHtmlPage(strTemplatePath);
                string logo_parameter_name = "theme-1_logo";
                string Logo = await getParmValue(logo_parameter_name, "CompanyInfo");
                var request = httpContext.Request;
                string Basedomain_Dashboard_Assets = $"{request.Scheme}://{request.Host}";
                string path = Basedomain_Dashboard_Assets + "/images/" + Logo;

                strContent = strContent.Replace("_img_", path);
                strContent = strContent.Replace("_company", strcomp);
                strContent = strContent.Replace("_fname", model.name);
                strContent = strContent.Replace("_senderphone", model.phone);
                strContent = strContent.Replace("_senderemail", model.email);
                strContent = strContent.Replace("_subject", model.subject);
                strContent = strContent.Replace("_message", model.message);

                return await SendContactEmailTo(strSendingEmail, strReceivingEmail, strSubject, strContent, strReplyTo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(MailContact), DateTime.Now);
                throw new ArgumentException($"Error occurred in {nameof(MailContact)}: {ex.Message}", ex);
            }
        }




        public async Task<bool> SendContactEmailTo(string strSendingEmail, string strReceivingEmail, string strSubject, string strContent, string strReplyTo = "", string attachedfile = "")
        {
            string strHost = "";
            string strUsername = "";
            string strPassword = "";

            try
            {
                if ((await getParmValue("host", "MailService") != ""))
                    strHost = await getParmValue("host", "MailService");
                if ((await getParmValue("host_user_name", "MailService") != ""))
                    strUsername = await getParmValue("host_user_name", "MailService");
                if ((await getParmValue("host_password", "MailService") != ""))
                    strPassword = await getParmValue("host_password", "MailService");

                using var smtpClient = new SmtpClient();
                using var mailMessage = new MailMessage();

                mailMessage.From = new MailAddress(strSendingEmail);
                string[] strAttach = strReceivingEmail.Split(';');
                foreach (var stremail in strAttach)
                    mailMessage.To.Add(stremail.Trim());

                mailMessage.Subject = strSubject;
                if (!string.IsNullOrEmpty(strReplyTo))
                {
                    mailMessage.ReplyToList.Add(new MailAddress(strReplyTo));
                }

                mailMessage.IsBodyHtml = true;
                mailMessage.Body = strContent;
                mailMessage.Priority = MailPriority.High;

                System.Net.NetworkCredential auth = new System.Net.NetworkCredential(strUsername, strPassword);
                smtpClient.UseDefaultCredentials = false;
                smtpClient.Credentials = auth;
                smtpClient.Host = strHost;
                smtpClient.Port = 587;

                smtpClient.Send(mailMessage);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(SendContactEmailTo), DateTime.Now.AddHours(4));
                return false;
            }
        }





        #endregion

        #region Administration
        public async Task<ApplicationDto> RetrieveVersiondata(string version)
        {
            CommonSql dbCOntext = new CommonSql(_configuration, null);
            DataSet ds = new DataSet();
            DataTable dt = new DataTable();

            try
            {
                ApplicationDto model = new ApplicationDto();
                if (null != dbCOntext)
                {
                    ds = await dbCOntext.RetrieveByIdforApp(version);
                    if (null != ds && ds.Tables.Count > 0)
                    {
                        dt = ds.Tables[0];
                    }
                    if (null != dt && dt.Rows.Count > 0)
                    {
                        model.is_mandatory = Convert.ToInt32(dt.Rows[0]["is_manadatory"]);
                        model.latestversion = Convert.ToString(dt.Rows[0]["latestversion"]);
                        model.playstore_link = Convert.ToString(dt.Rows[0]["playstore_link"]);
                        model.type = Convert.ToInt32(dt.Rows[0]["type"]);

                    }
                }
                return model;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Action Name " + (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                throw new ArgumentException("Error Occured in. " + System.Reflection.MethodBase.GetCurrentMethod().Name.ToString() + " Error Message: " + ex.Message);
            }

        }
        public async Task<ApplicationDto> RetrieveVersiondataforios(string version)
        {
            CommonSql dbContext = new CommonSql(_configuration, null);

            DataSet ds = new DataSet();
            DataTable dt = new DataTable();

            try
            {
                ApplicationDto model = new ApplicationDto();
                if (null != dbContext)
                {
                    ds = await dbContext.RetrieveByIdforAppforios(version);
                    if (null != ds && ds.Tables.Count > 0)
                    {
                        dt = ds.Tables[0];
                    }
                    if (null != dt && dt.Rows.Count > 0)
                    {
                        model.latestversion = Convert.ToString(dt.Rows[0]["latestversion"]);
                        model.ios_is_mandatory = Convert.ToInt32(dt.Rows[0]["is_manadatory"]);
                        model.ios_version = Convert.ToString(dt.Rows[0]["latestversion"]);
                        model.applestore_link = Convert.ToString(dt.Rows[0]["applestore_link"]);
                        model.type = Convert.ToInt32(dt.Rows[0]["type"]);

                    }
                }
                return model;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Action Name " + (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                throw new ArgumentException("Error Occured in. " + System.Reflection.MethodBase.GetCurrentMethod().Name.ToString() + " Error Message: " + ex.Message);
            }

        }
        #endregion

        private static int GetIntValue(DataRow row, string columnName)
        {
            return row[columnName] != DBNull.Value ? Convert.ToInt32(row[columnName]) : 0;
        }

        private static string GetStringValue(DataRow row, string columnName)
        {
            return row[columnName] != DBNull.Value ? Convert.ToString(row[columnName]) : null;
        }
    }
}
