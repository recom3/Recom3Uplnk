using MediaDevices;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Recom3Uplnk
{
    internal static class FileManager
    {
        internal static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Recom3", "Community");
        private const string Base = @"\Internal storage\ReconApps\";

        internal static string Digest(byte[] bytes)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
        }

        private static uint ReadNumber(byte[] bytes, int start)
        {
            return ((uint)bytes[start] << 24) | ((uint)bytes[start+1] << 16)
                | ((uint)bytes[start+2] << 8) | bytes[start+3];
        }

        internal static string Identify(byte[] id, out string revision)
        {
            revision = "unknown";
            if (id.Length < 4) throw new InvalidDataException();
            if (id.Length == 11 && id[0] == 2 && id[1] == 254 && id[2] == 255)
            {
                uint svn = ReadNumber(id, 3);
                if (svn > 0 && svn < uint.MaxValue) revision = svn.ToString(CultureInfo.InvariantCulture);
            }
            uint serial = ReadNumber(id, id.Length - 4);
            if (serial == 0 || serial == uint.MaxValue) throw new InvalidDataException();
            return serial.ToString(CultureInfo.InvariantCulture);
        }

        private static byte[] Read(MediaDevice device, MediaFileInfo file, ulong limit)
        {
            if (file.Length == 0 || file.Length > limit) throw new InvalidDataException();
            using (var buffer = new MemoryStream())
            {
                device.DownloadFile(file.FullName, buffer);
                if ((ulong)buffer.Length != file.Length) throw new InvalidDataException();
                return buffer.ToArray();
            }
        }

        internal static int ConvertTrip(string folder, string unit, string name, byte[] bytes, CommManager api)
        {
            if (!Regex.IsMatch(name, @"\ADAY[0-9]{1,10}\.RIB\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidDataException();
            string dir = Path.Combine(folder, Digest(bytes));
            Directory.CreateDirectory(dir);
            string rib = Path.Combine(dir, name);
            File.WriteAllBytes(rib, bytes);
            var totals = new FlightConverter.TrackInfo();
            List<Track> tracks;
            try { tracks = FlightConverter.parseFile(rib, ref totals); }
            catch (InvalidDataException) { return 0; }
            if (tracks == null) return 0;
            int count = 0;
            foreach (var track in tracks.Where(t => t.points.Count >= 10))
            {
                var point = track.points[0];
                var start = new DateTime(track.year, track.month, track.day, point.hour, point.min, point.sec);
                string file = Path.GetFileNameWithoutExtension(name) + (count == 0 ? "" : "_" + track.num.ToString("D3")) + ".gpx";
                string path = Path.Combine(dir, file);
                XMLOutput.writeFile(path, new List<Track> { track });
                track.trackInfo.name = "Trip " + start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                track.trackInfo.fileName = file;
                if (api != null) api.Upload(unit, path, track.trackInfo).GetAwaiter().GetResult();
                count++;
            }
            return count;
        }

        internal static string Run(bool maps, CommManager api, IProgress<string> progress)
        {
            var devices = MediaDevice.GetDevices().ToList();
            try
            {
                var supported = devices.Where(d => Regex.IsMatch(d.Description ?? "",
                    @"\b(Jet|Snow\s*2)\b", RegexOptions.IgnoreCase)).ToList();
                if (supported.Count != 1) return "Connect one Jet or Snow2 in MTP mode and retry.";
                var device = supported[0];
                device.Connect(MediaDeviceAccess.GenericRead, MediaDeviceShare.Default);
                var id = device.GetDirectoryInfo(Base.TrimEnd('\\')).EnumerateFiles("ID.RIB", SearchOption.TopDirectoryOnly).Single();
                string revision;
                string unit = Identify(Read(device, id, 65536), out revision);
                string folder = Path.Combine(Root, unit);
                string label = device.Description + "   ·   ReconOS revision " + revision;
                progress.Report(label);
                if (maps)
                {
                    string backup = Path.Combine(folder, "Maps", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
                    var files = device.GetDirectoryInfo(Base + "MapData").EnumerateFiles("*", SearchOption.TopDirectoryOnly);
                    int saved = 0;
                    foreach (var file in files)
                    {
                        if (!new[] { "db_info.xml", "mdmaps.zip", "resortinfo.db" }.Contains(file.Name, StringComparer.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(backup);
                        string path = Path.Combine(backup, file.Name);
                        using (var output = File.Create(path + ".part"))
                        {
                            device.DownloadFile(file.FullName, output);
                            if ((ulong)output.Length != file.Length) throw new InvalidDataException();
                        }
                        File.Move(path + ".part", path);
                        saved++;
                    }
                    return label + "\nMap files backed up: " + saved;
                }

                int tracks = 0, skipped = 0;
                var trips = device.GetDirectoryInfo(Base + "TripData").EnumerateFiles("DAY*.RIB", SearchOption.TopDirectoryOnly).ToList();
                for (int i = 0; i < trips.Count; i++)
                {
                    progress.Report(label + "\nReading activity " + (i+1) + " of " + trips.Count);
                    var trip = trips[i];
                    if (trip.Length == 0 || trip.Length > 64 * 1024 * 1024) { skipped++; continue; }
                    try
                    {
                        var data = Read(device, trip, 64 * 1024 * 1024);
                        int count = ConvertTrip(folder, unit, trip.Name, data, api);
                        tracks += count;
                        if (count == 0) skipped++;
                    }
                    catch (InvalidDataException) when (api == null) { skipped++; }
                }
                return label + "\n" + (api == null ? "Exported" : "Synced") + " tracks: " + tracks + "   ·   Skipped files: " + skipped;
            }
            finally
            {
                foreach (var device in devices) device.Dispose();
            }
        }
    }
}
