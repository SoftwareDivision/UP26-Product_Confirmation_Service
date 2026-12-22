using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static WindowsFormsApp4.ExternalApiServiceProductionOrder;

namespace WindowsFormsApp4
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            dataGridView1.Rows.Clear();
            dataGridView1.Columns.Clear();

            dataGridView1.Columns.Add("Plant", "Plant");
            dataGridView1.Columns.Add("SerialNumber", "Serial Number");
            dataGridView1.Columns.Add("Material", "Material");
            dataGridView1.Columns.Add("PA_Date", "PA_Date");
            dataGridView1.Columns.Add("PA_Time", "PA_Time");
            dataGridView1.Columns.Add("PostingDate", "PostingDate");
            dataGridView1.Columns.Add("SalesUnit", "Sales Unit");
            dataGridView1.Columns.Add("SecondScanDate", "SecondScanDate");
            dataGridView1.Columns.Add("SecondScanTime", "SecondScanTime");
            dataGridView1.Columns.Add("RecordSendingDate", "RecordSendingDate");
            dataGridView1.Columns.Add("RecordSendingTime", "RecordSendingTime");
            dataGridView1.Columns.Add("Username", "Username");
            dataGridView1.Columns.Add("ProcessOrder", "Process Order");
            dataGridView1.Columns.Add("OrderType", "Order Type");
            dataGridView1.Columns.Add("ScannedQuantity", "Scanned Quantity");
            dataGridView1.Columns.Add("UnitOfEntry", "Unit of Entry");
            dataGridView1.Columns.Add("Batch", "Batch");
            dataGridView1.Columns.Add("BatchMfgDate", "Batch Mfg Date");
            dataGridView1.Columns.Add("Status", "Status");
            dataGridView1.Columns.Add("UnbinnedFlag", "UnbinnedFlag");
            dataGridView1.Columns.Add("PI_Flag", "PI_Flag");
            dataGridView1.Columns.Add("SrNo", "Sr No");
            dataGridView1.Columns.Add("Year", "Year");
            dataGridView1.Columns.Add("Month", "Month");
            dataGridView1.Columns.Add("TodayDate", "Today Date");
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            button1.Enabled = false;
            button1.BackColor = Color.Red;
            progressBar1.MarqueeAnimationSpeed = 30;
            dataGridView1.Rows.Clear();

            try
            {
                await SyncProductionOrdersAsync();
                MessageBox.Show(
                    "Production Confirmation is completed",
                    "Information",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog(ex.ToString());
                MessageBox.Show("Unexpected error occurred.", "Error");
            }
            finally
            {
                progressBar1.MarqueeAnimationSpeed = 0;
                button1.BackColor = Color.Chartreuse;
                button1.Enabled = true;
            }
        }

        private async Task SyncProductionOrdersAsync()
        {
            DBHelper db = new DBHelper();
            string query = "SELECT * FROM ProductionConfirmation";

            DataTable result = await db.ExecuteQueryAsync(query);

            if (result.Rows.Count == 0)
            {
                WriteLog("No plants found.");
                return;
            }

             var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(60)
            };

            var apiService = new ExternalApiServiceProductionOrder(httpClient);

            foreach (DataRow row in result.Rows)
            {
                string plantName = row["Plant"]?.ToString();
                string code = row["Code"]?.ToString();
                bool isActive = Convert.ToBoolean(row["ApiIsActive"]);

                if (!isActive)
                    continue;

                WriteLog($"Active Plant: {plantName}, Code: {code}");

                try
                {
                    var apiResult = await apiService.GetProductionOrdersAsync(
                        plant: code,
                        startDate: DateTime.Now,
                        orderType: "YPI2",
                        username: "MDM_OP",
                        password: "Order@123",
                        ct: CancellationToken.None
                    );

                    if (apiResult?.Response != null && apiResult.Response.Count > 0)
                    {
                        WriteLog($"Fetched {apiResult.Response.Count} production orders for plant {code}");

                        // Create list to hold mapped production orders
                        var productionOrders = new List<ProductionOrder>();

                        foreach (var dto in apiResult?.Response ?? Enumerable.Empty<ProductionOrderDtoNew>())
                        {
                            var productionOrder = new ProductionOrder
                            {
                                Id = 0,
                                PlantCode = dto.Plant,
                                // safely split "000001257540-0020" → 1257540
                                OrderNo = int.TryParse(dto.ProductionOrder?.Split('-')?[0], out var ordNo)
                                            ? ordNo : 0,

                                Material = dto.Material,
                                CurQTY = 0,
                                BalQTY = 0,
                                ComFlag = "0",


                                // convert YYYYMMDD → DateTime
                                BsDate = DateTime.TryParseExact(
                                            dto.OrderStartDateYmd.ToString(),
                                            "yyyyMMdd",
                                            CultureInfo.InvariantCulture,
                                            DateTimeStyles.None,
                                            out var parsedDate)
                                            ? parsedDate : DateTime.MinValue,

                                // convert quantity "100.000 " → int 100
                                OrderQty = decimal.TryParse(dto.TotalQuantityRaw?.Trim(), out var decVal)
                                            ? (int)Math.Round(decVal)
                                            : 0,

                                UOM = dto.ProductionUom,
                                UploadDate = DateTime.Now.Date,
                                UploadTime = DateTime.Now.ToShortTimeString() + "-API-",
                                UpdateDate = DateTime.Now.Date,
                                UpdateTime = DateTime.Now.ToShortTimeString(),
                                OverDelivery = 0,
                                UnderDelivery = 0,

                                // convert MRP "0 " → decimal 0
                                MRP = decimal.TryParse(dto.MaterialMrpRaw?.Trim(), out var mrp)
                                        ? mrp : 0,
                                PackLine2 = "-"

                            };

                            productionOrders.Add(productionOrder);
                        }

                        if (productionOrders != null && productionOrders.Any())
                        {


                            int inserted = await repo.InsertNewProductionOrdersAsync(productionOrders);
                            Console.WriteLine($"Inserted {inserted} records.");
                        }
                        else
                        {
                            Console.WriteLine("No items to insert.");
                        }
                    }
                    else
                    {
                        WriteLog($"No production orders returned for plant {code}");
                    }
                }
                catch (Exception ex)
                {
                    WriteLog($"API error for plant {code}: {ex.Message}");
                }
            }
        }

        private void WriteLog(string message)
        {
            string exePath = AppDomain.CurrentDomain.BaseDirectory;
            string logPath = Path.Combine(exePath, "ProductionConfirmation_ErrorLog.txt");
            File.AppendAllText(
                logPath,
                $"[{DateTime.Now}] {message}{Environment.NewLine}"
            );
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            progressBar1.Style = ProgressBarStyle.Marquee;
            progressBar1.MarqueeAnimationSpeed = 0;
        }
    }

    public class ProductionOrder
    {
        public int Id { get; set; }

        public int? OrderNo { get; set; }

        public string PlantCode { get; set; }
        
        public string Material { get; set; }

        
        public string MaterialDescription { get; set; }

        public int? OrderQty { get; set; }

        public string UOM { get; set; }
        
        public string Batch { get; set; }

        public DateTime? BsDate { get; set; }

        public int? CurQTY { get; set; }

        public int? BalQTY { get; set; }

        public string ComFlag { get; set; }

        public DateTime? UploadDate { get; set; }

        public string UploadTime { get; set; }

        public DateTime? UpdateDate { get; set; }

        public string UpdateTime { get; set; }

        public decimal MRP { get; set; }

        public decimal? OverDelivery { get; set; }

        public decimal? UnderDelivery { get; set; }

        
        public string PlantName { get; set; }

        
        public string PackLine { get; set; }

        
        public string PackLine2 { get; set; }
    }

}
