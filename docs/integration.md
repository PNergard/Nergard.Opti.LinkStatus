# Nergard.Opti.LinkStatus — Integration guide

How to add Link status to an existing Optimizely CMS 13 site. It takes one line of code; everything else is optional. Section numbers (§) refer to [`spec.md`](spec.md).

---

## 1. Prerequisites

| | |
|---|---|
| Optimizely CMS | 13.1 or later (`EPiServer.CMS` 13.x), with the CMS UI (`EPiServer.CMS.UI.Core`) |
| .NET | 10 (`net10.0`) |
| Link Validation | The built-in "Link Validation" scheduled job runs on the site. Link status reads its results; it does not check links itself (§1) |
| Front end | Nothing. No Blazor, MudBlazor, Tailwind or CSS/JS from the host. The tool ships its own assets |
| Database | No migrations. Patterns and acknowledgements are stored in DDS |

---

## 2. Install

**v1: project reference** (NuGet comes later, §11.13).

```bash
git clone <repo> C:\Projekt\Privat\Nergard.Opti.LinkStatus
dotnet add src/MySite.Web reference ../Nergard.Opti.LinkStatus/Nergard.Opti.LinkStatus.csproj
```

**Later: NuGet**

```bash
dotnet add package Nergard.Opti.LinkStatus
```

---

## 3. Register

In `Startup.cs` / `Program.cs`, **after** `AddCms()`:

```csharp
services.AddCms();
// ...
services.AddLinkStatus();
```

That's it. Restart the site. "Link status" now appears in the left rail of edit mode for everyone in `WebEditors`, `WebAdmins` and `Administrators`. No routes, menu providers or views need to be added: the package brings its own (§11.4).

The host's pipeline needs two standard pieces that a typical Optimizely site already has:
- `app.UseStaticFiles()`, for the package's CSS, JS and font under `/_content/Nergard.Opti.LinkStatus/`;
- `endpoints.MapControllers()`, because the package uses attribute-routed controllers.

If `AddCms()` hasn't been called first, startup fails with a message saying so.

---

## 4. Configure (optional)

The same settings work from code and from `appsettings.json`. Code runs after config, so code wins.

### 4.1 From code

```csharp
services.AddLinkStatus(o =>
{
    // Who
    o.AllowedRoles       = ["WebEditors", "WebAdmins", "Administrators"];  // can open the tool
    o.PatternEditorRoles = ["WebAdmins", "Administrators"];                // can edit patterns

    // Look
    o.Theme = LinkStatusTheme.Light;            // default: Dark

    // Report
    o.PageSizes       = [25, 50, 100, 200];
    o.DefaultPageSize = 50;
    o.MaxBrokenLinks  = 10_000;                 // safety cap (§11.40)
    o.CsvDelimiter    = ';';                     // default ',' — ';' suits Excel in many European locales
    o.PublishedOnlyByDefault = true;

    // Features (all on by default)
    o.Features.ExcludePatterns = true;
    o.Features.Acknowledge     = true;
    o.Features.LinkText        = true;
    o.Features.ExportCsv       = true;
    o.Features.ExportExcel     = true;

    // Menu
    o.Menu.Text      = "Link status";
    o.Menu.IconName  = "link-slash-thin";
    o.Menu.SortIndex = 1000;

    // Seed patterns: inserted once, into an empty store (§11.20)
    o.SeedPatterns.Add(new("Webmail", @"^https?://outlook\.office\.com([:/?#]|$)"));
});
```

### 4.2 From `appsettings.json`

```json
{
  "Nergard": {
    "LinkStatus": {
      "Theme": "Light",
      "PatternEditorRoles": [ "WebAdmins" ],
      "DefaultPageSize": 100,
      "Features": { "ExportExcel": false, "Acknowledge": false },
      "SeedPatterns": [
        { "Name": "Webmail",      "Pattern": "^https?://outlook\\.office\\.com([:/?#]|$)" },
        { "Name": "SharePoint",   "Pattern": "^https?://[^/?#]+\\.sharepoint\\.com([:/?#]|$)" }
      ]
    }
  }
}
```

