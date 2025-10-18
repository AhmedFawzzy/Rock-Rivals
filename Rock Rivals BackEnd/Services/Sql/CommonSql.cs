using Hangfire.Logging;
using System.Data;
using System.Data.SqlClient;

namespace Rock_Rivals_BackEnd.Services.Sql
{
    public class CommonSql
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<CommonSql> _logger;
        private readonly string _connectionString;

        public CommonSql(IConfiguration configuration, ILogger<CommonSql> logger = null)
        {
            _configuration = configuration;
            _logger = logger ?? new Microsoft.Extensions.Logging.Abstractions.NullLogger<CommonSql>();
            _connectionString = _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrEmpty(_connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' not found in configuration");
            }
        }


        public async Task<DataSet> RetrieveByHeaderandParameterName(string header, string parameter_name)
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_Manage_SystemParameters", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "selectbyheaderandparametername");
                command.Parameters.AddWithValue("@header", header);
                command.Parameters.AddWithValue("@parameter_name", parameter_name);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.LogError(ex, (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                //End Of NLog
                throw new ArgumentException("Error Occured in SystemParameters.RetrieveSystemParameterByHeaderIdandId Error Message: " + ex.Message);
            }

        }


        public async Task<DataSet> RetrieveByIdforApp(string id)
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_ApplicationDetails_Manage", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "selectallforapp");
                command.Parameters.AddWithValue("@appversion", id);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.LogError(ex, (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                //End Of NLog
                throw new ArgumentException("Error Occured in SystemParameters.RetrieveSystemParameterByHeaderIdandId Error Message: " + ex.Message);
            }

        }

        public async Task<DataSet> RetrieveByIdforAppforios(string id)
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_ApplicationDetails_Manage", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "selectallforappforios");
                command.Parameters.AddWithValue("@appversion", id);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.LogError(ex, (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                //End Of NLog
                throw new ArgumentException("Error Occured in SystemParameters.RetrieveSystemParameterByHeaderIdandId Error Message: " + ex.Message);
            }

        }


        public async Task<DataSet> RetrieveAllForMobileApp(int lang)
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_App_Push_Notifications_Manage", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "selectformobileapp");
                command.Parameters.AddWithValue("@lang", lang);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                //Loggin Error With Nlog . the error file saving in root folder of website File name callled ErrorLog.txt
                _logger.LogError(ex, (System.Reflection.MethodBase.GetCurrentMethod().Name.ToString()) + ". Date of exception :" + DateTime.Now.AddHours(4).ToString());
                //End Of NLog
                throw new ArgumentException("Error Occured in SystemParameters.RetrieveSystemParameterByHeaderIdandId Error Message: " + ex.Message);
            }

        }


    }
}
