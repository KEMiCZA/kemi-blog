---
title: "CSOM .NET Standard NTLM authentication"
publishedDate: 2026-02-20
description: "Make Microsoft.SharePointOnline.CSOM authenticate via NTLM against on-premises SharePoint on .NET 5+ by replacing its WebRequestExecutor with Harmony."
tags: [".NET", "SharePoint", "CSOM", "NTLM"]
---

`Microsoft.SharePointOnline.CSOM` fails with `401 Unauthorized` when authenticating via NTLM against on-premises SharePoint on .NET 5+, even with valid `NetworkCredential` values. You can fix it by patching CSOM's executor factory with [Harmony](https://github.com/pardeike/Harmony) (`Lib.Harmony` 2.4.2+) and swapping the default `SPWebRequestExecutor` for an `HttpClient`-backed implementation that handles NTLM and `X-RequestDigest` tokens directly.

## Root Cause

Three separate issues break NTLM in CSOM on .NET 5+. Fixing only one or two still leaves you with `401` or `403` responses.

### 1. `HttpWebRequest.Credentials` is ignored in .NET 5+

CSOM's `SPWebRequestExecutor` creates an `HttpWebRequest` per call and invokes `GetResponse()`. On .NET 5+, `HttpWebRequest` is a compatibility shim over `HttpClient` and `SocketsHttpHandler`. Setting `.Credentials` on that shim after the request is initialized is silently ignored, so NTLM negotiation never starts.

### 2. CSOM overwrites credentials after construction

Even if you patch the `SPWebRequestExecutor` constructor to attach a `CredentialCache`, CSOM's internal pipeline overwrites `WebRequest.Credentials` between construction and `Execute()`. By the time `ExecutingWebRequest` fires, `Credentials` is `null` again.

### 3. On-premises SharePoint requires `X-RequestDigest` on every POST

On-premises SharePoint validates the `X-RequestDigest` header on every POST to `/_vti_bin/client.svc/ProcessQuery`, including read-only CSOM queries. CSOM normally fetches this token through its own HTTP stack. Once you replace the executor, you have to fetch and attach the digest yourself, or every call returns `403 Forbidden`:

```json
{
  "ErrorMessage": "De beveiligingsvalidatie voor deze pagina is ongeldig...",
  "ErrorCode": -2130575251,
  "ErrorTypeName": "Microsoft.SharePoint.SPException"
}
```

## Architecture

Instead of fighting the `HttpWebRequest` shim, drop a static `NtlmCsomPatch` class into your project and call `NtlmCsomPatch.Apply()` once at startup. It attaches a Harmony postfix to `DefaultWebRequestExecutorFactory.CreateWebRequestExecutor` and swaps the returned `SPWebRequestExecutor` for a custom `NtlmWebRequestExecutor` backed by `HttpClient`.

```text
NtlmCsomPatch.Apply()
└─ Harmony postfix on DefaultWebRequestExecutorFactory.CreateWebRequestExecutor
   └─ Replaces returned SPWebRequestExecutor -> NtlmWebRequestExecutor

NtlmWebRequestExecutor
├─ WebRequest property
│  └─ Exposes the original SPWebRequestExecutor's HttpWebRequest as a header sink
│     (CSOM writes headers to it; Execute() copies them before sending)
├─ Execute()
│  ├─ 1. Fetches X-RequestDigest from /_api/contextinfo (cached and auto-refreshed)
│  ├─ 2. Copies headers from the sink HttpWebRequest
│  └─ 3. Sends via HttpClient with CredentialCache (Negotiate + NTLM)
└─ HttpClient pool (one instance per credential + authority for connection reuse)
```

Patching the factory method instead of the constructor avoids the post-construction credential overwrite and hooks directly into CSOM's intended extensibility point (`WebRequestExecutorFactory`).