### 4.3 What the toggles do

| Toggle | Off means |
|---|---|
| `ExcludePatterns` | No Patterns tab or "Exclude…" action. The decorator stays registered but passes every call straight through, so Optimizely's job and reports behave exactly as without the package |
| `Acknowledge` | No Acknowledge action or "Only acknowledged" filter |
| `LinkText` | The Link column shows only the URL (skips reading the owner properties for link text) |
| `ExportCsv` / `ExportExcel` | That export button and its route are removed |

A feature that is off has no UI, and its routes return 404 (§8.2).

### 4.4 Validation

Options are validated at startup (`ValidateOnStart`). Examples that stop the app with a clear message:
- an empty `AllowedRoles`
- a `DefaultPageSize` that isn't in `PageSizes`
- an invalid seed regex
- `MaxBrokenLinks < 1`
- a seed pattern that uses a backreference, lookaround or atomic group. Patterns run with .NET's `NonBacktracking` engine (linear time, §11.46), which doesn't support those

---

## 5. Custom columns (optional)

Add site-specific data to the report, for example an owner (§6.2.2). Columns are text, are shown and exported, and are not sortable or filterable.

```csharp
services.AddLinkStatus(o =>
{
    // Any content: return null for "empty"
    o.Columns.Add("Owner", content => (content as IOwnedPage)?.Owner?.Name);

    // Only for a type or interface; other rows show an empty cell
    o.Columns.Add<ArticlePage>("Section", page => page.Section);
});
```

Need services? Write a class; it is resolved from DI:

```csharp
public class PublisherColumn(IPublisherService publishers) : ILinkStatusColumn
{
    public string Header => "Publisher";
    public string? GetValue(IContent owner) => publishers.GetFor(owner)?.Name;
}

services.AddLinkStatusColumn<PublisherColumn>();
```

- `owner` is the content that owns the link: the page, or the block itself for a link in a shared block.
- A column that throws shows "–" in its cells, and a warning is logged. The report still works.

---

## 6. Other extension points (optional)

Every service is registered with `TryAdd`, so **register yours before `AddLinkStatus()`** to replace a default. Seams that take several implementations are additive (§8.5).

| Seam | Typical use |
|---|---|
| `ILinkTextResolver` | Link text for a custom property type. Register as a **singleton** (`TryAddEnumerable(ServiceDescriptor.Singleton<ILinkTextResolver, MyResolver>())`) |
| `IExportFormat` | An extra export format, or replace CSV/Excel |
| `IBrokenLinkFilter` | Hide links by your own rule, for example under a subtree: `bool Include(SoftLink link, IContent owner)`. Register as scoped or singleton with `TryAddEnumerable`. The `SoftLink` is shared through a short cache: **read it, never change it**. A filter that throws is logged, and the link is kept |
| `IExcludePatternStore` / `IAcknowledgementStore` | Store in your own database instead of DDS |
| `ILinkStatusQuery` | Read results in your own code: reminder mail, gadget, owner report. `GetForContentAsync(page)` returns links on the page and in the shared blocks it uses, with absolute edit URLs. `GetAsync(query)` runs any report query (`Root` for a subtree). **Scoped**: in a scheduled job, resolve it inside `IServiceScopeFactory.CreateScope()` |

Example: a reminder job that mails broken links per page:

```csharp
public class BrokenLinksReminder(ILinkStatusQuery linkStatus /*, your mailer */)
{
    public async Task RunAsync(ContentReference page, CancellationToken ct)
    {
        var links = await linkStatus.GetForContentAsync(page, ct);   // exclusions, acks and published filter applied
        if (links.Count == 0) return;
        // compose and send your own mail
    }
}
```

Example: only show links on pages the current user can read. The package doesn't do this by default, because many sites let every editor see everything. This is a starting point, not tested code:

