using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http.Headers;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Text.Json;
using ProductionConfirmationService;



namespace ProductionConfirmationService
{
    public class ExternalBarcodeApiService
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private readonly string _username; // Add your username
        private readonly string _password; // Add your password
        private readonly string _IPPORT;

        public ExternalBarcodeApiService(string username, string password, string iPPORT)
        {
            _username = username; // Initialize username
            _password = password; // Initialize password
            _IPPORT = iPPORT;
        }

        public static void SetBasicAuthentication()
        {
            //var byteArray = System.Text.Encoding.ASCII.GetBytes($"{_username}:{_password}");
            //_httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(byteArray));

            var username = "MDM_OP";
            var password = "Order@123";
            var byteArray = Encoding.ASCII.GetBytes($"{username}:{password}");
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", Convert.ToBase64String(byteArray));

        }

        public async static Task<SapResponse> InsertDataIntoSap(ProcessOrderData processOrderData)
        {
            SetBasicAuthentication(); // Set basic authentication for the request


            // Create random instance
            Random rnd = new Random();

            // Simulate status
            //bool isSuccess = rnd.Next(0, 2) == 0; // 50% chance

            //var res = new SapResponse
            //{
            //    Remarks = isSuccess ? "Success" : "Error",
            //    Plant = processOrderData.Plant,
            //    Serial_Number = processOrderData.SerialNumber,
            //    Status = isSuccess ? "S" : "E"
            //};

            //return res;




            try
            {
                var rawData = $@"
                {{

                    ""Request"": {{

                      ""Plant"": ""{processOrderData.Plant}"",

                      ""Serial_Number"": ""{processOrderData.SerialNumber}"",

                      ""Material"": ""{processOrderData.Material}"",

                      ""PA_Date"": ""{processOrderData.PA_Date.ToString("yyyyMMdd")}"",

                      ""PA_Time"": ""{processOrderData.PA_Time.ToString(@"hhmmss")}"",

                      ""Posting_date"": ""{processOrderData.PostingDate.ToString("yyyyMMdd")}"",

                      ""Sales_Unit"": ""{processOrderData.SalesUnit}"",

                      ""SecondScan_Date"": ""{Convert.ToDateTime(processOrderData.SecondScanDate).ToString("yyyyMMdd")}"",

                      ""SecondScan_Time"": ""{processOrderData.SecondScanTime.ToString(@"hhmmss")}"",

                      ""RecordSending_Date"": ""{processOrderData.RecordSendingDate.ToString("yyyyMMdd")}"",

                      ""RecordSending_Time"": ""{processOrderData.RecordSendingTime.ToString("hhmmss")}"",

                      ""Username"": ""{processOrderData.Username}"",

                      ""Process_Order"": ""{processOrderData.ProcessOrder}"",

                      ""Order_Type"": ""{processOrderData.OrderType}"",

                      ""Quantity"": ""{processOrderData.ScannedQuantity}"",

                      ""UnityOf_Entry"": ""{processOrderData.UnityOfEntry}"",

                      ""Batch"": ""{processOrderData.Batch}"",

                      ""BatchMFG_Date"": ""{processOrderData.BatchMfgDate.ToString("yyyyMMdd")}"",

                      ""Serial_Status"": ""{processOrderData.SerialStatus}"",

                      ""Unbinned_Flag"": """",

                      ""PI_Flag"": """"

                    }}

                  }}";

                var content = new StringContent(rawData, Encoding.UTF8, "application/json");

                //var response = await _httpClient.PostAsync($"{_IPPORT}/RESTAdapter/AARKAY_SerialNumber", content);

                var response = await _httpClient.PostAsync($"https://aarkaysnhr30.haldiram.com", content);
                //var response = await _httpClient.PostAsync($"https://aarkaysn.haldiram.com", content);

                if (response.IsSuccessStatusCode)
                {
                    // Deserialize response content to a JsonDocument for safe access
                    var jsonDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());

                    if (jsonDocument.RootElement.TryGetProperty("Response", out JsonElement materialElement))
                    {
                        if (materialElement.TryGetProperty("Remarks", out var messageElement) && messageElement.GetString() != "Success")
                        {
                            // Handle the case where there are no results
                            WriteLog("Error : " + messageElement);

                            var res = new SapResponse
                            {
                                Remarks = materialElement.TryGetProperty("Remarks", out var RemarksProperty) ? RemarksProperty.GetString() : null,
                                Plant = materialElement.TryGetProperty("Plant", out var PlantProperty) ? PlantProperty.GetString() : null,
                                Serial_Number = materialElement.TryGetProperty("Serial_Number", out var Serial_NumberProperty) ? Serial_NumberProperty.GetString() : null,
                                Status = materialElement.TryGetProperty("Status", out var StatusProperty) ? StatusProperty.GetString() : null,
                                Orderno = materialElement.TryGetProperty("OrderNo", out var OrderNoProperty) ? OrderNoProperty.GetString() : null,
                                Material = materialElement.TryGetProperty("Material", out var MaterialProperty) ? MaterialProperty.GetString() : null,
                                Batch = materialElement.TryGetProperty("Batch", out var BatchProperty) ? BatchProperty.GetString() : null,
                                //UpdatedQuantity = materialElement.TryGetProperty("UpdatedQuantity", out var UpdatedQuantityProperty) ? UpdatedQuantityProperty.GetInt32(): 0,
                                //UpdatedTime = materialElement.TryGetProperty("UpdatedTime", out var UpdatedTimeProperty) ? UpdatedTimeProperty.GetInt32() : 0,
                                //UpdatedDate = materialElement.TryGetProperty("UpdatedDate", out var UpdatedDateProperty) ? UpdatedDateProperty.GetInt32() : 0,
                                UpdatedQuantity = materialElement.TryGetProperty("UpdatedQuantity", out var UpdatedQuantityProperty)
                                ? (UpdatedQuantityProperty.ValueKind == JsonValueKind.String
                                    ? int.TryParse(UpdatedQuantityProperty.GetString()?.Trim(), out var uq) ? uq : 0
                                    : UpdatedQuantityProperty.GetInt32())
                                : 0,

                                UpdatedTime = materialElement.TryGetProperty("UpdatedTime", out var UpdatedTimeProperty)
                                ? (UpdatedTimeProperty.ValueKind == JsonValueKind.String
                                    ? int.TryParse(UpdatedTimeProperty.GetString()?.Trim(), out var ut) ? ut : 0
                                    : UpdatedTimeProperty.GetInt32())
                                : 0,

                                UpdatedDate = materialElement.TryGetProperty("UpdatedDate", out var UpdatedDateProperty)
                                ? (UpdatedDateProperty.ValueKind == JsonValueKind.String
                                    ? int.TryParse(UpdatedDateProperty.GetString()?.Trim(), out var ud) ? ud : 0
                                    : UpdatedDateProperty.GetInt32())
                                : 0,
                                created = DateTime.Now,
                                ErrosRemarks = null
                            };

                            return res;
                        }
                        else
                        {
                            WriteLog("Message : " + messageElement);

                            var res = new SapResponse
                            {
                                Remarks = materialElement.TryGetProperty("Remarks", out var RemarksProperty) ? RemarksProperty.GetString() : null,
                                Plant = materialElement.TryGetProperty("Plant", out var PlantProperty) ? PlantProperty.GetString() : null,
                                Serial_Number = materialElement.TryGetProperty("Serial_Number", out var Serial_NumberProperty) ? Serial_NumberProperty.GetString() : null,
                                Status = materialElement.TryGetProperty("Status", out var StatusProperty) ? StatusProperty.GetString() : null,
                                Orderno = materialElement.TryGetProperty("OrderNo", out var OrderNoProperty) ? OrderNoProperty.GetString() : null,
                                Material = materialElement.TryGetProperty("Material", out var MaterialProperty) ? MaterialProperty.GetString() : null,
                                Batch = materialElement.TryGetProperty("Batch", out var BatchProperty) ? BatchProperty.GetString() : null,
                                //UpdatedQuantity = materialElement.TryGetProperty("UpdatedQuantity", out var UpdatedQuantityProperty) ? Convert.ToInt32(UpdatedQuantityProperty.ToString().Trim()) : 0,
                                //UpdatedTime = materialElement.TryGetProperty("UpdatedTime", out var UpdatedTimeProperty) ? UpdatedTimeProperty.GetInt32() : 0,
                                //UpdatedDate = materialElement.TryGetProperty("UpdatedDate", out var UpdatedDateProperty) ? UpdatedDateProperty.GetInt32() : 0,
                                UpdatedQuantity = materialElement.TryGetProperty("UpdatedQuantity", out var UpdatedQuantityProperty)
                                                ? (UpdatedQuantityProperty.ValueKind == JsonValueKind.String
                                                    ? int.TryParse(UpdatedQuantityProperty.GetString()?.Trim(), out var uq) ? uq : 0
                                                    : UpdatedQuantityProperty.GetInt32())
                                                : 0,

                                UpdatedTime = materialElement.TryGetProperty("UpdatedTime", out var UpdatedTimeProperty)
                                                ? (UpdatedTimeProperty.ValueKind == JsonValueKind.String
                                                    ? int.TryParse(UpdatedTimeProperty.GetString()?.Trim(), out var ut) ? ut : 0
                                                    : UpdatedTimeProperty.GetInt32())
                                                : 0,

                                UpdatedDate = materialElement.TryGetProperty("UpdatedDate", out var UpdatedDateProperty)
                                                ? (UpdatedDateProperty.ValueKind == JsonValueKind.String
                                                    ? int.TryParse(UpdatedDateProperty.GetString()?.Trim(), out var ud) ? ud : 0
                                                    : UpdatedDateProperty.GetInt32())
                                                : 0,
                                created = DateTime.Now,
                                ErrosRemarks = null
                            };

                            return res;
                        }
                    }

                    return new SapResponse();
                }
                else
                {
                    WriteLog($"Error fetching data from API. Status code: {response.StatusCode}");
                    return new SapResponse();
                }
            }
            catch (TaskCanceledException ex)
            {
                if (!ex.CancellationToken.IsCancellationRequested)
                {
                    // Timeout occurred
                    WriteLog($"Timeout occurred while calling SAP API: {ex.Message}");

                    var res = new SapResponse
                    {
                        Remarks = ex.Message.ToString(),
                        Plant = processOrderData.Plant,
                        Serial_Number = processOrderData.SerialNumber,
                        Status = "E",
                        Orderno = processOrderData.ProcessOrder,
                        Material = processOrderData.Material,
                        Batch = processOrderData.Batch,
                        UpdatedQuantity = 0,
                        UpdatedTime = 0,
                        UpdatedDate = 0,
                        created = DateTime.Now,
                        ErrosRemarks = ex.Message.ToString()
                    };

                    return res;
                }
                else
                {
                    // Manual cancellation
                    //_logger.LogWarning("Request was cancelled." + ex.Message());
                    WriteLog($"Timeout occurred while calling SAP API: {ex.Message}");

                    var res = new SapResponse
                    {
                        Remarks = ex.Message.ToString(),
                        Plant = processOrderData.Plant,
                        Serial_Number = processOrderData.SerialNumber,
                        Status = "E",
                        Orderno = processOrderData.ProcessOrder,
                        Material = processOrderData.Material,
                        Batch = processOrderData.Batch,
                        UpdatedQuantity = 0,
                        UpdatedTime = 0,
                        UpdatedDate = 0,
                        created = DateTime.Now,
                        ErrosRemarks = ex.Message.ToString()
                    };

                    return res;
                }
            }
            catch (HttpRequestException ex)
            {
                WriteLog($"Request error: {ex.Message}");

                var res = new SapResponse
                {
                    Remarks = ex.Message.ToString(),
                    Plant = processOrderData.Plant,
                    Serial_Number = processOrderData.SerialNumber,
                    Status = "E",
                    Orderno = processOrderData.ProcessOrder,
                    Material = processOrderData.Material,
                    Batch = processOrderData.Batch,
                    UpdatedQuantity = 0,
                    UpdatedTime = 0,
                    UpdatedDate = 0,
                    created = DateTime.Now,
                    ErrosRemarks = ex.Message.ToString()
                };

                return res;


            }
            catch (Exception ex)
            {
                WriteLog($"Unexpected error: {ex.Message}");

                var res = new SapResponse
                {
                    Remarks = ex.Message.ToString(),
                    Plant = processOrderData.Plant,
                    Serial_Number = processOrderData.SerialNumber,
                    Status = "E",
                    Orderno = processOrderData.ProcessOrder,
                    Material = processOrderData.Material,
                    Batch = processOrderData.Batch,
                    UpdatedQuantity = 0,
                    UpdatedTime = 0,
                    UpdatedDate = 0,
                    created = DateTime.Now,
                    ErrosRemarks = ex.Message.ToString()
                };

                return res;
            }

            return new SapResponse();
        }

        private static void WriteLog(string message)
        {
            string exePath1 = AppDomain.CurrentDomain.BaseDirectory;
            string logPath1 = Path.Combine(exePath1, "ProductionConfirmation_ErrorLog.txt");
            string logContent1 = $"[{DateTime.Now}] Exception: {message}{Environment.NewLine}{message}{Environment.NewLine}";

            File.AppendAllText(logPath1, logContent1);
        }


    }

    public class SapResponse
    {
        public string Remarks { get; set; }
        public string Plant { get; set; }
        public string Serial_Number { get; set; }
        public string Status { get; set; }
        public string Orderno { get; set; }
        public string Material { get; set; }
        public string Batch { get; set; }
        public int? UpdatedQuantity { get; set; }
        public int UpdatedTime { get; set; } // TIME in SQL
        public int UpdatedDate { get; set; } // DATE in SQL
        public DateTime? created { get; set; }
        public string ErrosRemarks { get; set; }
    }

}

