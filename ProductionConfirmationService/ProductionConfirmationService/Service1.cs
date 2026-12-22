using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Net;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.VariantTypes;

namespace ProductionConfirmationService
{
    public partial class Service1 : ServiceBase
    {

        private static System.Timers.Timer timer;
        private int intervalMinutes;

        public Service1()
        {
            InitializeComponent();
        }

        protected override void OnStart(string[] args)
        {
            // Read interval from App.config
            if (!int.TryParse(ConfigurationManager.AppSettings["IntervalMinutes"], out intervalMinutes))
                intervalMinutes = 30;

            WriteLog("IntervalMinutes: " + intervalMinutes);

            if (intervalMinutes == 0)
            {
                Thread thread = new Thread(new ThreadStart(RunContinuously));
                thread.IsBackground = true;
                thread.Start();
            }
            else if (intervalMinutes == -1) // Special value for "hourly at top of the hour"
            {
                AlignToNextHour();
            }
            else
            {
                WriteLog("Timer tiggered");

                timer = new System.Timers.Timer(intervalMinutes * 60 * 1000); // X minutes
                timer.Elapsed += new ElapsedEventHandler(OnTimedEvent);
                timer.AutoReset = true;
                timer.Enabled = true;
            }
        }

        private async void RunContinuously()
        {
            while (true)
            {
                try
                {
                    DBHelper db = new DBHelper();

                    string query = "SELECT IsActive FROM ServiceControl WHERE ServiceName = @ServiceName";
                    var parameters = new List<SqlParameter>
                    {
                        new SqlParameter("@ServiceName", "ProductionConfirmationService")
                    };

                    DataTable result = await db.ExecuteQueryAsync(query, parameters);

                    bool shouldRun = false;

                    if (result.Rows.Count > 0 && result.Rows[0]["IsActive"] != DBNull.Value)
                    {
                        shouldRun = Convert.ToBoolean(result.Rows[0]["IsActive"]);
                    }

                    if (shouldRun)
                    {
                        WriteLog($"[{DateTime.Now}] Service Started and Activated");

                        await DoWork();

                        // deactivate service so it doesn't run again
                        string updateQuery = "UPDATE ServiceControl SET IsActive = 0 WHERE ServiceName = @ServiceName";
                        var updateParams = new List<SqlParameter>
                {
                    new SqlParameter("@ServiceName", "ProductionConfirmationService")
                };

                        int rowsAffected = await db.ExecuteNonQueryAsync(updateQuery, updateParams);

                        WriteLog($"[{DateTime.Now}] Service completed and deactivated.");
                    }
                }
                catch (Exception ex)
                {
                    WriteLog($"[{DateTime.Now}] Exception: {ex.Message.ToString()}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}");
                }

                await Task.Delay(50); // Wait 5 seconds before next check
            }
        }


        private void AlignToNextHour()
        {
            DateTime now = DateTime.Now;
            DateTime nextHour = now.AddHours(1).Date.AddHours(now.Hour + 1);
            double msUntilNextHour = (nextHour - now).TotalMilliseconds;

            var alignTimer = new System.Timers.Timer(msUntilNextHour);
            alignTimer.Elapsed += (s, e) =>
            {
                alignTimer.Stop();
                alignTimer.Dispose();

                OnTimedEvent(s, null); // run first at aligned hour

                timer = new System.Timers.Timer(3600000); // every 1 hour
                timer.Elapsed += OnTimedEvent;
                timer.AutoReset = true;
                timer.Start();
            };
            alignTimer.AutoReset = false;
            alignTimer.Start();
        }