```csharp
using EPiServer.Core;
using EPiServer.DataAbstraction;
using EPiServer.Security;
using Microsoft.AspNetCore.Http;
using Nergard.Opti.LinkStatus.Filters;

public sealed class ReadAccessFilter(IHttpContextAccessor http) : IBrokenLinkFilter
{
    public bool Include(SoftLink link, IContent owner)
    {
        // No request (scheduled job using ILinkStatusQuery): don't filter by a user.
        var user = http.HttpContext?.User;
        if (user is null)
        {
            return true;
        }

        return owner is not ISecurable securable
            || securable.GetSecurityDescriptor().HasAccess(user, AccessLevel.Read);
    }
}

// Before AddLinkStatus():
services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrokenLinkFilter, ReadAccessFilter>());
```

Keep the filter from throwing: a filter that throws is logged and the link is **kept**, so a failing access check would show the link.

---

## 7. Access control and behaviour notes

- The package enforces access itself (§11.4). The menu entry is hidden, and the routes return 403, for users outside `AllowedRoles`.
- Editing patterns is checked on every POST against `PatternEditorRoles`, not just hidden in the UI (§11.25). Non-admins see the patterns read-only.
- Acknowledging is open to everyone in `AllowedRoles`. An acknowledgement ends by itself when the link's status code changes, or when the link is fixed and breaks again (§11.35, §11.47). Acknowledgements only affect this tool, not Optimizely's built-in report.
- New patterns apply at once: to this tool, to Optimizely's Link Status report and to the dashboard gadget (on other servers within 30 seconds). On the next run, the Link Validation job skips matching links and clears their broken status.
- The first job run after adding a broad pattern can spend a few minutes marking many excluded links before it checks anything. The job can't be stopped during that step.
- `AddLinkStatus()` can be called more than once. Later calls only add their configure delegate.

---

## 8. Verify

After `AddLinkStatus()` and a restart:

- [ ] "Link status" with its icon shows in the left rail of edit mode (as an admin or editor).
- [ ] The page opens inside Optimizely's chrome (rail on the left, tool on the right).
- [ ] The broken-links count roughly matches Optimizely's built-in Link Status report (it may be lower: unpublished pages are hidden by default).
- [ ] Rows show link text, URL, page and location ("Main body").
- [ ] As an admin: create a pattern, the preview shows matches, save, and the links disappear from the report **and** from the built-in report, without a restart.
- [ ] As a non-admin editor: the Patterns tab is read-only.
- [ ] CSV and Excel exports download and open.
- [ ] A user outside `AllowedRoles` doesn't see the entry, and the URL returns 403.

No broken links at all? The Link Validation job may not have run yet. Run it once from Admin › Scheduled jobs.

---

## 9. Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| No "Link status" in the left rail | User not in `AllowedRoles`, or `AddLinkStatus()` not called | Check roles; check startup |
| Entry shows but no icon | `Menu.IconName` isn't a name in Optimizely's icon set | Use another Font Awesome "thin" name, or leave it at the default |
| Page shows without Optimizely's rail | The host replaced or removed the CMS shell services | Make sure `AddCms()` runs before `AddLinkStatus()` |
| Startup error mentioning `LinkStatusOptions` | Invalid config | The message names the setting (§4.4) |
| Report is empty | Link Validation job hasn't run | Run the job once |
| "Above the configured limit" message | More broken links than `MaxBrokenLinks` | Add exclude patterns, or raise `MaxBrokenLinks` |
| Pattern saved but links still show in the built-in report | `Features.ExcludePatterns` is off, or another decorator replaced `IContentSoftLinkStatusService` after ours | Turn the feature on; register other decorators before `AddLinkStatus()` |
| Link text missing for some rows | Custom property type, or content deleted | Add an `ILinkTextResolver` for the type; deleted content falls back to the URL |
| Custom column shows "–" | The column threw | See the log warning for the exception |
