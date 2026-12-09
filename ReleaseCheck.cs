using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("QuickBarcode")]
[assembly: AssemblyProduct("QuickBarcode")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]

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
            var request = (HttpWebRequest)WebRequest.Create(ApiUrl);
            request.UserAgent = "QuickBarcode/" + installedText;
            request.Accept = "application/vnd.github+json";
            request.AllowAutoRedirect = false;
            request.Timeout = 8000;
            request.ReadWriteTimeout = 8000;
            string token = Environment.GetEnvironmentVariable("QUICKBARCODE_GITHUB_TOKEN");
            if (!String.IsNullOrWhiteSpace(token))
                request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token.Trim();

            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                var release = new JavaScriptSerializer().Deserialize<Release>(reader.ReadToEnd());
                Version latest;
                if (release != null && Version.TryParse((release.tag_name ?? "").TrimStart('v', 'V'), out latest))
                {
                    if (latest.Build < 0) latest = new Version(latest.Major, latest.Minor, 0, 0);
                    else if (latest.Revision < 0) latest = new Version(latest.Major, latest.Minor, latest.Build, 0);
                    offerReleases = latest > installed;
                    result = offerReleases
                        ? "QuickBarcode " + release.tag_name + " is available. You have " + installedText + "."
                        : "QuickBarcode " + installedText + " is up to date.";
                    return;
                }
                result = "The latest release has an unrecognized version tag.";
            }
        }
        catch (WebException ex)
        {
            using (var response = ex.Response as HttpWebResponse)
            {
                if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                {
                    result = "GitHub could not find a release. Sign in to view releases for this private repository.";
                    return;
                }
            }
            result = "QuickBarcode could not check GitHub for updates.";
        }
        catch (IOException) { result = "QuickBarcode could not read the GitHub response."; }
        catch (ArgumentException) { result = "QuickBarcode received an invalid update response or token."; }
        catch (InvalidOperationException) { result = "QuickBarcode received an invalid update response."; }
    }
}
