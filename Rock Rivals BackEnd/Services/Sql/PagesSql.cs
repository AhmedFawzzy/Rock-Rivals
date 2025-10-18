using NLog;
using System.Data;
using System.Data.SqlClient;

namespace Rock_Rivals_BackEnd.Services.Sql
{
    public class PagesSql
    {
        private readonly IConfiguration _configuration;
        private readonly NLog.ILogger _logger;
        private readonly string _connectionString;

        public PagesSql(IConfiguration configuration, NLog.ILogger logger = null)
        {
            _configuration = configuration;
            _logger = logger ?? LogManager.GetCurrentClassLogger();
            _connectionString = _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrEmpty(_connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' not found in configuration");
            }
        }

        public async Task<bool> SetPagesViewsbyid(int docid)
        {


            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_Definition_Documents", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "updatedocuments_viewsbyid");
                command.Parameters.AddWithValue("@doc_id", docid);

                await connection.OpenAsync();
                command.ExecuteNonQuery();
                return true;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.Error((System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString(), ex);
                //End Of NLog
                throw new ArgumentException("Error Occured in Pages.SetPagesViewsbyid. Error Message: " + ex.Message);
            }

        }

        public async Task<DataSet> RetrievebyDocId(int docid)
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_Manage_Documents", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };


                command.Parameters.AddWithValue("@action", "getdocument_byid");
                command.Parameters.AddWithValue("@docid", docid);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.Error((System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString(), ex);
                //End Of NLog
                throw new ArgumentException("Error Occured in Pages.RetrievebyDocId. Error Message: " + ex.Message);
            }

        }


    }

}
