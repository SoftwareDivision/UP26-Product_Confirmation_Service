using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsFormsApp4
{
    public sealed class ExternalApiServiceProductionOrder
    {
        private readonly HttpClient _httpClient;

        public ExternalApiServiceProductionOrder(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        private static AuthenticationHeaderValue BuildBasicAuth(string username, string password)
        {
            var raw = $"{username}:{password}";
            var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
            return new AuthenticationHeaderValue("Basic", b64);
        }

        public async Task<ProductionOrdersEnvelope> GetProductionOrdersAsync(
            string plant,
            DateTime startDate,
            string orderType,
            string username,
            string password,
            CancellationToken ct = default)
        {
            var startDateYmd = startDate.ToString("yyyyMMdd");

            var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://aarkaygetporder.haldiram.com");

            request.Headers.Authorization = BuildBasicAuth(username, password);

            var payload = $@"{{
                ""Request"": [
                    {{
                        ""Plant"": ""{plant}"",
                        ""Start_date"": ""{startDateYmd}"",
                        ""Order_type"": ""{orderType}""
                    }}
                ]
            }}";

            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct);

                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync();

                    // You can log errorBody here
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync();

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                var envelope = JsonSerializer.Deserialize<ProductionOrdersEnvelope>(json, options);
                return envelope;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // timeout
                return null;
            }
            catch (HttpRequestException)
            {
                // network / DNS / TLS errors
                return null;
            }
            catch (JsonException)
            {
                // invalid JSON
                return null;
            }
        }

        // ======================= MODELS =======================

        public sealed class ProductionOrdersEnvelope
        {
            [JsonPropertyName("Response")]
            public List<ProductionOrderDtoNew> Response { get; set; }
                = new List<ProductionOrderDtoNew>();
        }

        public sealed class ProductionOrderDtoNew
        {
            [JsonPropertyName("Plant")]
            public string Plant { get; set; } = "";

            [JsonPropertyName("Production_Order")]
            public string ProductionOrder { get; set; } = "";

            [JsonPropertyName("Material")]
            public string Material { get; set; } = "";

            [JsonPropertyName("Order_Type")]
            public string OrderType { get; set; } = "";

            [JsonPropertyName("Creation_Date")]
            public int CreationDateYmd { get; set; }

            [JsonPropertyName("Creation_Time")]
            [JsonConverter(typeof(NullableIntFromStringOrNumberConverter))]
            public int? CreationTimeHms { get; set; }

            [JsonPropertyName("Changed_Date")]
            [JsonConverter(typeof(NullableIntFromStringOrNumberConverter))]
            public int? ChangedDateYmd { get; set; }

            [JsonPropertyName("Changed_Time")]
            [JsonConverter(typeof(NullableIntFromStringOrNumberConverter))]
            public int? ChangedTimeHms { get; set; }

            [JsonPropertyName("Total_Quantity")]
            public string TotalQuantityRaw { get; set; } = "";

            [JsonPropertyName("Production_UOM")]
            public string ProductionUom { get; set; } = "";

            [JsonPropertyName("Order_Start_Date")]
            public int OrderStartDateYmd { get; set; }

            [JsonPropertyName("Material_MRP")]
            public string MaterialMrpRaw { get; set; } = "";

            [JsonPropertyName("Material_Group_Desc")]
            public string MaterialGroupDesc { get; set; } = "";

            [JsonPropertyName("Sales_Order")]
            public string SalesOrder { get; set; } = "";

            [JsonPropertyName("Item_No")]
            public string ItemNo { get; set; } = "";
        }

        // ======================= JSON CONVERTER =======================

        public sealed class NullableIntFromStringOrNumberConverter : JsonConverter<int?>
        {
            public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number)
                {
                    if (reader.TryGetInt32(out var i)) return i;
                    if (reader.TryGetInt64(out var l)) return (int)l;
                    return null;
                }

                if (reader.TokenType == JsonTokenType.String)
                {
                    var s = reader.GetString();
                    if (string.IsNullOrWhiteSpace(s)) return null;
                    if (int.TryParse(s.Trim(), out var i)) return i;
                    return null;
                }

                var _ = JsonDocument.ParseValue(ref reader);
                return null;
            }

            public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
            {
                if (value.HasValue)
                    writer.WriteNumberValue(value.Value);
                else
                    writer.WriteNullValue();
            }
        }
    }
}
