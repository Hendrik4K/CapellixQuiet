using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CapellixQuiet
{
    class Release
    {
        public Version Version;
        public string Tag, SetupUrl;
        public string Repo = Paths.Repo;   // this app, or IcueAuraBridge when both share the tray menu
        public bool IsAura { get { return Repo != Paths.Repo; } }
        public string Shown { get { return IsAura ? Tag.TrimStart('v', 'V') : Paths.Format(Version); } }
    }

    // Update check against GitHub releases and "Report a problem". Only runs on a click.
    static class Online
    {
        const string Agent = "CapellixQuiet-Updater";

        // null = no release published yet.
        public static Release Latest() { return Latest(Paths.Repo); }

        public static Release Latest(string repo)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + repo + "/releases/latest");
            req.UserAgent = Agent;
            req.Accept = "application/vnd.github+json";
            req.Timeout = 15000;
            string json;
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    json = r.ReadToEnd();
            }
            catch (WebException e)
            {
                var hr = e.Response as HttpWebResponse;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"(?<v>[^\"]+)\"");
            var url = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"(?<u>[^\"]*-Setup\\.exe)\"");
            if (!tag.Success) return null;
            return new Release
            {
                Repo = repo,
                Tag = tag.Groups["v"].Value,
                Version = Paths.Parse(tag.Groups["v"].Value),
                SetupUrl = url.Success ? url.Groups["u"].Value : null
            };
        }

        public static string Download(Release r)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            if (r.SetupUrl == null || !r.SetupUrl.StartsWith("https://github.com/" + r.Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("No setup file in the release.");
            string dir = Path.Combine(Path.GetTempPath(), "CapellixQuiet-update");
            Directory.CreateDirectory(dir);
            string target = Path.Combine(dir, (r.IsAura ? Hub.AuraName : "CapellixQuiet") + "-Setup-" + r.Shown + ".exe");
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = Agent;
                wc.DownloadFile(r.SetupUrl, target);
            }
            Log.Write("Downloaded update " + (r.IsAura ? Hub.AuraName + " " : "") + r.Shown + " to " + target);
            return target;
        }

        public static void ReportProblem(string context)
        {
            var s = Icue.Read();
            var sb = new StringBuilder();
            sb.AppendLine("**What happened?**");
            sb.AppendLine();
            sb.AppendLine(context ?? "");
            sb.AppendLine();
            sb.AppendLine("**System**");
            sb.AppendLine("- CapellixQuiet " + Paths.VersionText);
            sb.AppendLine("- " + Environment.OSVersion.VersionString);
            sb.AppendLine("- iCUE " + (s.Installed ? s.Version : "not installed") + (s.Running ? " (running)" : ""));
            sb.AppendLine("- pump types: " + (s.PumpTypes.Count > 0 ? string.Join(", ", s.PumpTypes) : "none"));
            sb.AppendLine("- Quiet value: " + s.Percent + " % (factory " + s.Factory + " %), pump uses Quiet: " + (s.PumpUsesQuiet.HasValue ? s.PumpUsesQuiet.Value.ToString() : "unknown"));
            sb.AppendLine();
            sb.AppendLine("<details><summary>capellixquiet.log (last lines)</summary>");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(Log.Tail(30));
            sb.AppendLine("```");
            sb.AppendLine("</details>");
            string body = Log.Clean(sb.ToString());
            string url = "https://github.com/" + Paths.Repo + "/issues/new?title=" + Uri.EscapeDataString("Problem: ") + "&body=" + Uri.EscapeDataString(body);
            while (url.Length > 7500 && body.Length > 500)
            {
                body = body.Substring(0, body.Length - 400);
                url = "https://github.com/" + Paths.Repo + "/issues/new?title=" + Uri.EscapeDataString("Problem: ") + "&body=" + Uri.EscapeDataString(body + "\n…");
            }
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
    }
}