| File | Purpose |
|------|---------|
| `NtlmCsomPatch.cs` | Static `NtlmCsomPatch` Harmony hook and custom `NtlmWebRequestExecutor` |
| `Program.cs` | Calls `NtlmCsomPatch.Apply()` before any `ClientContext` usage |
| `csom.csproj` | Targets .NET 5+ and references `Lib.Harmony` >= 2.4.2 |
| `appsettings.json` | Site URL and NTLM credentials |

## How `NtlmCsomPatch` Works

`NtlmCsomPatch.cs` contains two types: the static `NtlmCsomPatch` bootstrapper that registers the Harmony hook, and `NtlmWebRequestExecutor`, which overrides CSOM's `WebRequestExecutor`. Four mechanics make it work cleanly.

### 1. Hooking the factory with `NtlmCsomPatch.Apply()`

`DefaultWebRequestExecutorFactory` is internal to `Microsoft.SharePoint.Client.Runtime`, so `NtlmCsomPatch` resolves both the type and its `CreateWebRequestExecutor` method via reflection. Calling `NtlmCsomPatch.Apply()` creates a `Harmony` instance, patches that factory method with `CreateExecutorPostfix`, and guards against duplicate registration via `Interlocked.Exchange`:

```csharp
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
```

Because the postfix only triggers when `context.Credentials` is a `NetworkCredential`, SharePoint Online contexts (which use token-based auth) pass through untouched.

### 2. Preserving CSOM headers with a sink `HttpWebRequest`

CSOM mutates headers directly on `executor.WebRequest` after the factory returns. Rather than discarding the original `SPWebRequestExecutor`, `NtlmWebRequestExecutor` keeps it as a header sink, reflects its private `m_webRequest` field for the `WebRequest` property, and copies non-transport headers onto the outgoing `HttpRequestMessage` inside `Execute()`.

Transport and auth headers (`Content-Type`, `Content-Length`, `Transfer-Encoding`, `Host`, `Connection`, `Authorization`, and `X-FORMS_BASED_AUTH_*`) are skipped so `HttpClient` manages framing and NTLM negotiation itself. If CSOM doesn't supply a `User-Agent`, the executor adds a fallback header, and a `401` response is translated back into a `WebException` so callers see the standard CSOM failure type.

### 3. Pooling `HttpClient` with `CredentialCache`

`GetOrCreateClient` caches one `HttpClient` per `(domain\user, scheme://authority)` pair to reuse sockets and keep NTLM handshakes fast. Its `HttpClientHandler` registers both `Negotiate` and `NTLM` in a `CredentialCache` so Kerberos is used when available and NTLM acts as fallback:

```csharp
var handler = new HttpClientHandler
{
    Credentials = new CredentialCache
    {
        { authority, "Negotiate", credential },
        { authority, "NTLM", credential },
    },
    PreAuthenticate = true,
    UseDefaultCredentials = false,
    AllowAutoRedirect = true,
    // Dev-only: remove in production and trust the SharePoint server certificate.
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
};
```

`DangerousAcceptAnyServerCertificateValidator` is included only to get past self-signed certificates common on on-premises dev farms. Remove that callback in production and install a trusted certificate instead.

### 4. Fetching and caching `X-RequestDigest`

Before every `Execute()` call, `GetOrFetchDigest` derives the site collection root via `ExtractSiteUrl` (stripping `/_vti_bin/`, `/_api/`, or `/_layouts/`) and POSTs to `{siteUrl}/_api/contextinfo`. It handles both OData v3 (`d.GetContextWebInformation.FormDigestValue`) and OData v4 (`FormDigestValue`) payloads, caches the digest per `(credential, site URL)`, and refreshes it 30 seconds before expiry (the default SharePoint farm lifetime is 30 minutes).

## Full Implementation

Download the complete source files directly, or expand the full `NtlmCsomPatch.cs` listing below:

