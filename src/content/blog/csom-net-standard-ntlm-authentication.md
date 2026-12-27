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

Instead of fighting the `HttpWebRequest` shim, attach a Harmony postfix to `DefaultWebRequestExecutorFactory.CreateWebRequestExecutor` and return a custom `NtlmWebRequestExecutor` backed by `HttpClient`.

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
| `NtlmCsomPatch.cs` | Harmony patch and custom `NtlmWebRequestExecutor` |
| `Program.cs` | Calls `NtlmCsomPatch.Apply()` before any `ClientContext` usage |
| `csom.csproj` | Targets .NET 5+ and references `Lib.Harmony` >= 2.4.2 |
| `appsettings.json` | Site URL and NTLM credentials |

## Setup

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

## Implementation Details

### 1. Configure `HttpClientHandler` with `CredentialCache`

`NtlmWebRequestExecutor` sends requests through `HttpClient` with a `CredentialCache` registered for both `Negotiate` and `NTLM`, so the client negotiates Kerberos when available and falls back to NTLM:

```csharp
var handler = new HttpClientHandler
{
    Credentials = new CredentialCache
    {
        { authority, "Negotiate", cred },
        { authority, "NTLM", cred },
    },
    PreAuthenticate = true,
    UseDefaultCredentials = false,
};
```

### 2. Swap the executor in the factory postfix

The Harmony postfix runs after CSOM constructs the default executor. It keeps the original executor around as a header sink so CSOM's internal header mutations still land somewhere we can read before dispatching the `HttpRequestMessage`:

```csharp
private static void CreateExecutorPostfix(
    ref WebRequestExecutor __result,
    ClientRuntimeContext context,
    string requestUrl)
{
    if (context.Credentials is not NetworkCredential cred) return;
    __result = new NtlmWebRequestExecutor(context, requestUrl, cred, __result);
}
```

Because the postfix checks `context.Credentials is NetworkCredential`, SharePoint Online contexts (which use token-based auth) pass through untouched.

### 3. Fetch and cache `X-RequestDigest`

Before each `Execute()` call, fetch the form digest from `/_api/contextinfo` and attach it to the outgoing request:

```csharp
// POST to /_api/contextinfo returns the digest token
var digest = GetOrFetchDigest(client, _requestUri);
request.Headers.TryAddWithoutValidation("X-RequestDigest", digest);
```

Cache the token per site URL and refresh it 30 seconds before expiry (the default SharePoint farm lifetime is 30 minutes).

## Troubleshooting

| Symptom | Likely Cause | Fix |
|---------|-------------|-----|
| `401 Unauthorized` | Invalid credentials or NTLM disabled on IIS | Verify username, domain, password, and IIS Windows Authentication settings |
| `403 Forbidden` + `SPException -2130575251` | Missing or expired `X-RequestDigest` | Confirm `GetOrFetchDigest` succeeds and `/_api/contextinfo` is reachable |
| `PlatformNotSupportedException` from Harmony | Outdated Harmony release on .NET 10 | Upgrade to `Lib.Harmony` >= 2.4.2 |
| `InvalidOperationException: Cannot find DefaultWebRequestExecutorFactory` | Incompatible CSOM assembly version | Tested against `Microsoft.SharePointOnline.CSOM` 16.1.x |
| SSL certificate errors | Untrusted or self-signed cert on the SharePoint server | `DangerousAcceptAnyServerCertificateValidator` handles dev environments; install a trusted certificate for production |

## Compatibility

| Component | Version |
|-----------|---------|
| .NET | 5, 6, 7, 8, 9, 10 |
| `Microsoft.SharePointOnline.CSOM` | 16.1.x |
| `Lib.Harmony` | 2.4.2+ |
| SharePoint | 2013, 2016, 2019, SE (on-premises) |
