    using System;
    using System.Collections.Generic;
    using System.Configuration;
    using System.Data;
    using System.Data.SqlClient;
    using System.IO;
    using System.Threading.Tasks;

namespace ProductionConfirmationService
{


    public class DBHelper
    {
        private readonly string connectionString;
        private readonly int commandTimeoutSeconds;
        private readonly string logPath;

        public DBHelper()
        {
            connectionString = ConfigurationManager.ConnectionStrings["con"]?.ConnectionString;
            if (!int.TryParse(ConfigurationManager.AppSettings["DbCommandTimeoutSeconds"], out commandTimeoutSeconds))
                commandTimeoutSeconds = 30; // Default 30 seconds

            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "db_error_log.txt");
        }

        private void LogError(string methodName, Exception ex)
        {
            try
            {
                string logMessage = $"[{DateTime.Now}] Method: {methodName}\nMessage: {ex.Message}\n{ex.StackTrace}\n";
                File.AppendAllText(logPath, logMessage);
            }
            catch
            {
                // Silent fail for logging issues
            }
        }

        public async Task<DataTable> ExecuteQueryAsync(string query, List<SqlParameter> parameters = null)
        {
            DataTable dt = new DataTable();
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.CommandTimeout = commandTimeoutSeconds;
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters.ToArray());

                    await conn.OpenAsync();
                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        dt.Load(reader);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError(nameof(ExecuteQueryAsync), ex);
            }
            return dt;
        }

        public async Task<int> ExecuteNonQueryAsync(string query, List<SqlParameter> parameters = null)
        {
            int rowsAffected = 0;
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.CommandTimeout = commandTimeoutSeconds;
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters.ToArray());

                    await conn.OpenAsync();
                    rowsAffected = await cmd.ExecuteNonQueryAsync();
                }
            }
            catch (Exception ex)
            {
                LogError(nameof(ExecuteNonQueryAsync), ex);
            }
            return rowsAffected;
        }

        public async Task<object> ExecuteScalarAsync(string query, List<SqlParameter> parameters = null)
        {
            object result = null;
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.CommandTimeout = commandTimeoutSeconds;
                    if (parameters != null)
                        cmd.Parameters.AddRange(parameters.ToArray());

                    await conn.OpenAsync();
                    result = await cmd.ExecuteScalarAsync();
                }
            }
            catch (Exception ex)
            {
                LogError(nameof(ExecuteScalarAsync), ex);
            }
            return result;
        }
    }

}
