using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml;

namespace JeffFerguson.Gepsio.Xml
{
    /// <summary>
    /// An <see cref="XmlResolver"/> that serves the standard XBRL schemas from copies embedded
    /// in the Gepsio assembly and fetches everything else normally.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Instance and taxonomy schemas import the standard XBRL schemas (xbrl-instance, xbrl-linkbase,
    /// xl, xlink, xbrldt and so on) by absolute http URL. Fetching them for every schema set costs a
    /// network round trip per file and fails when xbrl.org throttles or refuses the request. The
    /// bundled copies are byte-for-byte the files published at those URLs.
    /// </para>
    /// <para>
    /// Only the exact URLs in the table below are served locally. The scheme may be http or https
    /// and the host is compared without regard to case. The path is compared exactly. A URL with a
    /// query string or an explicit non-default port is not served locally.
    /// </para>
    /// <para>
    /// Anything else is resolved by <see cref="XmlUrlResolver"/> (files) or by a plain HTTP GET with
    /// a descriptive User-Agent (http and https). A failed fetch is recorded in
    /// <see cref="FetchFailures"/>. <see cref="System.Xml.Schema.XmlSchemaSet"/> treats an
    /// unreachable import as a warning, so the exception thrown here does not reach the caller by
    /// itself; <see cref="FetchFailures"/> lets the caller name the real cause if compilation fails.
    /// There is no retry or back-off: one request, one clear failure.
    /// </para>
    /// </remarks>
    internal class StandardSchemaResolver : XmlUrlResolver
    {
        private const string ResourcePrefix = "JeffFerguson.Gepsio.StandardSchemas.";

        // Key: lower-case host + exact absolute path. Value: embedded resource file name.
        private static readonly Dictionary<string, string> bundledSchemas = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd", "xbrl-instance-2003-12-31.xsd" },
            { "www.xbrl.org/2003/xbrl-linkbase-2003-12-31.xsd", "xbrl-linkbase-2003-12-31.xsd" },
            { "www.xbrl.org/2003/xl-2003-12-31.xsd", "xl-2003-12-31.xsd" },
            { "www.xbrl.org/2003/xlink-2003-12-31.xsd", "xlink-2003-12-31.xsd" },
            { "www.xbrl.org/2005/xbrldt-2005.xsd", "xbrldt-2005.xsd" },
            { "www.xbrl.org/2006/ref-2006-02-27.xsd", "ref-2006-02-27.xsd" },
            { "www.xbrl.org/2008/generic-label.xsd", "generic-label.xsd" },
            { "www.xbrl.org/2008/generic-link.xsd", "generic-link.xsd" },
            { "www.xbrl.org/2008/variable.xsd", "variable.xsd" },
            { "www.xbrl.org/2010/generic-message.xsd", "generic-message.xsd" },
            { "www.xbrl.org/2010/validation-message.xsd", "validation-message.xsd" },
            { "www.xbrl.org/dtr/type/numeric-2009-12-16.xsd", "numeric-2009-12-16.xsd" },
            { "www.xbrl.org/dtr/type/nonNumeric-2009-12-16.xsd", "nonNumeric-2009-12-16.xsd" },
            { "xbrl.org/dtr/type/numeric-2009-12-16.xsd", "numeric-2009-12-16.xsd" },
            { "xbrl.org/dtr/type/nonNumeric-2009-12-16.xsd", "nonNumeric-2009-12-16.xsd" },
            { "www.xbrl.org/lrr/role/negated-2009-12-16.xsd", "negated-2009-12-16.xsd" },
        };

        private static readonly Lazy<HttpClient> defaultHttpClient = new Lazy<HttpClient>(CreateHttpClient);

        private readonly HttpClient thisHttpClient;
        private readonly List<string> thisFetchFailures = new List<string>();

        /// <summary>
        /// Creates a resolver that uses a shared <see cref="HttpClient"/> for unbundled URLs.
        /// </summary>
        public StandardSchemaResolver() : this(null)
        {
        }

        /// <summary>
        /// Creates a resolver that uses the supplied <see cref="HttpClient"/> for unbundled URLs.
        /// </summary>
        /// <param name="httpClient">
        /// The client to use, or null to use a shared client with Gepsio's User-Agent.
        /// </param>
        internal StandardSchemaResolver(HttpClient httpClient)
        {
            thisHttpClient = httpClient;
        }

        /// <summary>
        /// The User-Agent sent with every fetch made by this class.
        /// </summary>
        internal static string UserAgent { get; } = $"Gepsio/{typeof(StandardSchemaResolver).Assembly.GetName().Version} (+https://github.com/JeffFerguson/gepsio)";

        /// <summary>
        /// A description of each failed fetch (URL and HTTP status or error), in the order they happened.
        /// </summary>
        internal IReadOnlyList<string> FetchFailures
        {
            get
            {
                lock (thisFetchFailures)
                {
                    return thisFetchFailures.ToArray();
                }
            }
        }

        /// <summary>
        /// Gets the embedded resource name for a bundled schema URL.
        /// </summary>
        /// <param name="uri">The absolute URL being resolved.</param>
        /// <param name="resourceName">The manifest resource name, if the URL is bundled.</param>
        /// <returns>True if the URL is served from the assembly.</returns>
        internal static bool TryGetBundledResourceName(Uri uri, out string resourceName)
        {
            resourceName = null;
            if (uri == null || uri.IsAbsoluteUri == false)
                return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return false;
            if (uri.IsDefaultPort == false || uri.Query.Length != 0)
                return false;
            if (bundledSchemas.TryGetValue(uri.Host.ToLowerInvariant() + uri.AbsolutePath, out var fileName) == false)
                return false;
            resourceName = ResourcePrefix + fileName;
            return true;
        }

