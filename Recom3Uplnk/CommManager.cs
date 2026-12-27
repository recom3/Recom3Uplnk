using Newtonsoft.Json;
using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Recom3Uplnk
{
    internal sealed class CommManager : IDisposable
    {
        private readonly HttpClient client;
        internal string Account { get; private set; }

        internal CommManager(HttpMessageHandler handler = null)
        {
            client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = new Uri("https://www.recom3.com/api/"),
                Timeout = TimeSpan.FromSeconds(90)
            };
        }

        private sealed class Reply
        {
            public string access_token { get; set; }
            public long id_trip { get; set; }
        }

        private async Task<Reply> Post(string path, HttpContent data)
        {
            using (data)
            using (var response = await client.PostAsync(path, data).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                return JsonConvert.DeserializeObject<Reply>(await response.Content.ReadAsStringAsync().ConfigureAwait(false))
                    ?? throw new InvalidDataException("Missing response.");
            }
        }

        internal async Task Login(string email, string password)
        {
            Logout();
            var reply = await Post("login", new FormUrlEncodedContent(new[]
            {
                new System.Collections.Generic.KeyValuePair<string,string>("email", email.Trim()),
                new System.Collections.Generic.KeyValuePair<string,string>("password", password)
            })).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(reply.access_token)) throw new InvalidDataException("Login failed.");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", reply.access_token);
            Account = email.Trim().ToLowerInvariant();
        }

        internal void Logout()
        {
            client.DefaultRequestHeaders.Authorization = null;
            Account = null;
        }

        internal async Task Upload(string unit, string path, FlightConverter.TrackInfo info)
        {
            if (Account == null) throw new InvalidOperationException();
            string receipt = path + "." + FileManager.Digest(Encoding.UTF8.GetBytes(Account));
            if (File.Exists(receipt + ".sent")) return;
            string pending = receipt + ".pending";
            long id;
            if (File.Exists(pending))
                id = long.Parse(File.ReadAllText(pending), CultureInfo.InvariantCulture);
            else
            {
                var reply = await Post("metripsupdate", new StringContent(
                    JsonConvert.SerializeObject(info), Encoding.UTF8, "application/json")).ConfigureAwait(false);
                id = reply.id_trip;
                if (id <= 0) throw new InvalidDataException("Missing trip ID.");
                File.WriteAllText(pending, id.ToString(CultureInfo.InvariantCulture));
            }
            string name = id.ToString(CultureInfo.InvariantCulture) + "_" + Path.GetFileName(path);
            using (var data = new MultipartFormDataContent())
            {
                data.Add(new StringContent(unit), "unit");
                data.Add(new StringContent(name), "name");
                var file = new StreamContent(File.OpenRead(path));
                file.Headers.ContentType = new MediaTypeHeaderValue("application/gpx+xml");
                data.Add(file, "file", name);
                using (var response = await client.PostAsync("metripsupdatebin", data).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentType?.MediaType == "text/html")
                        throw new InvalidDataException("Unexpected upload response.");
                }
            }
            File.Move(pending, receipt + ".sent");
        }

        public void Dispose() { client.Dispose(); }
    }
}
