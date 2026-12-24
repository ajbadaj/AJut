namespace AJut.Dev
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading.Tasks;
    using AJut.Text.AJson;

    /// <summary>
    /// Reads which versions of a package nuget.org has. Read only, with no sign in, and nothing in a request but the
    /// package's name.
    /// </summary>
    public sealed class NuGetIndex : IDisposable
    {
        // nuget.org answers the question in two places, and they aren't the same question:
        //
        // * The flat container lists every version that can be restored. That is what says whether a version is published,
        //   and it's what the publish scripts go by. It includes unlisted versions.
        // * The registration index carries a listed flag for each version. Unlisting is how a bad release is pulled while
        //   projects already on it keep building, so the latest version has to come from here, or a pulled release would be
        //   handed out as the newest one. Its versions come in pages, and a package with many of them has each page at a
        //   url of its own instead of in the index.
        //
        // https://learn.microsoft.com/nuget/api/package-base-address-resource
        // https://learn.microsoft.com/nuget/api/registration-base-url-resource
        private const string kFlatContainerUrl = "https://api.nuget.org/v3-flatcontainer";
        private const string kRegistrationUrl = "https://api.nuget.org/v3/registration5-semver1";

        // Says what kind of client this is and nothing about who runs it or on what
        private const string kUserAgent = "nuget-version-lookup";
        private static readonly TimeSpan kTimeout = TimeSpan.FromSeconds(30);

        private readonly HttpClient m_client;

        public NuGetIndex (HttpMessageHandler handler = null)
        {
            m_client = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = kTimeout };
            m_client.DefaultRequestHeaders.UserAgent.ParseAdd(kUserAgent);
        }

        public void Dispose () => m_client.Dispose();

        /// <summary>Every version that can be restored, none for a package nuget.org has never had</summary>
        public async Task<IReadOnlyList<PackageVersion>> GetPublishedVersionsAsync (string packageId)
        {
            JsonDocument index = await this.ReadAsync($"{kFlatContainerUrl}/{packageId.ToLowerInvariant()}/index.json", packageId);
            return ValuesOf(index, "versions").Select(v => ParseVersion(v.StringValue)).Where(v => v != null).ToList();
        }

        /// <summary>The newest version that is neither a prerelease nor unlisted, or null when there is none</summary>
        public async Task<PackageVersion> GetLatestVersionAsync (string packageId)
        {
            PackageVersion latest = null;
            JsonDocument index = await this.ReadAsync($"{kRegistrationUrl}/{packageId.ToLowerInvariant()}/index.json", packageId);
            foreach (JsonDocument page in ValuesOf(index, "items").OfType<JsonDocument>())
            {
                JsonDocument filledPage = page.ContainsKey("items") ? page : await this.ReadAsync(page.ValueFor("@id")?.StringValue, packageId);
                foreach (JsonDocument entry in ValuesOf(filledPage, "items").OfType<JsonDocument>().Select(i => i.ValueFor("catalogEntry")).OfType<JsonDocument>())
                {
                    PackageVersion version = ParseVersion(entry.ValueFor("version")?.StringValue);
                    bool isListed = !String.Equals(entry.ValueFor("listed")?.StringValue, "false", StringComparison.OrdinalIgnoreCase);
                    if (isListed && version != null && !version.IsPrerelease && version.CompareTo(latest) > 0)
                    {
                        latest = version;
                    }
                }
            }

            return latest;
        }

        private static IEnumerable<JsonValue> ValuesOf (JsonDocument document, string key)
        {
            return document?.ValueFor(key) as JsonArray ?? Enumerable.Empty<JsonValue>();
        }

        private static PackageVersion ParseVersion (string text) => PackageVersion.TryParse(text, out PackageVersion version) ? version : null;

        /// <summary>The document at a url, or null when nuget.org has nothing there (a package it has never had)</summary>
        private async Task<JsonDocument> ReadAsync (string url, string packageId)
        {
            if (String.IsNullOrEmpty(url))
            {
                throw new AJutDevException(eExitCode.VersionNotAvailable, $"Couldn't read the versions of {packageId} from nuget.org: a page of them came without its url.");
            }

            try
            {
                using HttpResponseMessage response = await m_client.GetAsync(url);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                response.EnsureSuccessStatusCode();
                Json json = JsonHelper.ParseText(await response.Content.ReadAsStringAsync());
                if (!json.HasErrors && json.Data is JsonDocument document)
                {
                    return document;
                }
            }
            catch (Exception exc) when (exc is HttpRequestException or TaskCanceledException)
            {
                throw new AJutDevException(eExitCode.VersionNotAvailable, $"Couldn't read the versions of {packageId} from nuget.org: {exc.Message}", exc);
            }

            throw new AJutDevException(eExitCode.VersionNotAvailable, $"Couldn't read the versions of {packageId} from nuget.org: {url} didn't answer with what was expected.");
        }
    }
}
