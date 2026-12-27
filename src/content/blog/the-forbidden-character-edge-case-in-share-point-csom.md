---
title: 'The "Forbidden Character" Edge Case in SharePoint CSOM'
publishedDate: 2026-01-20
description: >-
  Why ASCII control characters crash SharePoint CSOM updates, why client-side
  XML workarounds fail on the server, and how to fall back to the REST API.
tags: ["SharePoint", "CSOM", ".NET", "REST"]
---

SharePoint CSOM throws `System.ArgumentException` the moment you assign a string containing non-printable ASCII control characters (such as `0x01` or `0x02`) to a list item field. You cannot fix this inside CSOM because the constraint comes from the XML 1.0 specification. Either strip the control characters before writing, or send that specific update through the SharePoint REST API as JSON.

## Repro

Legacy migrations and integrations that use control characters as field delimiters produce valid C# strings that break immediately on field assignment:

```csharp
// Valid C# string containing an invisible 0x01 control character
string dirtyData = "Header" + (char)0x01 + "Details";

var item = list.GetItemById(1);
item["MyMultilineField"] = dirtyData; // Throws ArgumentException here
item.Update();
context.ExecuteQuery();
```

## Root Cause: XML 1.0 Character Rules

The failure has nothing to do with SharePoint's storage layer. It is a transport constraint.

The .NET CSOM client serializes every queued action into an XML payload. The [XML 1.0 specification](https://www.w3.org/TR/REC-xml/#charsets) forbids low-ASCII control characters (`0x00` through `0x1F`, excluding tab `0x09`, LF `0x0A`, and CR `0x0D`) as well as `0xFFFE` and `0xFFFF`. Escaping them or wrapping them in `CDATA` does not make them legal; a compliant XML writer or parser must reject them.

Disallowed characters commonly hit in legacy text: `0x01`–`0x08`, `0x0B`, `0x0C`, `0x0E`–`0x1F`, and `0xFFFE`.

Because CSOM serializes field values as soon as you set them, `XmlEncodedRawTextWriter` throws client-side before `ExecuteQuery()` is ever called:

```text
System.ArgumentException:
' ', hexadecimal value 0x01, is an invalid character.

Stacktrace:
   at System.Xml.XmlEncodedRawTextWriter.InvalidXmlChar(Int32 ch, Char* pDst, Boolean entitize)
   at System.Xml.XmlEncodedRawTextWriter.WriteElementTextBlock(Char* pSrc, Char* pSrcEnd)
   at System.Xml.XmlEncodedRawTextWriter.WriteString(String text)
   at System.Xml.XmlRawWriter.WriteValue(String value)
   at System.Xml.XmlWellFormedWriter.WriteValue(String value)
   at Microsoft.SharePoint.Client.DataConvert.WriteValue_Char(XmlWriter writer, Object objValue)
   at Microsoft.SharePoint.Client.DataConvert.WriteValueToXmlElement(XmlWriter writer, Object objValue, SerializationContext serializationContext)
   at Microsoft.SharePoint.Client.ClientActionInvokeMethod.WriteToXmlPrivate(XmlWriter writer, SerializationContext serializationContext)
   at Microsoft.SharePoint.Client.ClientActionInvokeMethod..ctor(ClientObject obj, String methodName, Object[] parameters)
   at Microsoft.SharePoint.Client.ListItem.SetFieldValue(String fieldName, Object value)
   at Microsoft.SharePoint.Client.ListItem.set_Item(String fieldName, Object value)
```

## Why Patching CSOM Client-Side Doesn't Work

You can bypass the client-side check by hooking `ChunkStringBuilder.CreateXmlWriter` with [Harmony](https://github.com/pardeike/Harmony) and setting `XmlWriterSettings.CheckCharacters = false`:

```csharp
public class SharePointHooks
{
    // Call once at startup (e.g., in Main)
    public static void ApplyHooks()
    {
        var harmony = new Harmony("com.example.sharepoint.hooks");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }
}

[HarmonyPatch("Microsoft.SharePoint.Client.ChunkStringBuilder", "CreateXmlWriter")]
public class Patch_OverrideXmlSettings
{
    static bool Prefix(object __instance, ref XmlWriter __result)
    {
        try
        {
            var type = __instance.GetType();
            var sbField = AccessTools.Field(type, "m_sb");

            if (sbField == null)
            {
                foreach (var field in AccessTools.GetDeclaredFields(type))
                {
                    if (field.FieldType == typeof(StringBuilder))
                    {
                        sbField = field;
                        break;
                    }
                }
            }

            if (sbField == null)
                return true;

            StringBuilder internalSb = (StringBuilder)sbField.GetValue(__instance);

            var settings = new XmlWriterSettings
            {
                CheckCharacters = false,
                OmitXmlDeclaration = true,
                Indent = false,
                CloseOutput = false,
                ConformanceLevel = ConformanceLevel.Fragment
            };

            __result = XmlWriter.Create(new StringWriter(internalSb), settings);
            return false;
        }
        catch (Exception ex)
        {
            Console.WriteLine($">> HOOK FAILED: {ex.Message}");
            return true;
        }
    }
}
```

That gets the payload off the client, only for SharePoint's server-side XML parser to reject the exact same character when processing `/_vti_bin/client.svc/ProcessQuery`. There is no pure-CSOM workaround.

## Practical Options

| Option | Trade-off |
|--------|-----------|
| Strip or replace control characters before writing | Keeps everything in CSOM; alters the source data |
| Fall back to SharePoint REST API for affected items | Preserves control characters verbatim; requires an `HttpClient` helper |

JSON has no issue with low-ASCII control characters because it escapes them as Unicode sequences (for example, `\u0001`). You do not need to migrate the whole codebase off CSOM. Keep CSOM for standard operations and route updates containing control characters through a targeted REST helper:

```csharp
using System.Text;
using System.Net.Http;
using System.Net.Http.Headers;
using Newtonsoft.Json; // NuGet: Newtonsoft.Json
using System.Threading.Tasks;

public static async Task UpdateItemViaRest(string siteUrl, string accessToken, string listTitle, int itemId, object payload)
{
    using (var client = new HttpClient())
    {
        string updateUrl = $"{siteUrl}/_api/web/lists/getbytitle('{listTitle}')/items({itemId})";

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // Required headers to perform an update instead of a create
        client.DefaultRequestHeaders.Add("IF-MATCH", "*"); // Use an ETag if you need optimistic concurrency
        client.DefaultRequestHeaders.Add("X-HTTP-Method", "MERGE");

        string jsonBody = JsonConvert.SerializeObject(payload);
        var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        // POST with X-HTTP-Method: MERGE updates the item in place
        var response = await client.PostAsync(updateUrl, content);

        if (!response.IsSuccessStatusCode)
        {
            string error = await response.Content.ReadAsStringAsync();
            throw new Exception($"REST Update Failed: {response.StatusCode} - {error}");
        }
    }
}
```