        private async void OnTimedEvent(object sender, ElapsedEventArgs e)
        {
            try
            {
                WriteLog($"[{DateTime.Now}] Service Started and Activated");
                await DoWork();
                WriteLog($"[{DateTime.Now}] Service completed and deactivated.");
            }
            catch (Exception ex)
            {
                WriteLog($"[{DateTime.Now}] Error occurred while Timer error: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            }
        }


        private async Task DoWork()
        {



            int Inconsistant = 0;
            int success = 0;
            int error = 0;

            await Task.Run(async () =>
            {
                try
                {
                    DBHelper db = new DBHelper();
                    string query = "SELECT * FROM ProductionConfirmation";

                    DataTable result = await db.ExecuteQueryAsync(query);

                    if (result.Rows.Count > 0)
                    {

                        // Create new DataTable with structure
                        DataTable exportTable = new DataTable();
                        exportTable.Columns.Add("Plant");
                        exportTable.Columns.Add("SerialNumber");
                        exportTable.Columns.Add("Material");
                        exportTable.Columns.Add("PA_Date", typeof(DateTime));
                        exportTable.Columns.Add("PA_Time", typeof(TimeSpan));
                        exportTable.Columns.Add("PostingDate", typeof(DateTime));
                        exportTable.Columns.Add("SalesUnit");
                        exportTable.Columns.Add("SecondScanDate", typeof(DateTime));
                        exportTable.Columns.Add("SecondScanTime", typeof(TimeSpan));
                        exportTable.Columns.Add("RecordSendingDate", typeof(DateTime));
                        exportTable.Columns.Add("RecordSendingTime", typeof(TimeSpan));
                        exportTable.Columns.Add("Username");
                        exportTable.Columns.Add("ProcessOrder");
                        exportTable.Columns.Add("OrderType");
                        exportTable.Columns.Add("ScannedQuantity", typeof(int));
                        exportTable.Columns.Add("UnityOfEntry");
                        exportTable.Columns.Add("Batch");
                        exportTable.Columns.Add("BatchMfgDate", typeof(DateTime));
                        exportTable.Columns.Add("SerialStatus");
                        exportTable.Columns.Add("UnbinnedFlag");
                        exportTable.Columns.Add("PI_Flag");
                        exportTable.Columns.Add("srno", typeof(int));
                        exportTable.Columns.Add("genyear", typeof(int));
                        exportTable.Columns.Add("genmonth", typeof(int));
                        exportTable.Columns.Add("Genrdate", typeof(DateTime));




                        foreach (DataRow row in result.Rows)
                        {
                            string plantName = row["Plant"].ToString();
                            string code = row["Code"].ToString();
                            bool isActive = Convert.ToBoolean(row["IsActive"]);

                            if (isActive == true)
                            {
                                WriteLog($"Active Plant: {plantName}, Code: {code}");

                                //string query1 = @"WITH Ranked AS ( SELECT *, ROW_NUMBER() OVER (PARTITION BY NewBarcode ORDER BY NewBarcode) AS rn FROM BarcodePrint WITH (NOLOCK) WHERE NewPlant = 'HA' AND SapFlag = '0') SELECT * FROM Ranked WHERE rn = 1 ORDER BY NewBarcode";

                                string query1 = @"select * from BarcodePrint where NewPlant=@plant and SapFlag='0' order by SapFlag";

                                DBHelper db1 = new DBHelper();

                                var parameters = new List<SqlParameter> { new SqlParameter("@plant", code) };

                                DataTable Barcoderesult = await db1.ExecuteQueryAsync(query1, parameters);

                                if (Barcoderesult.Rows.Count > 0)
                                {

                                    var distinctRows = Barcoderesult.AsEnumerable()
                                    .GroupBy(row1 => row1["NewBarcode"].ToString())
                                    .Select(group => group.First())
                                    .CopyToDataTable(); // Create a new DataTable from results

                                    List<object> groupedResults = new List<object>();

                                    try
                                    {
                                        groupedResults = distinctRows
                                            .AsEnumerable()
                                            .GroupBy(b => new
                                            {
                                                NewPlant = b.Field<string>("NewPlant"),
                                                OrderNo = b.Field<int>("OrderNo"),
                                                OldSapCode = b.Field<string>("OldSapCode"),
                                                NewBatchNo = b.Field<string>("NewBatchNo"),
                                                Unit = b.Field<string>("unit")
                                            })
                                            .Select(g => new
                                            {
                                                Plant = g.Key.NewPlant,
                                                Order = g.Key.OrderNo,
                                                Material = g.Key.OldSapCode,
                                                Unit = g.Key.Unit,
                                                Batch = g.Key.NewBatchNo,
                                                Count = g.Count(),
                                                EntryDate = g.FirstOrDefault()?.Field<DateTime?>("EntryDate")
                                            })
                                            .ToList<object>();
                                    }
                                    catch (Exception ex)
                                    {
                                        WriteLog($"[{DateTime.Now}] Error occurred while Group Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                    }

                                    foreach (var item in groupedResults)
                                    {

                                        try
                                        {
                                            dynamic bar = item;

                                            int maxsrno = 0;

                                            try
                                            {
                                                string query3 = "SELECT ISNULL(MAX(SrNo), 0) + 1 AS NextSrNo FROM ProcessOrderData;";
                                                DBHelper db3 = new DBHelper();

                                                object result3 = await db3.ExecuteScalarAsync(query3);

                                                maxsrno = result3 != DBNull.Value ? Convert.ToInt32(result3) : 0;

                                            }
                                            catch (Exception ex)
                                            {

                                                WriteLog($"[{DateTime.Now}] Error occurred while ProcessOrderData Max Srno: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                            }


                                            string UserName = "";
                                            string OrderType = "";

                                            try
                                            {
                                                string query4 = "SELECT * FROM Miscellaneous";

                                                DBHelper db4 = new DBHelper();
                                                DataTable result4 = await db4.ExecuteQueryAsync(query4); // 🔄 Fixed query variable name

                                                // ✅ Use AsEnumerable and Field<T>() for DataTable LINQ
                                                UserName = result4.AsEnumerable()
                                                    .FirstOrDefault(e1 => e1.Field<string>("KeyName") == "User Name")
                                                    ?.Field<string>("KeyValue");

                                                OrderType = result4.AsEnumerable()
                                                    .FirstOrDefault(e1 => e1.Field<string>("KeyName") == "Order_Type")
                                                    ?.Field<string>("KeyValue");
                                            }
                                            catch (Exception ex)
                                            {
                                                WriteLog($"[{DateTime.Now}] Error occurred while querying Miscellaneous: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                            }


                                            var processdata = new ProcessOrderData
                                            {
                                                Plant = plantName,
                                                SerialNumber = "A" + maxsrno.ToString().PadLeft(16, '0'),
                                                Material = bar.Material,
                                                PA_Date = Convert.ToDateTime(DateTime.Now.ToString()),
                                                PA_Time = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                                PostingDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                                SalesUnit = bar.Unit,
                                                SecondScanDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                                SecondScanTime = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                                RecordSendingDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                                RecordSendingTime = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                                Username = UserName,
                                                ProcessOrder = bar.Order.ToString().PadLeft(12, '0'),
                                                OrderType = OrderType,
                                                ScannedQuantity = bar.Count,
                                                UnityOfEntry = bar.Unit,
                                                Batch = bar.Batch,
                                                BatchMfgDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                                SerialStatus = "N",
                                                UnbinnedFlag = "",
                                                PI_Flag = "",
                                                srno = maxsrno,
                                                genyear = DateTime.Now.Year,
                                                genmonth = DateTime.Now.Month,
                                                Genrdate = DateTime.Now.Date
                                            };



                                            bool isInserted = await InsertProcessOrderDataAsync(processdata);



                                            try
                                            {
                                                string querycount = @"
                                                                                                    WITH Top100 AS 
                                                                                                    (
                                                                                                        SELECT TOP (@scannedcount) * 
                                                                                                        FROM BarcodePrint 
                                                                                                        WHERE SapFlag = '0' 
                                                                                                            AND NewPlant = @Plant 
                                                                                                            AND Orderno = @Orderno 
                                                                                                            AND Newbatchno = @newbatch 
                                                                                                            AND oldsapcode = @oldsapcode 
                                                                                                        ORDER BY Newbarcode
                                                                                                    ) 
                                                                                                    UPDATE Top100 SET SapFlag = '1'";

                                                //                                string querycount = @"UPDATE BarcodePrint
                                                //SET SapFlag = '1'
                                                //WHERE OrderNo = @Orderno AND NewBatchNo = @newbatch AND OldSapCode = @oldsapcode
                                                //AND newbarcode IN (
                                                //    SELECT TOP (@newValue) newbarcode
                                                //    FROM BarcodePrint
                                                //    WHERE Newplant=@Plant and OrderNo = @Orderno AND NewBatchNo = @newbatch AND OldSapCode = @oldsapcode and sapflag='0'";


                                                List<SqlParameter> parametersData = new List<SqlParameter>
                                                                    {
                                                                                new SqlParameter("@Plant", code),
                                                                                new SqlParameter("@scannedcount", processdata.ScannedQuantity),
                                                                                new SqlParameter("@Orderno", processdata.ProcessOrder),
                                                                                new SqlParameter("@newbatch", processdata.Batch),
                                                                                new SqlParameter("@oldsapcode", processdata.Material)
                                                                    };

                                                int rowsAffected = 0;
                                                int maxRetries = 3;
                                                int attempt = 0;

                                                while (attempt < maxRetries)
                                                {
                                                    rowsAffected = await db.ExecuteNonQueryAsync(querycount, parametersData);

                                                    if (rowsAffected > 0)
                                                    {
                                                        WriteLog($"[{DateTime.Now}] Attempt {attempt + 1}: Updated {rowsAffected} rows for Process Order {processdata.ProcessOrder} with SapFlag = '1'");
                                                        break; // Success, exit loop
                                                    }

                                                    attempt++;
                                                    WriteLog($"[{DateTime.Now}] Attempt {attempt}: No rows updated for Process Order {processdata.ProcessOrder}. Retrying...");

                                                    await Task.Delay(1000); // Delay 1 second between retries
                                                }

                                                if (rowsAffected == 0)
                                                {
                                                    WriteLog($"[{DateTime.Now}] All {maxRetries} retry attempts failed to update Process Order {processdata.ProcessOrder}.");
                                                }
                                            }
                                            catch (Exception ex)
                                            {
                                                WriteLog($"[{DateTime.Now}] Error occurred while updating Barcode Print Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                            }

                                        }
                                        catch (Exception ex)
                                        {

                                            WriteLog($"[{DateTime.Now}] Error occurred while Looping Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                        }

                                    }

                                }




                                // Create new DataTable with structure
                                DataTable exportTableplant = new DataTable();
                                exportTableplant.Columns.Add("Plant");
                                exportTableplant.Columns.Add("SerialNumber");
                                exportTableplant.Columns.Add("Material");
                                exportTableplant.Columns.Add("PA_Date", typeof(DateTime));
                                exportTableplant.Columns.Add("PA_Time", typeof(TimeSpan));
                                exportTableplant.Columns.Add("PostingDate", typeof(DateTime));
                                exportTableplant.Columns.Add("SalesUnit");
                                exportTableplant.Columns.Add("SecondScanDate", typeof(DateTime));
                                exportTableplant.Columns.Add("SecondScanTime", typeof(TimeSpan));
                                exportTableplant.Columns.Add("RecordSendingDate", typeof(DateTime));
                                exportTableplant.Columns.Add("RecordSendingTime", typeof(TimeSpan));
                                exportTableplant.Columns.Add("Username");
                                exportTableplant.Columns.Add("ProcessOrder");
                                exportTableplant.Columns.Add("OrderType");
                                exportTableplant.Columns.Add("ScannedQuantity", typeof(int));
                                exportTableplant.Columns.Add("UnityOfEntry");
                                exportTableplant.Columns.Add("Batch");
                                exportTableplant.Columns.Add("BatchMfgDate", typeof(DateTime));
                                exportTableplant.Columns.Add("SerialStatus");
                                exportTableplant.Columns.Add("UnbinnedFlag");
                                exportTableplant.Columns.Add("PI_Flag");
                                exportTableplant.Columns.Add("srno", typeof(int));
                                exportTableplant.Columns.Add("genyear", typeof(int));
                                exportTableplant.Columns.Add("genmonth", typeof(int));
                                exportTableplant.Columns.Add("Genrdate", typeof(DateTime));



                                //New Datatable Creation with status
                                string query12 = @"SELECT * FROM Processorderdata WHERE plant=@plant and SerialStatus = 'N'";

                                DBHelper db12 = new DBHelper();

                                var parametersZ = new List<SqlParameter> { new SqlParameter("@plant", plantName) };

                                // No parameters needed
                                DataTable ProcessOrderdata = await db12.ExecuteQueryAsync(query12, parametersZ);

                                foreach (DataRow D1row in ProcessOrderdata.Rows)
                                {
                                    var processdata = new ProcessOrderData
                                    {
                                        Plant = plantName,
                                        SerialNumber = D1row["SerialNumber"].ToString(),
                                        Material = D1row["Material"].ToString(),
                                        PA_Date = Convert.ToDateTime(DateTime.Now.ToString()),
                                        PA_Time = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                        PostingDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                        SalesUnit = D1row["SalesUnit"].ToString(),
                                        SecondScanDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                        SecondScanTime = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                        RecordSendingDate = Convert.ToDateTime(DateTime.Now.ToString()),
                                        RecordSendingTime = Convert.ToDateTime(DateTime.Now.ToString()).TimeOfDay,
                                        Username = D1row["Username"].ToString(),
                                        ProcessOrder = D1row["ProcessOrder"].ToString(),
                                        OrderType = D1row["OrderType"].ToString(),
                                        ScannedQuantity = (int)D1row["ScannedQuantity"],
                                        UnityOfEntry = D1row["UnityOfEntry"].ToString(),
                                        Batch = D1row["Batch"].ToString(),
                                        BatchMfgDate = Convert.ToDateTime(D1row["BatchMfgDate"].ToString()),
                                        SerialStatus = "N",
                                        UnbinnedFlag = "",
                                        PI_Flag = "",
                                        srno = (int)D1row["srno"],
                                        genyear = DateTime.Now.Year,
                                        genmonth = DateTime.Now.Month,
                                        Genrdate = DateTime.Now.Date
                                    };


                                    int quantity = 0;

                                    try
                                    {
                                        string queryProductData = "SELECT OrderQty FROM ProductionOrder WHERE OrderNo = @orderNo";
                                        var parametersProductData = new List<SqlParameter>
                                        {
                                                    new SqlParameter("@orderNo", processdata.ProcessOrder)
                                        };

                                        DBHelper dbProductData = new DBHelper();
                                        DataTable resultProductData = await dbProductData.ExecuteQueryAsync(queryProductData, parametersProductData);

                                        if (resultProductData.Rows.Count > 0)
                                        {
                                            quantity = Convert.ToInt32(resultProductData.Rows[0]["OrderQty"]);
                                        }
                                        else
                                        {
                                            Console.WriteLine("No data found.");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        WriteLog($"[{DateTime.Now}] Error occurred while querying production order quantity: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                    }


                                    int totalScanned = 0;

                                    try
                                    {
                                        string querySum = "SELECT SUM(ScannedQuantity) AS TotalScanned FROM ProcessOrderData WHERE ProcessOrder = @orderNo";
                                        var parametersquerySum = new List<SqlParameter>
                                        {
                                                    new SqlParameter("@orderNo", processdata.ProcessOrder) // or D1row["OrderNo"]
                                        };

                                        DBHelper dbquerySum = new DBHelper();
                                        DataTable resultSum = await dbquerySum.ExecuteQueryAsync(querySum, parametersquerySum);

                                        if (resultSum.Rows.Count > 0 && resultSum.Rows[0]["TotalScanned"] != DBNull.Value)
                                        {
                                            totalScanned = Convert.ToInt32(resultSum.Rows[0]["TotalScanned"]);
                                        }
                                        else
                                        {
                                            Console.WriteLine("No scanned data found for the given order number.");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        WriteLog($"[{DateTime.Now}] Error occurred while summing scanned quantity: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                    }


                                    if (totalScanned <= quantity)
                                    {

                                        try
                                        {
                                            var data = await ExternalBarcodeApiService.InsertDataIntoSap(processdata);

                                            if (data.Remarks == "Success" && data.Orderno.Trim() == processdata.ProcessOrder.Trim() && data.Material.Trim() == processdata.Material.Trim() && (data.UpdatedQuantity == Convert.ToInt32(processdata.ScannedQuantity)))
                                            //if (data.Remarks == "Success")
                                            {
                                                try
                                                {
                                                    try
                                                    {
                                                        string querycount = @"Update ProcessOrderData set SerialStatus='S',PA_Date=@PA_Date,PA_Time=@PA_Time,PostingDate=@PostingDate,SecondScanDate=@SecondScanDate,SecondScanTime=@SecondScanTime,RecordSendingDate=@RecordSendingDate,RecordSendingTime=@RecordSendingTime where SerialNumber=@serialnumber;";

                                                        List<SqlParameter> parameterscount = new List<SqlParameter>
                                                        {
                                                                    new SqlParameter("@serialnumber", processdata.SerialNumber),
                                                                    new SqlParameter("@PA_Date", processdata.PA_Date),
                                                                    new SqlParameter("@PA_Time", processdata.PA_Time),
                                                                    new SqlParameter("@PostingDate", processdata.PostingDate),
                                                                    new SqlParameter("@SecondScanDate", processdata.SecondScanDate),
                                                                    new SqlParameter("@SecondScanTime", processdata.SecondScanTime),
                                                                    new SqlParameter("@RecordSendingDate", processdata.RecordSendingDate),
                                                                    new SqlParameter("@RecordSendingTime", processdata.RecordSendingTime),

                                                        };

                                                        int rowsAffected = await db.ExecuteNonQueryAsync(querycount, parameterscount);

                                                        exportTable.Rows.Add(
                                                            plantName,
                                                            D1row["SerialNumber"].ToString(),
                                                            D1row["Material"].ToString(),
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            DateTime.Now,
                                                            D1row["SalesUnit"].ToString(),
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            D1row["Username"].ToString(),
                                                            D1row["ProcessOrder"].ToString(),
                                                            D1row["OrderType"].ToString(),
                                                            Convert.ToInt32(D1row["ScannedQuantity"]),
                                                            D1row["UnityOfEntry"].ToString(),
                                                            D1row["Batch"].ToString(),
                                                            Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                            "S", "", "",
                                                            Convert.ToInt32(D1row["srno"]),
                                                            DateTime.Now.Year,
                                                            DateTime.Now.Month,
                                                            DateTime.Now.Date
                                                        );

                                                        exportTableplant.Rows.Add(
                                                            plantName,
                                                            D1row["SerialNumber"].ToString(),
                                                            D1row["Material"].ToString(),
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            DateTime.Now,
                                                            D1row["SalesUnit"].ToString(),
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            DateTime.Now,
                                                            DateTime.Now.TimeOfDay,
                                                            D1row["Username"].ToString(),
                                                            D1row["ProcessOrder"].ToString(),
                                                            D1row["OrderType"].ToString(),
                                                            Convert.ToInt32(D1row["ScannedQuantity"]),
                                                            D1row["UnityOfEntry"].ToString(),
                                                            D1row["Batch"].ToString(),
                                                            Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                            "S", "", "",
                                                            Convert.ToInt32(D1row["srno"]),
                                                            DateTime.Now.Year,
                                                            DateTime.Now.Month,
                                                            DateTime.Now.Date
                                                        );

                                                        success += 1;



                                                        Thread.Sleep(500);


                                                        WriteLog($"[{DateTime.Now}] Updated Process Order Data {processdata.ProcessOrder} with Quantity {processdata.ScannedQuantity} rows with SapFlag = '1'");

                                                    }
                                                    catch (Exception ex)
                                                    {

                                                        WriteLog($"[{DateTime.Now}] Error occurred while querying Updating Barcode Print Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                    }

                                                }
                                                catch (Exception ex)
                                                {

                                                    WriteLog($"[{DateTime.Now}] Error occurred while querying ProcessOrderData Insertion: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                }

                                            }
                                            else if (data.Remarks == "Error! Duplicate Serial No." && data.Orderno.Trim() == processdata.ProcessOrder.Trim() && data.Material.Trim() == processdata.Material.Trim() && (data.UpdatedQuantity == Convert.ToInt32(processdata.ScannedQuantity)))
                                            {
                                                try
                                                {
                                                    string querycount = @"Update ProcessOrderData set SerialStatus='S',PA_Date=@PA_Date,PA_Time=@PA_Time,PostingDate=@PostingDate,SecondScanDate=@SecondScanDate,SecondScanTime=@SecondScanTime,RecordSendingDate=@RecordSendingDate,RecordSendingTime=@RecordSendingTime where SerialNumber=@serialnumber;";

                                                    List<SqlParameter> parameterscount = new List<SqlParameter>
                                                        {
                                                                    new SqlParameter("@serialnumber", processdata.SerialNumber),
                                                                    new SqlParameter("@PA_Date", processdata.PA_Date),
                                                                    new SqlParameter("@PA_Time", processdata.PA_Time),
                                                                    new SqlParameter("@PostingDate", processdata.PostingDate),
                                                                    new SqlParameter("@SecondScanDate", processdata.SecondScanDate),
                                                                    new SqlParameter("@SecondScanTime", processdata.SecondScanTime),
                                                                    new SqlParameter("@RecordSendingDate", processdata.RecordSendingDate),
                                                                    new SqlParameter("@RecordSendingTime", processdata.RecordSendingTime),

                                                        };

                                                    int rowsAffected = await db.ExecuteNonQueryAsync(querycount, parameterscount);
                                                    string s = "Duplicate Serial Number Found in SAP for Process Order " + processdata.ProcessOrder + " and Material " + processdata.Material + " with Quantity " + processdata.ScannedQuantity;
                                                }
                                                catch (Exception ex)
                                                {

                                                    string s = ex.Message;
                                                }
                                                
                                            }
                                            else
                                            {
                                                

                                                if (!string.IsNullOrEmpty(data.Remarks) && data.Remarks.IndexOf("An error occurred while sending the request", StringComparison.OrdinalIgnoreCase) >= 0)
                                                {
                                                    // network Handle this error case
                                                    try
                                                    {
                                                        try
                                                        {
                                                            exportTable.Rows.Add(
                                                                plantName,
                                                                D1row["SerialNumber"].ToString(),
                                                                D1row["Material"].ToString(),
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                DateTime.Now,
                                                                D1row["SalesUnit"].ToString(),
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                D1row["Username"].ToString(),
                                                                D1row["ProcessOrder"].ToString(),
                                                                D1row["OrderType"].ToString(),
                                                                Convert.ToInt32(D1row["ScannedQuantity"]),
                                                                D1row["UnityOfEntry"].ToString(),
                                                                D1row["Batch"].ToString(),
                                                                Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                                "E", "", "",
                                                                Convert.ToInt32(D1row["srno"]),
                                                                DateTime.Now.Year,
                                                                DateTime.Now.Month,
                                                                DateTime.Now.Date
                                                            );

                                                            error += 1;

                                                            Thread.Sleep(500);

                                                            WriteLog(data.Remarks);
                                                            WriteLog($"[{DateTime.Now}] Updated Process Order Data {processdata.ProcessOrder} with Quantity {processdata.ScannedQuantity} rows with SapFlag = '1'");

                                                        }
                                                        catch (Exception ex)
                                                        {

                                                            WriteLog($"[{DateTime.Now}] Error occurred while querying Updating Barcode Print Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                        }
                                                    }
                                                    catch (Exception ex)
                                                    {

                                                        WriteLog($"[{DateTime.Now}] Error occurred while querying Adding Data in ProcessOrderData: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                    }

                                                }
                                                else
                                                {
                                                    //normal error

                                                    try
                                                    {
                                                        try
                                                        {
                                                            //string querycount = @"Update ProcessOrderData set SerialStatus='E',PA_Date=@PA_Date,PA_Time=@PA_Time,PostingDate=@PostingDate,SecondScanDate=@SecondScanDate,SecondScanTime=@SecondScanTime,RecordSendingDate=@RecordSendingDate,RecordSendingTime=@RecordSendingTime where SerialNumber=@serialnumber;";

                                                            //List<SqlParameter> parameterscountNew = new List<SqlParameter>
                                                            //{
                                                            //        new SqlParameter("@serialnumber", processdata.SerialNumber),
                                                            //        new SqlParameter("@PA_Date", processdata.PA_Date),
                                                            //        new SqlParameter("@PA_Time", processdata.PA_Time),
                                                            //        new SqlParameter("@PostingDate", processdata.PostingDate),
                                                            //        new SqlParameter("@SecondScanDate", processdata.SecondScanDate),
                                                            //        new SqlParameter("@SecondScanTime", processdata.SecondScanTime),
                                                            //        new SqlParameter("@RecordSendingDate", processdata.RecordSendingDate),
                                                            //        new SqlParameter("@RecordSendingTime", processdata.RecordSendingTime),

                                                            //};

                                                            //int rowsAffected = await db.ExecuteNonQueryAsync(querycount, parameterscountNew);

                                                            exportTable.Rows.Add(
                                                                plantName,
                                                                D1row["SerialNumber"].ToString(),
                                                                D1row["Material"].ToString(),
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                DateTime.Now,
                                                                D1row["SalesUnit"].ToString(),
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                DateTime.Now,
                                                                DateTime.Now.TimeOfDay,
                                                                D1row["Username"].ToString(),
                                                                D1row["ProcessOrder"].ToString(),
                                                                D1row["OrderType"].ToString(),
                                                                Convert.ToInt32(D1row["ScannedQuantity"]),
                                                                D1row["UnityOfEntry"].ToString(),
                                                                D1row["Batch"].ToString(),
                                                                Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                                "E", "", "",
                                                                Convert.ToInt32(D1row["srno"]),
                                                                DateTime.Now.Year,
                                                                DateTime.Now.Month,
                                                                DateTime.Now.Date
                                                            );

                                                            //exportTableplant.Rows.Add(
                                                            //    plantName,
                                                            //    D1row["SerialNumber"].ToString(),
                                                            //    D1row["Material"].ToString(),
                                                            //    DateTime.Now,
                                                            //    DateTime.Now.TimeOfDay,
                                                            //    DateTime.Now,
                                                            //    D1row["SalesUnit"].ToString(),
                                                            //    DateTime.Now,
                                                            //    DateTime.Now.TimeOfDay,
                                                            //    DateTime.Now,
                                                            //    DateTime.Now.TimeOfDay,
                                                            //    D1row["Username"].ToString(),
                                                            //    D1row["ProcessOrder"].ToString(),
                                                            //    D1row["OrderType"].ToString(),
                                                            //    Convert.ToInt32(D1row["ScannedQuantity"]),
                                                            //    D1row["UnityOfEntry"].ToString(),
                                                            //    D1row["Batch"].ToString(),
                                                            //    Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                            //    "E", "", "",
                                                            //    Convert.ToInt32(D1row["srno"]),
                                                            //    DateTime.Now.Year,
                                                            //    DateTime.Now.Month,
                                                            //    DateTime.Now.Date
                                                            //);





                                                            error += 1;

                                                            Thread.Sleep(500);

                                                            WriteLog(data.Remarks);
                                                            WriteLog($"[{DateTime.Now}] Updated Process Order Data {processdata.ProcessOrder} with Quantity {processdata.ScannedQuantity} rows with SapFlag = '1'");

                                                        }
                                                        catch (Exception ex)
                                                        {

                                                            WriteLog($"[{DateTime.Now}] Error occurred while querying Updating Barcode Print Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                        }
                                                    }
                                                    catch (Exception ex)
                                                    {

                                                        WriteLog($"[{DateTime.Now}] Error occurred while querying Adding Data in ProcessOrderData: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                                    }

                                                }

                                            }


                                            try
                                            {
                                                int inserted = await InsertSapResponseAsync(data);
                                                WriteLog($"[{DateTime.Now}] Process Order Data {processdata.ProcessOrder} Rows affected: {inserted}");
                                            }
                                            catch (Exception ex)
                                            {

                                                WriteLog($"[{DateTime.Now}] Error occurred while querying Adding Into Sap Response: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                            }


                                        }
                                        catch (Exception ex)
                                        {

                                            WriteLog($"[{DateTime.Now}] Error occurred while querying inactive plants: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                        }

                                    }
                                    else
                                    {


                                        try
                                        {
                                            string querycount = @"Update ProcessOrderData set SerialStatus='I' where SerialNumber=@serialnumber;";

                                            List<SqlParameter> parameterscount = new List<SqlParameter>
                                                    {
                                                                new SqlParameter("@serialnumber", processdata.SerialNumber)

                                                    };

                                            int rowsAffected = await db.ExecuteNonQueryAsync(querycount, parameterscount);

                                            exportTable.Rows.Add(
                                                plantName,
                                                D1row["SerialNumber"].ToString(),
                                                D1row["Material"].ToString(),
                                                DateTime.Now,
                                                DateTime.Now.TimeOfDay,
                                                DateTime.Now,
                                                D1row["SalesUnit"].ToString(),
                                                DateTime.Now,
                                                DateTime.Now.TimeOfDay,
                                                DateTime.Now,
                                                DateTime.Now.TimeOfDay,
                                                D1row["Username"].ToString(),
                                                D1row["ProcessOrder"].ToString(),
                                                D1row["OrderType"].ToString(),
                                                Convert.ToInt32(D1row["ScannedQuantity"]),
                                                D1row["UnityOfEntry"].ToString(),
                                                D1row["Batch"].ToString(),
                                                Convert.ToDateTime(D1row["BatchMfgDate"]),
                                                "I", "", "",
                                                Convert.ToInt32(D1row["srno"]),
                                                DateTime.Now.Year,
                                                DateTime.Now.Month,
                                                DateTime.Now.Date
                                            );

                                            //exportTableplant.Rows.Add(
                                            //    plantName,
                                            //    D1row["SerialNumber"].ToString(),
                                            //    D1row["Material"].ToString(),
                                            //    DateTime.Now,
                                            //    DateTime.Now.TimeOfDay,
                                            //    DateTime.Now,
                                            //    D1row["SalesUnit"].ToString(),
                                            //    DateTime.Now,
                                            //    DateTime.Now.TimeOfDay,
                                            //    DateTime.Now,
                                            //    DateTime.Now.TimeOfDay,
                                            //    D1row["Username"].ToString(),
                                            //    D1row["ProcessOrder"].ToString(),
                                            //    D1row["OrderType"].ToString(),
                                            //    Convert.ToInt32(D1row["ScannedQuantity"]),
                                            //    D1row["UnityOfEntry"].ToString(),
                                            //    D1row["Batch"].ToString(),
                                            //    Convert.ToDateTime(D1row["BatchMfgDate"]),
                                            //    "I", "", "",
                                            //    Convert.ToInt32(D1row["srno"]),
                                            //    DateTime.Now.Year,
                                            //    DateTime.Now.Month,
                                            //    DateTime.Now.Date
                                            //);


                                            Inconsistant += 1;

                                            Thread.Sleep(500);


                                            WriteLog($"[{DateTime.Now}] Updated Process Order Data {processdata.ProcessOrder} with Quantity {processdata.ScannedQuantity} rows with SapFlag = '1'");

                                        }
                                        catch (Exception ex)
                                        {

                                            WriteLog($"[{DateTime.Now}] Error occurred while querying Updating Barcode Print Data: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                                        }


                                    }

                                }



                                //Send mail Plant Wise

                                try
                                {
                                    if (exportTableplant != null && exportTableplant.Rows.Count > 0)
                                    {
                                        int successCountExport = exportTableplant.AsEnumerable()
                                        .Count(rowexport => rowexport["SerialStatus"].ToString().Equals("S", StringComparison.OrdinalIgnoreCase));

                                        //int errorCountExport = exportTableplant.AsEnumerable()
                                        //    .Count(rowexport => rowexport["SerialStatus"].ToString().Equals("E", StringComparison.OrdinalIgnoreCase));

                                        //int InconsistantCountExport = exportTableplant.AsEnumerable()
                                        //    .Count(rowexport => rowexport["SerialStatus"].ToString().Equals("I", StringComparison.OrdinalIgnoreCase));


                                        try
                                        {
                                            string querymail = "SELECT TOP 1 smtpHost, smtpPort, username, password FROM smtpdetails";
                                            DBHelper dbmail = new DBHelper();
                                            DataTable dtemail = await dbmail.ExecuteQueryAsync(querymail);

                                            if (dtemail.Rows.Count == 0)
                                            {
                                                Console.WriteLine("No SMTP configuration found in database.");
                                                return;
                                            }

                                            DataRow smtpRow = dtemail.Rows[0];
                                            string smtpHost = smtpRow["smtpHost"].ToString();
                                            int smtpPort = int.TryParse(smtpRow["smtpPort"].ToString(), out int port) ? port : 587;
                                            string username = smtpRow["username"].ToString();
                                            string password = smtpRow["password"].ToString();


                                            // 2. Convert DataTable to Excel and save to MemoryStream
                                            MemoryStream ms = new MemoryStream();
                                            using (var workbook = new XLWorkbook())
                                            {
                                                workbook.Worksheets.Add(exportTableplant, "Production_Confirmation_Data");
                                                workbook.SaveAs(ms);
                                            }
                                            ms.Position = 0; // Reset stream position



                                            List<string> emailList = new List<string>();

                                            string queryemail = "SELECT EmailAddress  FROM EmailRecipients WHERE PlantCode = @PlantCode AND IsActive = 1";

                                            var parametersemail = new List<SqlParameter>
                                        {
                                                    new SqlParameter("@PlantCode", plantName) // plantName is your variable
                                        };

                                            DataTable dtemailplant = await db.ExecuteQueryAsync(queryemail, parametersemail);

                                            foreach (DataRow rowemail in dtemailplant.Rows)
                                            {
                                                emailList.Add(rowemail["EmailAddress"].ToString());
                                            }




                                            if (emailList.Count > 0)
                                            {
                                                // Create the email message
                                                MailMessage mail = new MailMessage();
                                                mail.From = new MailAddress(username);
                                                foreach (var email in emailList)
                                                {
                                                    mail.To.Add(email);
                                                }

                                                mail.Subject = "Production Confirmation";
                                                mail.Body = $@"
            <html>
            <body style='font-family:Arial;font-size:14px;'>
                <p>Dear Team,</p>

                <p>This is to confirm the production order processing summary.</p>

                <p><strong>Summary:</strong></p>
                <ul>
                    <li><strong>Success:</strong> {successCountExport} </li>
                </ul>

                <p>The detailed report is attached as an Excel sheet.</p>

                <p>Regards,<br><strong>Production System</strong><br><i>Auto-generated mail</i></p>
            </body>
            </html>";
                                                mail.IsBodyHtml = true;



                                                Attachment attachment = new Attachment(ms, "Report.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                                                mail.Attachments.Add(attachment);


                                                // Configure SMTP client
                                                SmtpClient smtpClient = new SmtpClient(smtpHost, smtpPort);
                                                smtpClient.Credentials = new NetworkCredential(username, password);
                                                smtpClient.EnableSsl = true; // Most SMTP servers require SSL/TLS

                                                smtpClient.Send(mail);

                                                WriteLog("Email sent plant successfully.");
                                            }


                                        }
                                        catch (Exception ex)
                                        {
                                            WriteLog("Error sending email: " + ex.Message);

                                        }
                                    }

                                }
                                catch (Exception ex)
                                {

                                    WriteLog("Email error while Sending " + ex.Message.ToString());
                                }




                            }

                        }


                        DataTable newdata = exportTable;



                        if (newdata == null || newdata.Rows.Count == 0)
                        {

                        }
                        else
                        {




                            int successCount = newdata.AsEnumerable()
                            .Count(row => row["SerialStatus"].ToString().Equals("S", StringComparison.OrdinalIgnoreCase));

                            int errorCount = newdata.AsEnumerable()
                                .Count(row => row["SerialStatus"].ToString().Equals("E", StringComparison.OrdinalIgnoreCase));

                            int InconsistantCount = newdata.AsEnumerable()
                                .Count(row => row["SerialStatus"].ToString().Equals("I", StringComparison.OrdinalIgnoreCase));




                            try
                            {
                                string querymail = "SELECT TOP 1 smtpHost, smtpPort, username, password FROM smtpdetails";
                                DBHelper dbmail = new DBHelper();
                                DataTable dt = await dbmail.ExecuteQueryAsync(querymail);

                                if (dt.Rows.Count == 0)
                                {
                                    Console.WriteLine("No SMTP configuration found in database.");
                                    return;
                                }

                                DataRow smtpRow = dt.Rows[0];
                                string smtpHost = smtpRow["smtpHost"].ToString();
                                int smtpPort = int.TryParse(smtpRow["smtpPort"].ToString(), out int port) ? port : 587;
                                string username = smtpRow["username"].ToString();
                                string password = smtpRow["password"].ToString();



                                //send mail to Haldiram Team if Erorr Occured
                                if (errorCount > 0 || InconsistantCount > 0)
                                {

                                    var filteredRows = newdata.AsEnumerable()
                                    .Where(row => row["SerialStatus"].ToString().Equals("E", StringComparison.OrdinalIgnoreCase) ||
                                                row["SerialStatus"].ToString().Equals("I", StringComparison.OrdinalIgnoreCase));

                                    DataTable filteredData = filteredRows.Any()
                                        ? filteredRows.CopyToDataTable()
                                        : newdata.Clone(); // empty table with same schema



                                    // 2. Convert DataTable to Excel and save to MemoryStream
                                    MemoryStream ms = new MemoryStream();
                                    using (var workbook = new XLWorkbook())
                                    {
                                        workbook.Worksheets.Add(filteredData, "Production_Confirmation_Data");
                                        workbook.SaveAs(ms);
                                    }
                                    ms.Position = 0; // Reset stream position



                                    List<string> emailList = new List<string>();

                                    string queryemail = "SELECT EmailAddress FROM EmailRecipients WHERE plantcode='HO' and IsActive = 1";
                                    DataTable dtemail = await db.ExecuteQueryAsync(queryemail); // Example helper method

                                    foreach (DataRow rowemail in dtemail.Rows)
                                    {
                                        emailList.Add(rowemail["EmailAddress"].ToString());
                                    }



                                    if (emailList.Count > 0)
                                    {
                                        // Create the email message
                                        MailMessage mail = new MailMessage();
                                        mail.From = new MailAddress(username);
                                        foreach (var email in emailList)
                                        {
                                            mail.To.Add(email);
                                        }

                                        mail.Subject = "Production Confirmation";
                                        mail.Body = $@"
            <html>
            <body style='font-family:Arial;font-size:14px;'>
                <p>Dear Team,</p>

                <p>This is to confirm the production order processing summary.</p>

                <p><strong>Summary:</strong></p>
                <ul>
                    <li><strong>Success:</strong> {successCount} </li>
                    <li><strong>Error:</strong> {errorCount} </li>
                    <li><strong>In-Consistant Data:</strong> {InconsistantCount} </li>
                </ul>

                <p>The detailed report is attached as an Excel sheet.</p>

                <p>Regards,<br><strong>Production System</strong><br><i>Auto-generated mail</i></p>
            </body>
            </html>";
                                        mail.IsBodyHtml = true;



                                        Attachment attachment = new Attachment(ms, "Report.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                                        mail.Attachments.Add(attachment);


                                        // Configure SMTP client
                                        SmtpClient smtpClient = new SmtpClient(smtpHost, smtpPort);
                                        smtpClient.Credentials = new NetworkCredential(username, password);
                                        smtpClient.EnableSsl = true; // Most SMTP servers require SSL/TLS

                                        smtpClient.Send(mail);

                                        WriteLog("Email sent successfully.");
                                    }





                                }


                                //Send Mail to soft Only
                                if (successCount > 0 || errorCount > 0 || InconsistantCount > 0)
                                {

                                    // 2. Convert DataTable to Excel and save to MemoryStream
                                    MemoryStream ms = new MemoryStream();
                                    using (var workbook = new XLWorkbook())
                                    {
                                        workbook.Worksheets.Add(newdata, "Production_Confirmation_Data");
                                        workbook.SaveAs(ms);
                                    }
                                    ms.Position = 0; // Reset stream position



                                    List<string> emailList = new List<string>();

                                    string queryemail = "SELECT EmailAddress FROM EmailRecipients WHERE plantcode='ME' and IsActive = 1";
                                    DataTable dtemail = await db.ExecuteQueryAsync(queryemail); // Example helper method

                                    foreach (DataRow rowemail in dtemail.Rows)
                                    {
                                        emailList.Add(rowemail["EmailAddress"].ToString());
                                    }



                                    if (emailList.Count > 0)
                                    {
                                        // Create the email message
                                        MailMessage mail = new MailMessage();
                                        mail.From = new MailAddress(username);
                                        foreach (var email in emailList)
                                        {
                                            mail.To.Add(email);
                                        }

                                        mail.Subject = "Production Confirmation";
                                        mail.Body = $@"
            <html>
            <body style='font-family:Arial;font-size:14px;'>
                <p>Dear Team,</p>

                <p>This is to confirm the production order processing summary.</p>

                <p><strong>Summary:</strong></p>
                <ul>
                    <li><strong>Success:</strong> {successCount} </li>
                    <li><strong>Error:</strong> {errorCount} </li>
                    <li><strong>In-Consistant Data:</strong> {InconsistantCount} </li>
                </ul>

                <p>The detailed report is attached as an Excel sheet.</p>

                <p>Regards,<br><strong>Production System</strong><br><i>Auto-generated mail</i></p>
            </body>
            </html>";
                                        mail.IsBodyHtml = true;



                                        Attachment attachment = new Attachment(ms, "Report.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                                        mail.Attachments.Add(attachment);


                                        // Configure SMTP client
                                        SmtpClient smtpClient = new SmtpClient(smtpHost, smtpPort);
                                        smtpClient.Credentials = new NetworkCredential(username, password);
                                        smtpClient.EnableSsl = true; // Most SMTP servers require SSL/TLS

                                        smtpClient.Send(mail);

                                        WriteLog("Email sent successfully.");
                                    }

                                }

                            }
                            catch (Exception ex)
                            {
                                WriteLog("Error sending email: " + ex.Message);

                            }
                        }


                    }
                    else
                    {
                        WriteLog($"[{DateTime.Now}] No inactive plants found.");

                    }
                }
                catch (Exception ex)
                {
                    WriteLog($"[{DateTime.Now}] Error occurred while querying inactive plants: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                }
            });


        }

        protected override void OnStop()
        {
            if (timer != null)
                timer.Stop();
        }

        //private void WriteLog(string message)
        //{
        //    string exePath1 = AppDomain.CurrentDomain.BaseDirectory;
        //    string logPath1 = Path.Combine(exePath1, "ProductionConfirmation_ErrorLog.txt");
        //    //string logContent1 = $"[{DateTime.Now}] Exception: {message}{Environment.NewLine}{message}{Environment.NewLine}";

        //    File.AppendAllText(logPath1, message);
        //}

        private static void WriteLog(string message)
        {
            try
            {
                string exePath = AppDomain.CurrentDomain.BaseDirectory;
                string logDir = Path.Combine(exePath, "Logs");

                // Ensure Logs directory exists
                if (!Directory.Exists(logDir))
                {
                    Directory.CreateDirectory(logDir);
                }

                // Create daily log file like Logs\2025-07-21.txt
                string logFileName = DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                string logPath = Path.Combine(logDir, logFileName);

                string logContent = $"{message}{Environment.NewLine}";

                File.AppendAllText(logPath, logContent);
            }
            catch
            {
                // Optional: fail silently or log to event viewer if desired
            }
        }



        public async Task<bool> InsertProcessOrderDataAsync(ProcessOrderData data)
        {
            string query = @"
            INSERT INTO ProcessOrderData (
                Plant, SerialNumber, Material, PA_Date, PA_Time, PostingDate,
                SalesUnit, SecondScanDate, SecondScanTime, RecordSendingDate,
                RecordSendingTime, Username, ProcessOrder, OrderType,
                ScannedQuantity, UnityOfEntry, Batch, BatchMfgDate, SerialStatus,
                UnbinnedFlag, PI_Flag, SrNo, GenYear, GenMonth, Genrdate
            ) VALUES (
                @Plant, @SerialNumber, @Material, @PA_Date, @PA_Time, @PostingDate,
                @SalesUnit, @SecondScanDate, @SecondScanTime, @RecordSendingDate,
                @RecordSendingTime, @Username, @ProcessOrder, @OrderType,
                @ScannedQuantity, @UnityOfEntry, @Batch, @BatchMfgDate, @SerialStatus,
                @UnbinnedFlag, @PI_Flag, @SrNo, @GenYear, @GenMonth, @Genrdate
            );";

            List<SqlParameter> parameters = new List<SqlParameter>
            {
                new SqlParameter("@Plant", data.Plant ?? (object)DBNull.Value),
                new SqlParameter("@SerialNumber", data.SerialNumber ?? (object)DBNull.Value),
                new SqlParameter("@Material", data.Material ?? (object)DBNull.Value),
                new SqlParameter("@PA_Date", data.PA_Date),
                new SqlParameter("@PA_Time", data.PA_Time),
                new SqlParameter("@PostingDate", data.PostingDate),
                new SqlParameter("@SalesUnit", data.SalesUnit ?? (object)DBNull.Value),
                new SqlParameter("@SecondScanDate", data.SecondScanDate),
                new SqlParameter("@SecondScanTime", data.SecondScanTime),
                new SqlParameter("@RecordSendingDate", data.RecordSendingDate),
                new SqlParameter("@RecordSendingTime", data.RecordSendingTime),
                new SqlParameter("@Username", data.Username ?? (object)DBNull.Value),
                new SqlParameter("@ProcessOrder", data.ProcessOrder ?? (object)DBNull.Value),
                new SqlParameter("@OrderType", data.OrderType ?? (object)DBNull.Value),
                new SqlParameter("@ScannedQuantity", data.ScannedQuantity),
                new SqlParameter("@UnityOfEntry", data.UnityOfEntry ?? (object)DBNull.Value),
                new SqlParameter("@Batch", data.Batch ?? (object)DBNull.Value),
                new SqlParameter("@BatchMfgDate", data.BatchMfgDate),
                new SqlParameter("@SerialStatus", data.SerialStatus ?? (object)DBNull.Value),
                new SqlParameter("@UnbinnedFlag", data.UnbinnedFlag ?? (object)DBNull.Value),
                new SqlParameter("@PI_Flag", data.PI_Flag ?? (object)DBNull.Value),
                new SqlParameter("@SrNo", data.srno),
                new SqlParameter("@GenYear", data.genyear),
                new SqlParameter("@GenMonth", data.genmonth),
                new SqlParameter("@Genrdate", data.Genrdate)
            };

            DBHelper db = new DBHelper();
            int rowsAffected = await db.ExecuteNonQueryAsync(query, parameters);

            return rowsAffected > 0; // Return true if insert was successful
        }


        //    public async Task<int> InsertSapResponseAsync(SapResponse response)
        //    {
        //        string query = @"
        //    INSERT INTO SapResponse (Remarks, Plant, Serial_Number, Status)
        //    VALUES (@Remarks, @Plant, @Serial_Number, @Status);
        //";

        //        List<SqlParameter> parameters = new List<SqlParameter>
        //{
        //    new SqlParameter("@Remarks", response.Remarks ?? (object)DBNull.Value),
        //    new SqlParameter("@Plant", response.Plant ?? (object)DBNull.Value),
        //    new SqlParameter("@Serial_Number", response.Serial_Number),
        //    new SqlParameter("@Status", response.Status ?? (object)DBNull.Value)
        //};

        //        try
        //        {
        //            DBHelper db = new DBHelper();
        //            int rowsAffected = await db.ExecuteNonQueryAsync(query, parameters);
        //            return rowsAffected; // 1 if successful, 0 if not inserted
        //        }
        //        catch (Exception ex)
        //        {
        //            // Optional: Log or handle the exception
        //            Console.WriteLine("Insert failed: " + ex.Message);
        //            return 0; // Return 0 to indicate failure
        //        }
        //    }

        public async Task<int> InsertSapResponseAsync(SapResponse response)
        {
            string query = @"
                        INSERT INTO SapResponses 
                        (Remarks, Plant, Serial_Number, Status, Orderno, Material, Batch, UpdatedQuantity, UpdatedTime, UpdatedDate, Created, ErrorRemarks) 
                        VALUES 
                        (@Remarks, @Plant, @Serial_Number, @Status, @Orderno, @Material, @Batch, @UpdatedQuantity, @UpdatedTime, @UpdatedDate, @Created, @ErrorRemarks);";

            var parameters = new List<SqlParameter>
                    {
                        new SqlParameter("@Remarks", response.Remarks ?? (object)DBNull.Value),
                        new SqlParameter("@Plant", response.Plant ?? (object)DBNull.Value),
                        new SqlParameter("@Serial_Number", response.Serial_Number ?? (object)DBNull.Value),
                        new SqlParameter("@Status", response.Status ?? (object)DBNull.Value),
                        new SqlParameter("@Orderno", response.Orderno ?? (object)DBNull.Value),
                        new SqlParameter("@Material", response.Material ?? (object)DBNull.Value),
                        new SqlParameter("@Batch", response.Batch ?? (object)DBNull.Value),
                        new SqlParameter("@UpdatedQuantity", response.UpdatedQuantity ?? (object)DBNull.Value),

                        // Convert UpdatedTime (e.g., 134522 -> 13:45:22) assuming format hhmmss
                        new SqlParameter("@UpdatedTime",
                            TimeSpan.TryParseExact(response.UpdatedTime.ToString("D6"), "hhmmss", null, out var parsedTime)
                                ? (object)parsedTime
                                : DBNull.Value),

                        // Convert UpdatedDate (e.g., 20250802 -> 2025-08-02)
                        new SqlParameter("@UpdatedDate",
                            DateTime.TryParseExact(response.UpdatedDate.ToString(), "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var parsedDate)
                                ? (object)parsedDate
                                : DBNull.Value),

                        new SqlParameter("@Created", response.created ?? (object)DBNull.Value),
                        new SqlParameter("@ErrorRemarks", string.IsNullOrEmpty(response.ErrosRemarks) ? "-" : response.ErrosRemarks)
                    };

            try
            {
                DBHelper db = new DBHelper();
                int rowsAffected = await db.ExecuteNonQueryAsync(query, parameters);
                return rowsAffected;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Insert failed: " + ex.Message);
                return 0;
            }
        }
    }

    public class ProcessOrderData
    {
        public string Plant { get; set; }
        public string SerialNumber { get; set; }
        public string Material { get; set; }
        public DateTime PA_Date { get; set; }
        public TimeSpan PA_Time { get; set; }
        public DateTime PostingDate { get; set; }
        public string SalesUnit { get; set; }
        public DateTime SecondScanDate { get; set; } // Nullable in case there is no second scan
        public TimeSpan SecondScanTime { get; set; } // Nullable in case there is no second scan time
        public DateTime RecordSendingDate { get; set; }
        public TimeSpan RecordSendingTime { get; set; }
        public string Username { get; set; }
        public string ProcessOrder { get; set; }
        public string OrderType { get; set; }
        public int ScannedQuantity { get; set; }
        public string UnityOfEntry { get; set; }
        public string Batch { get; set; }
        public DateTime BatchMfgDate { get; set; }
        public string SerialStatus { get; set; }
        public string UnbinnedFlag { get; set; }
        public string PI_Flag { get; set; }

        public int srno { get; set; }

        public int genyear { get; set; }

        public int genmonth { get; set; }

        public DateTime Genrdate { get; set; }
    }

}
