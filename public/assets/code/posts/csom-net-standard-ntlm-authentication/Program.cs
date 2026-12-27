using System;
using System.IO;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.SharePoint.Client;

var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", false, true)
    .Build();

var siteUrl = configuration["SharePoint:SiteUrl"]
    ?? throw new InvalidOperationException("SiteUrl is missing in configuration.");
var userName = configuration["SharePoint:Credentials:UserName"];
var password = configuration["SharePoint:Credentials:Password"];
var domain = configuration["SharePoint:Credentials:Domain"];

// MUST be called before any ClientContext is created.
NtlmCsomPatch.Apply();

using (var context = new ClientContext(siteUrl))
{
    context.Credentials = new NetworkCredential(userName, password, domain);

    var web = context.Web;
    context.Load(web, w => w.Title);
    context.ExecuteQuery();
    Console.WriteLine($"--- Connected to: {web.Title} ---");

    string listName = "Space Missions";
    List missionsList;

    try
    {
        Console.WriteLine($"Checking if list '{listName}' exists...");
        missionsList = web.Lists.GetByTitle(listName);
        context.Load(missionsList);
        context.ExecuteQuery();
        Console.WriteLine("List already exists. Cleaning it for a fresh run...");
        missionsList.DeleteObject();
        context.ExecuteQuery();
    }
    catch (ServerException) { /* List doesn't exist */ }

    Console.WriteLine($"Creating list '{listName}'...");
    var listCreation = new ListCreationInformation
    {
        Title = listName,
        TemplateType = (int)ListTemplateType.GenericList
    };
    missionsList = web.Lists.Add(listCreation);
    missionsList.Description = "Tracking interstellar exploration efforts.";
    missionsList.Update();

    Console.WriteLine("Adding 'MissionStatus' choice field...");
    string fieldXml = "<Field Type='Choice' Name='MissionStatus' DisplayName='Mission Status'>" +
                      "<Default>Planned</Default>" +
                      "<CHOICES>" +
                      "    <CHOICE>Planned</CHOICE>" +
                      "    <CHOICE>In Progress</CHOICE>" +
                      "    <CHOICE>Completed</CHOICE>" +
                      "    <CHOICE>Aborted</CHOICE>" +
                      "</CHOICES>" +
                      "</Field>";
    missionsList.Fields.AddFieldAsXml(fieldXml, true, AddFieldOptions.DefaultValue);
    missionsList.Update();
    context.ExecuteQuery();

    Console.WriteLine("Adding mission items...");
    string[] missions = { "Mars Rover Alpha", "Europa Deep Dive", "Titan Colony Base" };
    foreach (var mission in missions)
    {
        var itemCreateInfo = new ListItemCreationInformation();
        ListItem newItem = missionsList.AddItem(itemCreateInfo);
        newItem["Title"] = mission;
        if (mission == "Mars Rover Alpha") newItem["Mission_x0020_Status"] = "In Progress";
        newItem.Update();
        Console.WriteLine($"  - Mission '{mission}' added.");
    }
    context.ExecuteQuery();

    Console.WriteLine("Updating item 'Europa Deep Dive' to 'Aborted'...");
    var query = new CamlQuery
    {
        ViewXml = "<View><Query><Where><Eq><FieldRef Name='Title'/><Value Type='Text'>Europa Deep Dive</Value></Eq></Where></Query></View>"
    };
    ListItemCollection items = missionsList.GetItems(query);
    context.Load(items);
    context.ExecuteQuery();

    if (items.Count > 0)
    {
        ListItem europaItem = items[0];
        europaItem["Mission_x0020_Status"] = "Aborted";
        europaItem["Title"] = "Europa Deep Dive (Postponed)";
        europaItem.Update();
        context.ExecuteQuery();
        Console.WriteLine("Item updated.");
    }

    // Document library & file upload
    string libraryName = "Mission Archives";
    List docLib;
    try
    {
        docLib = web.Lists.GetByTitle(libraryName);
        context.Load(docLib);
        context.ExecuteQuery();
    }
    catch (ServerException)
    {
        Console.WriteLine($"Creating document library '{libraryName}'...");
        var libCreateInfo = new ListCreationInformation
        {
            Title = libraryName,
            TemplateType = (int)ListTemplateType.DocumentLibrary
        };
        docLib = web.Lists.Add(libCreateInfo);
        context.Load(docLib);
        context.ExecuteQuery();
    }

    Console.WriteLine("Uploading flight log...");
    string fileName = $"FlightLog_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
    byte[] fileContent = Encoding.UTF8.GetBytes(
        "Space Log Entry: All systems nominal. Proceeding to destination.");

    using (var ms = new MemoryStream(fileContent))
    {
        var fileCreateInfo = new FileCreationInformation
        {
            ContentStream = ms,
            Url = fileName,
            Overwrite = true
        };
        Microsoft.SharePoint.Client.File uploadedFile = docLib.RootFolder.Files.Add(fileCreateInfo);
        context.Load(uploadedFile);
        context.ExecuteQuery();
        Console.WriteLine($"File '{fileName}' uploaded successfully to '{libraryName}'.");
    }

    Console.WriteLine("\nCleaning up created resources...");
    missionsList.DeleteObject();
    docLib.DeleteObject();
    context.ExecuteQuery();
    Console.WriteLine("Resources deleted.");

    Console.WriteLine("\n--- Demo Completed Successfully! ---");
}
