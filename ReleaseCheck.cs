using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Web.Script.Serialization;

internal static class ReleaseCheck
{
    internal const string ReleasesUrl = "https://github.com/suderek22/QuickBarcode/releases";
    private const string ApiUrl = "https://api.github.com/repos/suderek22/QuickBarcode/releases/latest";

    public sealed class Release
    {
        public string tag_name { get; set; }
    }

    internal static void Check(out string result, out bool offerReleases)
    {
        Version installed = Assembly.GetExecutingAssembly().GetName().Version;
        string installedText = installed.ToString(3);
        offerReleases = true;
        try
        {
            // Targets built with the Framework compiler otherwise default to SSL 3 and TLS 1.0.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Release release = ReadLatest(installedText);
            Version latest;
            if (release != null && Version.TryParse((release.tag_name ?? "").TrimStart('v', 'V'), out latest))
            {
                if (latest.Build < 0) latest = new Version(latest.Major, latest.Minor, 0, 0);
                else if (latest.Revision < 0) latest = new Version(latest.Major, latest.Minor, latest.Build, 0);
                offerReleases = latest > installed;
                result = offerReleases
                    ? "QuickBarcode " + release.tag_name + " is available. You have " + installedText + "."
                    : "QuickBarcode " + installedText + " is up to date (latest stable release: " + release.tag_name + ").";
                return;
            }
            result = "The latest release has an unrecognized version tag.";
        }
        catch (WebException ex)
        {
            using (var response = ex.Response as HttpWebResponse)
            {
                if (response == null)
                    result = "Could not connect to GitHub (" + ex.Status + ").";
                else if (response.StatusCode == HttpStatusCode.NotFound)
                    result = "GitHub has no stable release available to this request.";
                else if ((int)response.StatusCode == 429 || response.Headers["X-RateLimit-Remaining"] == "0")
                    result = "GitHub's API rate limit was reached. Try again later.";
                else
                    result = "GitHub returned HTTP " + (int)response.StatusCode + " (" + response.StatusDescription + ").";
            }
        }
        catch (IOException) { result = "QuickBarcode could not read the GitHub response."; }
        catch (ArgumentException) { result = "QuickBarcode received an invalid update response or token."; }
        catch (InvalidOperationException) { result = "QuickBarcode received an invalid update response."; }
    }

    private static Release ReadLatest(string installedText)
    {
        try
        {
            return RequestLatest(installedText, null);
        }
        catch (WebException ex)
        {
            var response = ex.Response as HttpWebResponse;
            string token = Environment.GetEnvironmentVariable("QUICKBARCODE_GITHUB_TOKEN");
            if (response == null || response.StatusCode != HttpStatusCode.NotFound ||
                String.IsNullOrWhiteSpace(token)) throw;

            response.Dispose();
            return RequestLatest(installedText, token.Trim());
        }
    }

    private static Release RequestLatest(string installedText, string token)
    {
        var request = (HttpWebRequest)WebRequest.Create(ApiUrl);
        request.UserAgent = "QuickBarcode/" + installedText;
        request.Accept = "application/vnd.github+json";
        request.AllowAutoRedirect = false;
        request.Timeout = 8000;
        request.ReadWriteTimeout = 8000;
        if (token != null) request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;

        using (var response = request.GetResponse())
        using (var reader = new StreamReader(response.GetResponseStream()))
            return new JavaScriptSerializer().Deserialize<Release>(reader.ReadToEnd());
    }
}