- <a href="/assets/code/posts/csom-net-standard-ntlm-authentication/NtlmCsomPatch.cs" download>Download `NtlmCsomPatch.cs`</a>: complete Harmony patch and `NtlmWebRequestExecutor`
- <a href="/assets/code/posts/csom-net-standard-ntlm-authentication/Program.cs" download>Download `Program.cs`</a>: end-to-end test harness (reads, list/choice field creation, CAML item updates, document library file upload, and cleanup)

<details>
<summary>Show full <code>NtlmCsomPatch.cs</code> (340 lines)</summary>

```csharp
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
```

</details>

## Setup & Usage

### Packages (`csom.csproj`)

```xml
<PackageReference Include="Microsoft.SharePointOnline.CSOM" Version="16.1.26914.12004" />
<PackageReference Include="Lib.Harmony" Version="2.4.2" />
<PackageReference Include="Microsoft.Extensions.Configuration.Json" Version="10.0.3" />
```

Harmony 2.3.x throws `PlatformNotSupportedException` on .NET 10. Use `Lib.Harmony` 2.4.2 or later.

Copy `appsettings.json` to the output directory:

```xml
<ItemGroup>
    <None Update="appsettings.json">
        <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </None>
</ItemGroup>
```

### Configuration (`appsettings.json`)

```json
{
  "SharePoint": {
    "SiteUrl": "https://intranet.tenant.com/sites/kesi",
    "Credentials": {
      "UserName": "USER",
      "Password": "PASSWORD",
      "Domain": "DOMAIN"
    }
  }
}
```

### Startup (`Program.cs`)

Call `NtlmCsomPatch.Apply()` before instantiating any `ClientContext`:

```csharp
using System.Net;
using Microsoft.SharePoint.Client;
using Microsoft.Extensions.Configuration;

var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", false, true)
    .Build();

var siteUrl = configuration["SharePoint:SiteUrl"];
var userName = configuration["SharePoint:Credentials:UserName"];
var password = configuration["SharePoint:Credentials:Password"];
var domain = configuration["SharePoint:Credentials:Domain"];

// MUST be called before any ClientContext is created.
NtlmCsomPatch.Apply();

using var context = new ClientContext(siteUrl);
context.Credentials = new NetworkCredential(userName, password, domain);

var web = context.Web;
context.Load(web, w => w.Title);
context.ExecuteQuery();

Console.WriteLine($"Site title: {web.Title}");
```

The same setup handles full CSOM workloads beyond simple reads. It is verified against list and choice field creation, CAML queries, item updates, and document library file uploads in the downloadable <a href="/assets/code/posts/csom-net-standard-ntlm-authentication/Program.cs" download>`Program.cs`</a> test harness.

## Troubleshooting

| Symptom | Likely Cause | Fix |
|---------|-------------|-----|
| `401 Unauthorized` | Invalid credentials or NTLM disabled on IIS | Verify username, domain, password, and IIS Windows Authentication settings |
| `403 Forbidden` + `SPException -2130575251` | Missing or expired `X-RequestDigest` | Confirm `GetOrFetchDigest` succeeds and `/_api/contextinfo` is reachable |
| `PlatformNotSupportedException` from Harmony | Outdated Harmony release on .NET 10 | Upgrade to `Lib.Harmony` >= 2.4.2 |
| `InvalidOperationException: Cannot find DefaultWebRequestExecutorFactory.` | Incompatible CSOM assembly version | Tested against `Microsoft.SharePointOnline.CSOM` 16.1.x |
| SSL certificate errors | Untrusted or self-signed cert on the SharePoint server | `DangerousAcceptAnyServerCertificateValidator` handles dev environments; install a trusted certificate for production |

## Compatibility

| Component | Version |
|-----------|---------|
| .NET | 5, 6, 7, 8, 9, 10 |
| `Microsoft.SharePointOnline.CSOM` | 16.1.x |
| `Lib.Harmony` | 2.4.2+ |
| SharePoint | 2013, 2016, 2019, SE (on-premises) |
