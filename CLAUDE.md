# wreq-ui

The web UI of wreq (requirements management). A separate program that only talks to the wreq API, whose code is in its own
repository (https://github.com/msforenter090/wreq). Read-only for now. See `README.md` for what it does and how to run it.

## Scope
- Done: project list, map, 3D view and item list of a project with search, and a details panel
- Next: creating and editing items, then reviewing suspect links and version history
- Later: login, access for clients, baselines

## Stack
- .NET 11, Blazor (interactive server, no prerendering), Markdig; 3d-force-graph and three.js for the 3D view; tests use xUnit, NSubstitute and bUnit
- Shared settings are in `Directory.Build.props` (nullable, warnings as errors, analyzers)

## Layout
- `src/Wreq.Web`: `Api/` has the client (`IWreqApi`) and its own models of the API's responses, `ProjectData` the lookups the
  pages share, `Map/MapLayout.cs` the positions of the map (plain C#, no Blazor), `Graph/GraphData.cs` what the 3D view draws, `Components/` the pages
- The only JavaScript is `Components/Shared/GraphView.razor.js`, which draws the 3D view. `wwwroot/lib` has unchanged copies of the
  libraries it needs: never edit them, and update both the files and the versions in `README.md`
- `tests/Web` (project `Wreq.Web.Tests`): map layout, API client and Markdown unit tests, and page tests (bUnit) with `IWreqApi`
  mocked. Page tests render `Routes`, so that navigation goes through the router as in the browser

## Commands
- Build: `dotnet build`; test: `dotnet test`
- Run: `dotnet run --project src/Wreq.Web` (http://localhost:5090); the wreq API must be running
- Build and test while a copy of the UI is running, without touching its files: add `--artifacts-path <folder outside the repository>`

## Configuration
- `WreqApi:BaseUrl` (default `http://localhost:5080`), environment variable `WreqApi__BaseUrl`
- `AllowedHosts` accepts only localhost, because there is no login yet

## Rules
- Only call the API; never read its database or reference its projects. A change in the API's responses must be followed in
  `Api/ApiModels.cs`
- Take item types, fields and links from the project's workflow; never hard-code names like `requirement`. The one exception is
  `LinkWords`: clearer panel headings for link types it knows (`derivesFrom`), and the link type's own words for all others
- The map draws no arrows between items in the same column, because they cross each other. The first link type a workflow declares
  from an item type to itself (`derivesFrom`) indents an item under its source when both are in the same path, with the dashed
  lines of a tree; every other such link is a label above the item
- The 3D view only draws: which nodes and links there are, and which are bright, is decided in `GraphData`, where tests reach it.
  Tests cannot see the drawing, so check changes to the script in a browser
- Whatever is closed on the map (path, item, branch) says how much it hides, and how much of that is suspect. Selecting an item
  opens everything above it (`MapState.Reveal`), and a search ignores what is closed
- Show item text through `MarkdownRenderer` only: it drops raw HTML, images and unsafe links
- The address holds the view, selected item, path, type and search. Blazor redraws a page only when a parameter changes, so read
  these as page parameters, not from `NavigationManager.Uri`
- Every behaviour change comes with a test
- Keep the build free of warnings (`TreatWarningsAsErrors` is on)
