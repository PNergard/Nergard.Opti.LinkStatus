# Nergard.Opti.LinkStatus

A broken-links report for **Optimizely CMS 13.1+** (.NET 10), with exclude patterns that take effect without a restart.

Optimizely's built-in Link Validation job finds broken links, but its report only shows URLs. Link status shows **the link text and where the link sits** ("Main body", "Teaser › Link"), so editors can find the link and fix it.

## Features

- **Report** in the left rail of edit mode: filter by status, domain, page, age and language; sort; page through results.
- **Link text and location** for rich text, link collections, URL properties and blocks.
- **Exclude patterns:** admins add regex patterns for links the server can never check (intranet systems, SSO sites), with a live preview of what they match. Patterns apply at once, in this report, in Optimizely's own Link Status report and in the dashboard gadget.
- **Acknowledge:** hide a known broken link until its status changes. "Only acknowledged" shows the acknowledged links as a separate list.
- **Export** to CSV and Excel (no extra dependencies).
- **Extensible:** custom columns (for example an owner), host filters, export formats, link text for custom property types, and a query API for things like reminder mails.

## Requirements

- Optimizely CMS 13.1 or later (`EPiServer.CMS` 13.x) on .NET 10. The package builds against 13.1 so it works on any 13.x site, but run your site on 13.7 or later: earlier 13.x versions pull in dependencies with known vulnerabilities (SixLabors.ImageSharp, System.Security.Cryptography.Pkcs). Building this project on its own shows those warnings; that is expected.
- Optimizely's **Link Validation** scheduled job must run. Link status reads its results and does not check links itself.
- Nothing else: no database migrations (data is stored in DDS), no host CSS or JS.

## Install

The tool is shared as source. Reference the project from your site:

```xml
<ItemGroup>
  <ProjectReference Include="..\..\Nergard.Opti.LinkStatus\Nergard.Opti.LinkStatus.csproj" />
</ItemGroup>
```

Then register it after `AddCms()`:

```csharp
using Nergard.Opti.LinkStatus;

services.AddCms();
services.AddLinkStatus();
```

Start the site, run the **Link Validation** job once (Admin → Scheduled jobs), and open **Link status** in the left rail, or browse to `/nergard/linkstatus`.

## Configure (optional)

From code:

```csharp
services.AddLinkStatus(o =>
{
    o.Theme = LinkStatusTheme.Light;                 // default Dark
    o.PatternEditorRoles = ["WebAdmins"];
    o.Features.ExportExcel = false;
    o.Columns.Add("Owner", content => (content as IOwnedPage)?.Owner?.Name);
    o.SeedPatterns.Add(new("Webmail", @"^https?://outlook\.office\.com([:/?#]|$)"));
});
```

Or from `appsettings.json`, under `Nergard:LinkStatus`.

## Access

- `AllowedRoles` (default WebEditors, WebAdmins, Administrators) can use the report and acknowledge links.
- `PatternEditorRoles` (default WebAdmins, Administrators) can edit exclude patterns. Everyone else sees them read-only.
- The report does **not** check Optimizely access rights on the pages it lists: everyone in `AllowedRoles` sees broken links on all pages. If editors should only see pages they can read, add an `IBrokenLinkFilter`. See the example in [`docs/integration.md`](docs/integration.md#6-other-extension-points-optional).
- Acknowledging a link hides it for everyone, not just for the user who acknowledged it.

## Troubleshooting

| Symptom | Fix |
|---|---|
| Report is empty | Run the Link Validation job |
| No "Link status" in the left rail | Check that the user is in `AllowedRoles` and that `AddLinkStatus()` is called |
| Page shows without Optimizely's rail | Call `AddCms()` before `AddLinkStatus()` |
| "Above the configured limit" | Add exclude patterns, or raise `MaxBrokenLinks` |

## More

See [`docs/integration.md`](docs/integration.md) for every option, the extension points and full troubleshooting.

## License

[MIT](LICENSE)

The bundled Inter font (`wwwroot/fonts/InterVariable.woff2`) is © The Inter Project Authors and licensed under the [SIL Open Font License 1.1](wwwroot/fonts/OFL.txt).
