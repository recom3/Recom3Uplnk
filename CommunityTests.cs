using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using System.Linq;
using Recom3Uplnk;

internal class CommunityTests : HttpMessageHandler
{
    private int metadata, uploads;

    static void Check(bool ok)
    {
        if (!ok) throw new Exception("Community regression check failed");
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
    {
        string body = await req.Content.ReadAsStringAsync().ConfigureAwait(false);
        Check(req.RequestUri.Host == "www.recom3.com" && req.Method == HttpMethod.Post);
        string result = "{}";
        if (req.RequestUri.AbsolutePath == "/api/login")
        {
            Check(req.Headers.Authorization == null);
            Check(body == "email=test%2B1%40example.org&password=a%26b%2Bc");
            result = "{\"access_token\":\"synthetic\"}";
        }
        else
        {
            Check(req.Headers.Authorization.ToString() == "Bearer synthetic");
            if (req.RequestUri.AbsolutePath == "/api/metripsupdate")
            {
                metadata++;
                Check(body.Contains("DAY01.gpx"));
                result = "{\"id_trip\":\"7\"}";
            }
            else
            {
                Check(req.RequestUri.AbsolutePath == "/api/metripsupdatebin");
                Check(body.Contains("7_DAY01.gpx") && body.Contains("<trkpt") && body.Contains("1234"));
                if (++uploads == 1) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(result) };
    }

    [STAThread]
    public static void Main()
    {
        using (var form = new Form1()) Check(form.Text.Contains("Community"));
        SynchronizationContext.SetSynchronizationContext(null);
        string revision;
        Check(FileManager.Identify(new byte[] {2,254,255,0,0,0,42,0,0,4,210}, out revision) == "1234" && revision == "42");
        var data = new byte[14 + 32*12];
        data[0] = 13;
        for (int i=0; i<12; i++)
        {
            int p = 14 + i*32;
            var time = BitConverter.GetBytes(1700000000 + i);
            Array.Reverse(time);
            time.CopyTo(data, p);
            data[p+7] = 40;
            data[p+11] = 3;
        }
        var dir = Path.Combine(Path.GetTempPath(), "community-" + Guid.NewGuid().ToString("N"));
        var handler = new CommunityTests();
        try
        {
            Check(FileManager.ConvertTrip(dir,"1234","DAY01.RIB",data,null) == 1);
            var xml = XDocument.Load(Directory.GetFiles(dir,"*.gpx",SearchOption.AllDirectories).Single());
            Check(xml.Descendants().Count(e => e.Name.LocalName == "trkpt") == 12);
            Check(xml.Descendants().First(e => e.Name.LocalName == "time").Value == "2023-11-14T22:13:20Z");
            using (var api = new CommManager(handler))
            {
                api.Login("test+1@example.org","a&b+c").GetAwaiter().GetResult();
                try { FileManager.ConvertTrip(dir,"1234","DAY01.RIB",data,api); throw new Exception("Expected failure"); }
                catch (HttpRequestException) { }
                for (int i=0; i<2; i++) Check(FileManager.ConvertTrip(dir,"1234","DAY01.RIB",data,api) == 1);
                Check(handler.metadata == 1 && handler.uploads == 2);
                api.Logout();
                Check(api.Account == null);
            }
            Console.WriteLine("PASS: form, unit, GPX, login, upload retry, duplicate suppression, logout");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
