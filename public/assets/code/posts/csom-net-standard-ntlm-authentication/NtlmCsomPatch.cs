using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using HarmonyLib;
using Microsoft.SharePoint.Client;

public static class NtlmCsomPatch
{
    private static int _applied;

    private static readonly Type _factoryType =
        typeof(WebRequestExecutor).Assembly
            .GetType("Microsoft.SharePoint.Client.DefaultWebRequestExecutorFactory")
        ?? throw new InvalidOperationException(
            "Cannot find DefaultWebRequestExecutorFactory.");

    /// <summary>
    /// Registers the Harmony postfix on DefaultWebRequestExecutorFactory.CreateWebRequestExecutor.
    /// Call once at startup before creating any ClientContext.
    /// </summary>
    public static void Apply()
    {
        if (Interlocked.Exchange(ref _applied, 1) == 1) return;

        var harmony = new Harmony("com.csom.ntlm.patch");

        var createMethod = _factoryType.GetMethod(
            "CreateWebRequestExecutor",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                "Cannot find DefaultWebRequestExecutorFactory.CreateWebRequestExecutor.");

        harmony.Patch(
            createMethod,
            postfix: new HarmonyMethod(typeof(NtlmCsomPatch), nameof(CreateExecutorPostfix)));
    }

    private static void CreateExecutorPostfix(
        ref WebRequestExecutor __result,
        ClientRuntimeContext context,
        string requestUrl)
    {
        if (context.Credentials is not NetworkCredential networkCred) return;
        __result = new NtlmWebRequestExecutor(requestUrl, networkCred, __result);
    }
}

public sealed class NtlmWebRequestExecutor : WebRequestExecutor
{
    // HttpClient pool: one instance per (credential, authority) pair
    private static readonly Dictionary<string, HttpClient> _clients = new();
    private static readonly object _clientLock = new();

    // Form digest cache: one entry per (credential, site URL) pair
    private sealed record DigestEntry(string Value, DateTime Expiry);
    private static readonly Dictionary<string, DigestEntry> _digestCache = new();
    private static readonly object _digestLock = new();

    // Reflection handles for the original SPWebRequestExecutor header sink
    private static readonly Type _spExecutorType =
        typeof(WebRequestExecutor).Assembly
            .GetType("Microsoft.SharePoint.Client.SPWebRequestExecutor")!;

    private static readonly FieldInfo _webRequestField =
        _spExecutorType.GetField("m_webRequest",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly Uri _requestUri;
    private readonly NetworkCredential _credential;
    private readonly WebRequestExecutor? _headerSinkExecutor;

    private MemoryStream? _requestStream;
    private string _contentType = "text/xml";
    private string _method = "POST";
    private bool _keepAlive = true;
    private HttpResponseMessage? _response;
    private Stream? _responseStream;

    public NtlmWebRequestExecutor(
        string requestUrl,
        NetworkCredential credential,
        WebRequestExecutor? headerSinkExecutor = null)
    {
        _requestUri = new Uri(requestUrl);
        _credential = credential;
        _headerSinkExecutor = headerSinkExecutor;
        _requestStream = new MemoryStream();
    }

    // Expose the original HttpWebRequest as a header sink so CSOM can write to it
    public override HttpWebRequest? WebRequest =>
        _headerSinkExecutor is not null
            ? _webRequestField.GetValue(_headerSinkExecutor) as HttpWebRequest
            : null;

    public override string RequestMethod
    {
        get => _method;
        set => _method = value;
    }

    public override string RequestContentType
    {
        get => _contentType;
        set => _contentType = value;
    }

    public override bool RequestKeepAlive
    {
        get => _keepAlive;
        set => _keepAlive = value;
    }

    public override WebHeaderCollection RequestHeaders =>
        WebRequest?.Headers ?? new WebHeaderCollection();

    public override Stream GetRequestStream()
    {
        _requestStream ??= new MemoryStream();
        return _requestStream;
    }

    public override void Execute()
    {
        var client = GetOrCreateClient(_credential, _requestUri);
        var body = _requestStream?.ToArray() ?? Array.Empty<byte>();

        using var request = new HttpRequestMessage(new HttpMethod(_method), _requestUri);
        request.Content = new ByteArrayContent(body);
        if (!string.IsNullOrEmpty(_contentType))
        {
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(_contentType);
        }

        // Copy headers CSOM wrote to the sink HttpWebRequest
        var sink = WebRequest;
        if (sink is not null)
        {
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Content-Type", "Content-Length", "Transfer-Encoding",
                "Host", "Connection", "Authorization",
                "X-FORMS_BASED_AUTH_ACCEPTED", "X-FORMS_BASED_AUTH_RETURN_URL",
            };

            foreach (string key in sink.Headers.AllKeys ?? Array.Empty<string>())
            {
                if (skip.Contains(key)) continue;
                try { request.Headers.TryAddWithoutValidation(key, sink.Headers[key]); }
                catch { /* ignore restricted or malformed headers */ }
            }
        }

        // Attach X-RequestDigest (required on all on-premises ProcessQuery POSTs)
        if (!request.Headers.Contains("X-RequestDigest"))
        {
            var digest = GetOrFetchDigest(client, _requestUri, _credential);
            if (!string.IsNullOrEmpty(digest))
            {
                request.Headers.TryAddWithoutValidation("X-RequestDigest", digest);
            }
        }

        if (!request.Headers.Contains("User-Agent"))
        {
            request.Headers.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (compatible; MSIE 9.0; Windows NT 6.1; Trident/5.0)");
        }

        _response = client.Send(request, HttpCompletionOption.ResponseHeadersRead);

        if (_response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new WebException(
                "The remote server returned an error: (401) Unauthorized.",
                null,
                WebExceptionStatus.ProtocolError,
                null!);
        }

        var bytes = _response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
        _responseStream = new MemoryStream(bytes);
    }