        /// <summary>
        /// Opens a new stream over the bundled copy of a schema.
        /// </summary>
        /// <param name="uri">The absolute URL being resolved.</param>
        /// <returns>A stream over the embedded bytes, or null if the URL is not bundled.</returns>
        internal static Stream OpenBundled(Uri uri)
        {
            if (TryGetBundledResourceName(uri, out var resourceName) == false)
                return null;
            var stream = typeof(StandardSchemaResolver).Assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
                throw new InvalidOperationException($"The embedded schema resource '{resourceName}' for '{uri}' is missing from the Gepsio assembly.");
            return stream;
        }

        /// <summary>
        /// Opens an absolute http or https URL (a schema, linkbase or other document) through the
        /// same path used for schema imports: bundled copy if there is one, otherwise a single
        /// fetch with Gepsio's User-Agent. A failed fetch throws <see cref="HttpRequestException"/>
        /// naming the URL and status.
        /// </summary>
        /// <param name="path">A file path or URL.</param>
        /// <param name="httpClient">The client for unbundled URLs, or null for the shared client.</param>
        /// <returns>The stream, or null if <paramref name="path"/> is not an absolute http or https URL.</returns>
        internal static Stream OpenHttpUrl(string path, HttpClient httpClient = null)
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) == false)
                return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return null;
            return (Stream)new StandardSchemaResolver(httpClient).GetEntity(uri, null, typeof(Stream));
        }

        /// <summary>
        /// Asynchronous counterpart of <see cref="OpenHttpUrl"/>: the same bundled copy, User-Agent
        /// and failure message, without blocking a thread on the fetch.
        /// </summary>
        /// <param name="path">A file path or URL.</param>
        /// <param name="httpClient">The client for unbundled URLs, or null for the shared client.</param>
        /// <returns>The stream, or null if <paramref name="path"/> is not an absolute http or https URL.</returns>
        internal static async Task<Stream> OpenHttpUrlAsync(string path, HttpClient httpClient = null)
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) == false)
                return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                return null;
            var bundled = OpenBundled(uri);
            if (bundled != null)
                return bundled;
            return await new StandardSchemaResolver(httpClient).FetchAsync(uri).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public override object GetEntity(Uri absoluteUri, string role, Type ofObjectToReturn)
        {
            var bundled = OpenBundled(absoluteUri);
            if (bundled != null)
            {
                if (ofObjectToReturn == null || ofObjectToReturn == typeof(Stream) || ofObjectToReturn == typeof(object))
                    return bundled;
                bundled.Dispose();
                throw new XmlException($"Cannot return an object of type '{ofObjectToReturn}' for '{absoluteUri}'. Only Stream is supported.");
            }
            if (absoluteUri != null && absoluteUri.IsAbsoluteUri && (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
                return Fetch(absoluteUri);
            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }

        /// <inheritdoc/>
        public override Task<object> GetEntityAsync(Uri absoluteUri, string role, Type ofObjectToReturn)
        {
            if (TryGetBundledResourceName(absoluteUri, out _))
                return Task.FromResult(GetEntity(absoluteUri, role, ofObjectToReturn));
            return base.GetEntityAsync(absoluteUri, role, ofObjectToReturn);
        }

        private Stream Fetch(Uri uri)
        {
            string failure;
            System.Net.HttpStatusCode? statusCode = null;
            Exception cause = null;
            try
            {
                var client = thisHttpClient ?? defaultHttpClient.Value;
                using (var request = CreateRequest(uri))
                using (var response = client.Send(request))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        var buffer = new MemoryStream();
                        response.Content.ReadAsStream().CopyTo(buffer);
                        buffer.Position = 0;
                        return buffer;
                    }
                    statusCode = response.StatusCode;
                    failure = DescribeStatus(uri, response);
                }
            }
            catch (Exception ex)
            {
                cause = ex;
                failure = DescribeException(uri, ex);
            }
            throw RecordFailure(failure, cause, statusCode);
        }

        private async Task<Stream> FetchAsync(Uri uri)
        {
            string failure;
            System.Net.HttpStatusCode? statusCode = null;
            Exception cause = null;
            try
            {
                var client = thisHttpClient ?? defaultHttpClient.Value;
                using (var request = CreateRequest(uri))
                using (var response = await client.SendAsync(request).ConfigureAwait(false))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        var buffer = new MemoryStream();
                        await response.Content.CopyToAsync(buffer).ConfigureAwait(false);
                        buffer.Position = 0;
                        return buffer;
                    }
                    statusCode = response.StatusCode;
                    failure = DescribeStatus(uri, response);
                }
            }
            catch (Exception ex)
            {
                cause = ex;
                failure = DescribeException(uri, ex);
            }
            throw RecordFailure(failure, cause, statusCode);
        }

        private static HttpRequestMessage CreateRequest(Uri uri)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            return request;
        }

        private static string DescribeStatus(Uri uri, HttpResponseMessage response)
        {
            var retryAfter = response.Headers.RetryAfter?.ToString();
            var detail = string.IsNullOrEmpty(retryAfter) ? string.Empty : $" (Retry-After: {retryAfter})";
            return $"Fetching schema '{uri}' failed: HTTP {(int)response.StatusCode} {response.ReasonPhrase}{detail}.";
        }

        private static string DescribeException(Uri uri, Exception ex)
        {
            return $"Fetching schema '{uri}' failed: {ex.GetType().Name}: {ex.Message}";
        }

        private HttpRequestException RecordFailure(string failure, Exception cause, System.Net.HttpStatusCode? statusCode)
        {
            lock (thisFetchFailures)
            {
                thisFetchFailures.Add(failure);
            }
            return new HttpRequestException(failure, cause, statusCode);
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                UseDefaultCredentials = true,
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            };
            return new HttpClient(handler);
        }
    }
}
