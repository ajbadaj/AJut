namespace AJut.Dev.UnitTests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Stands in for nuget.org: answers from what a test put in it, in the shape nuget.org answers in, and says a package it
    /// wasn't given has never existed
    /// </summary>
    public sealed class FakeNuGet : HttpMessageHandler
    {
        private readonly Dictionary<string, string> m_answers = new Dictionary<string, string>();

        /// <summary>When set, every request is answered with this and nothing else</summary>
        public HttpStatusCode? Failure { get; set; }

        /// <param name="versions">The versions in order, with a - before one that has been unlisted</param>
        public FakeNuGet Add (string packageId, params string[] versions)
        {
            m_answers[FlatContainerUrl(packageId)] = $$"""{ "versions": [{{String.Join(", ", versions.Select(v => $"\"{v.TrimStart('-')}\""))}}] }""";
            m_answers[RegistrationUrl(packageId)] = $$"""{ "count": 1, "items": [{ "@id": "page", "items": {{BuildEntries(versions)}} }] }""";
            return this;
        }

        /// <summary>Adds a package with so many versions that nuget.org gives its pages urls of their own</summary>
        public FakeNuGet AddInPages (string packageId, params string[][] pages)
        {
            string[] urls = pages.Select((_, index) => $"https://api.nuget.org/page/{packageId}/{index}.json").ToArray();
            for (int index = 0; index < pages.Length; ++index)
            {
                m_answers[urls[index]] = $$"""{ "items": {{BuildEntries(pages[index])}} }""";
            }

            m_answers[RegistrationUrl(packageId)] = $$"""{ "items": [{{String.Join(", ", urls.Select(u => $$"""{ "@id": "{{u}}" }"""))}}] }""";
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync (HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (this.Failure != null)
            {
                return Task.FromResult(new HttpResponseMessage(this.Failure.Value));
            }

            return Task.FromResult(m_answers.TryGetValue(request.RequestUri.ToString(), out string answer)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static string BuildEntries (string[] versions)
        {
            return $"[{String.Join(", ", versions.Select(v => $$"""{ "catalogEntry": { "version": "{{v.TrimStart('-')}}", "listed": {{(v.StartsWith('-') ? "false" : "true")}} } }"""))}]";
        }

        private static string FlatContainerUrl (string packageId) => $"https://api.nuget.org/v3-flatcontainer/{packageId.ToLowerInvariant()}/index.json";

        private static string RegistrationUrl (string packageId) => $"https://api.nuget.org/v3/registration5-semver1/{packageId.ToLowerInvariant()}/index.json";
    }
}