    public override Stream GetResponseStream() =>
        _responseStream ?? throw new InvalidOperationException("Call Execute() first.");

    public override HttpStatusCode StatusCode =>
        _response?.StatusCode ?? throw new InvalidOperationException("Call Execute() first.");

    public override string ResponseContentType =>
        _response?.Content.Headers.ContentType?.ToString() ?? string.Empty;

    public override WebHeaderCollection ResponseHeaders
    {
        get
        {
            var headers = new WebHeaderCollection();
            if (_response is null) return headers;

            foreach (var kv in _response.Headers)
                foreach (var value in kv.Value)
                    try { headers.Add(kv.Key, value); } catch { }

            foreach (var kv in _response.Content.Headers)
                foreach (var value in kv.Value)
                    try { headers.Add(kv.Key, value); } catch { }

            return headers;
        }
    }

    public override void Dispose()
    {
        _requestStream?.Dispose();
        _responseStream?.Dispose();
        _response?.Dispose();
        _headerSinkExecutor?.Dispose();
    }

    private static string? GetOrFetchDigest(
        HttpClient client,
        Uri requestUri,
        NetworkCredential credential)
    {
        var siteUrl = ExtractSiteUrl(requestUri);
        var cacheKey = $"{credential.Domain}\\{credential.UserName}|{siteUrl}";

        lock (_digestLock)
        {
            if (_digestCache.TryGetValue(cacheKey, out var cached) &&
                cached.Expiry > DateTime.UtcNow.AddSeconds(30))
            {
                return cached.Value;
            }
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{siteUrl}/_api/contextinfo");
            req.Content = new StringContent(string.Empty);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var resp = client.Send(req, HttpCompletionOption.ResponseContentRead);
            if (!resp.IsSuccessStatusCode) return null;

            var json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(json);

            string? value = null;
            int timeout = 1800; // default 30-minute farm lifetime

            // OData v3 response shape
            if (doc.RootElement.TryGetProperty("d", out var d) &&
                d.TryGetProperty("GetContextWebInformation", out var info))
            {
                if (info.TryGetProperty("FormDigestValue", out var fv))
                    value = fv.GetString();
                if (info.TryGetProperty("FormDigestTimeoutSeconds", out var to))
                    timeout = to.GetInt32();
            }
            // OData v4 response shape
            else if (doc.RootElement.TryGetProperty("FormDigestValue", out var fv2))
            {
                value = fv2.GetString();
                if (doc.RootElement.TryGetProperty("FormDigestTimeoutSeconds", out var to2))
                    timeout = to2.GetInt32();
            }

            if (string.IsNullOrEmpty(value)) return null;

            lock (_digestLock)
            {
                _digestCache[cacheKey] = new DigestEntry(value, DateTime.UtcNow.AddSeconds(timeout));
            }

            return value;
        }
        catch
        {
            return null;
        }
    }

    private static string ExtractSiteUrl(Uri uri)
    {
        var path = uri.AbsolutePath;
        foreach (var marker in new[] { "/_vti_bin/", "/_api/", "/_layouts/" })
        {
            var idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return $"{uri.Scheme}://{uri.Authority}{path[..idx]}";
            }
        }

        return $"{uri.Scheme}://{uri.Authority}";
    }

    private static HttpClient GetOrCreateClient(NetworkCredential credential, Uri requestUri)
    {
        var key = $"{credential.Domain}\\{credential.UserName}@{requestUri.Scheme}://{requestUri.Authority}";

        lock (_clientLock)
        {
            if (_clients.TryGetValue(key, out var existing)) return existing;

            var cache = new CredentialCache();
            var authority = new Uri($"{requestUri.Scheme}://{requestUri.Authority}");
            cache.Add(authority, "Negotiate", credential);
            cache.Add(authority, "NTLM", credential);

            var handler = new HttpClientHandler
            {
                Credentials = cache,
                PreAuthenticate = true,
                UseDefaultCredentials = false,
                AllowAutoRedirect = true,
                // Dev-only: remove in production and trust the SharePoint server certificate.
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            };

            var client = new HttpClient(handler, disposeHandler: true)
            {
                Timeout = TimeSpan.FromMinutes(5),
            };

            _clients[key] = client;
            return client;
        }
    }
}
