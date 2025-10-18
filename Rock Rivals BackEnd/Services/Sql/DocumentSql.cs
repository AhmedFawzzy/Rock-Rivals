using Hangfire.Logging;
using System.Data;
using System.Data.SqlClient;

namespace Rock_Rivals_BackEnd.Services.Sql
{
    public class DocumentSql
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<DocumentSql> _logger;
        private readonly string _connectionString;

        public DocumentSql(IConfiguration configuration, ILogger<DocumentSql> logger = null)
        {
            _configuration = configuration;
            _logger = logger ?? new Microsoft.Extensions.Logging.Abstractions.NullLogger<DocumentSql>();
            _connectionString = _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrEmpty(_connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' not found in configuration");
            }
        }

        public async Task<DataSet> RetrieveByHeaderandParameterNameAsync(string header, string parameterName)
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
                command.Parameters.AddWithValue("@parameter_name", parameterName);

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(RetrieveByHeaderandParameterNameAsync), DateTime.Now);
                throw new ArgumentException($"Error occurred in {nameof(RetrieveByHeaderandParameterNameAsync)}: {ex.Message}", ex);
            }
        }

        public async Task<DataSet> RetrieveAllDocumentInfoforAppAsync()
        {
            var ds = new DataSet();

            try
            {
                using var connection = new SqlConnection(_connectionString);
                using var command = new SqlCommand("Api_Manage_SystemParameters", connection)
                {
                    CommandType = CommandType.StoredProcedure
                };

                command.Parameters.AddWithValue("@action", "select_documentinfoformobileapp");

                await connection.OpenAsync();

                using var adapter = new SqlDataAdapter(command);
                adapter.Fill(ds);

                return ds;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in {MethodName}. Date: {DateTime}",
                    nameof(RetrieveAllDocumentInfoforAppAsync), DateTime.Now);
                throw new ArgumentException($"Error occurred in {nameof(RetrieveAllDocumentInfoforAppAsync)}: {ex.Message}", ex);
            }
        }
    }

}
