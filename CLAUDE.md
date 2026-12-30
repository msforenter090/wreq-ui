# wreq-ui

The web UI of wreq (requirements management). A separate program that only talks to the wreq API, whose code is in its own
repository (https://github.com/msforenter090/wreq). See `README.md` for what it does and how to run it.

## Look up the requirements first
- Before you change behaviour, find the requirement and its acceptance criteria with the tools of the `wreq` MCP server, project `WREQUI`:
  `search_items` with a few words, then `get_item` with the id it gives. `describe_project` shows the types, statuses and paths to
  filter by. The tools only read. What the API itself must do is in project `WREQ`
- The server is part of the wreq API (http://localhost:5080/mcp) and set up in `.mcp.json`. If its tools are missing, ask the user to
  start the API (`dotnet run --project src/Wreq.Api` in the wreq repository) and to reconnect `wreq` in `/mcp`. It needs a token in the
  environment variable `WREQ_TOKEN`, which the user creates on the page **Account** of this UI; never ask for the token itself, or print it.
  Reconnecting does not help after a change of the token, only starting `claude` again; `claude mcp list` says why it does not connect
- Without it, read `examples/wreq-ui/seed.yaml` and `examples/wreq-ui/requirements/` in the wreq repository. These files are also where the
  requirements of this UI are changed

## Scope
- Done: signing in, the user's account with password and tokens for AI agents, project list with creating and deleting projects, map, 3D view and item list of a project with search, a details panel, a reading view for longer texts,
  creating and editing items with a live Markdown preview, status changes, adding and removing links, reviewing suspect links,
  version history
- Not possible yet: deleting items (the API cannot), uploading workflows
- Later: roles and access for clients, a page to manage users, baselines, bringing back an old version

## Stack
- .NET 11, Blazor (interactive server, no prerendering), Markdig, DiffPlex; 3d-force-graph and three.js for the 3D view; tests use xUnit, NSubstitute and bUnit
- Shared settings are in `Directory.Build.props` (nullable, warnings as errors, analyzers)

## Layout
- `src/Wreq.Web`: `Api/` has the client (`IWreqApi`) and its own models of the API's responses, `ProjectData` the lookups the
  pages share, `Map/MapLayout.cs` the positions of the map (plain C#, no Blazor), `Graph/GraphData.cs` what the 3D view draws,
  `Editing/ItemDraft.cs` what is typed into the form of an item (plain C#), `Comparing/` what differs between two versions (plain
  C#), `Components/` the pages
- `src/Wreq.Web/Session/` is about who is signed in: `SessionCookie` (the cookie, signing out, which addresses are open), `ApiSession` (the
  sign-in of one open page, and requests that wait for a new one), `SignInHandover` (gives the browser a new cookie after that)
- The only JavaScript is `Components/Shared/GraphView.razor.js`, which draws the 3D view, `wwwroot/theme.js`, which switches
  between light and dark, `wwwroot/reconnect.js` for the box shown when the server stops (in `App.razor`), and
  `wwwroot/preview.js`, which scrolls the preview along with the text beside it. `wwwroot/lib` has unchanged copies of the
  libraries it needs: never edit them, and update both the files and the versions in `README.md`
- `tests/Web` (project `Wreq.Web.Tests`): map layout, API client and Markdown unit tests, and page tests (bUnit) with `IWreqApi`
  mocked (`PageTests` for reading, `EditingTests` for writing items, `ProjectsTests`, `HistoryTests`, `ReviewTests`, `AccountTests`). They need
  `this.AddSignedInUser()`. Page tests render `Routes`, so that navigation goes through the router as in the browser.
  `Session/SignInTests` sends real requests to the whole program, because cookies and redirects do not exist in page tests

## Commands
- Build: `dotnet build`; test: `dotnet test`
- Run: `dotnet run --project src/Wreq.Web` (http://localhost:5090); the wreq API must be running
- Build and test while a copy of the UI is running, without touching its files: add `--artifacts-path <folder outside the repository>`

## Configuration
- `WreqApi:BaseUrl` (default `http://localhost:5080`), environment variable `WreqApi__BaseUrl`
- `AllowedHosts` accepts only localhost, because there is no HTTPS yet

## Rules
- Only call the API; never read its database or reference its projects. A change in the API's responses must be followed in
  `Api/ApiModels.cs`
- Every page needs a sign-in without saying so (fallback policy in `SessionCookie`). What is open to everyone says `AllowAnonymous`, and
  `SignInTests` has the complete list
- The token for the API is in the encrypted cookie and on the server, never in a page, an address, a log or an error message
- An open page is a connection and cannot set a cookie. So signing in and out are plain requests: `SignInPage` is the only page that is not
  interactive, and "Sign out" is a form with an antiforgery token
- All requests go through `WreqApi`. When the API answers 401, they wait in `ApiSession` until the user has signed in again in the box over
  the page (`SignInAgain`, in the layout), and are sent once more; pages do not have to do anything about it. Signing in itself must not wait there
- After a sign-in, go only to addresses of this site (`SessionCookie.LocalAddress`)
- Take item types, fields and links from the project's workflow; never hard-code names like `requirement`. The one exception is
  `LinkWords`: clearer panel headings for link types it knows (`derivesFrom`), and the link type's own words for all others
- The map draws no arrows between items in the same column, because they cross each other. The first link type a workflow declares
  from an item type to itself (`derivesFrom`) indents an item under its source when both are in the same path, with the dashed
  lines of a tree; every other such link is a label above the item
- The 3D view only draws: which nodes and links there are, and which are bright, is decided in `GraphData`, where tests reach it.
  Tests cannot see the drawing, so check changes to the script in a browser
- Whatever is closed on the map (path, item, branch) says how much it hides, and how much of that is suspect. Selecting an item
  opens everything above it (`MapState.Reveal`), and a search ignores what is closed
- The API checks everything that is written; the UI repeats no rule, but shows the API's messages at the field they are about
  (`WreqApiException.Errors`, by place: `fields.title`, `path`, `links.verifies[0]`)
- Every change sends the item's `Revision` as last read. On a conflict nothing is replaced silently: `ItemDraft.Rebase` keeps
  what the user typed, takes over the stored text for the rest, and the form shows both where they differ
- A review confirms the version that is on the screen (`ItemReview`), never simply the current one, so a change made in the meantime
  is not confirmed unseen. Old versions never change and are kept; the current one is read again after each change of the item
- `Comparison` shows Markdown as it was written: formatted, some changes would not be visible
- After a change the project is read again; the pages never patch their own copy
- Bind inputs with `@bind` (and `@bind:event="oninput"`), never with `value` and `@oninput`: without `@bind`, a late answer from
  the server overwrites letters typed in the meantime. Tests cannot see this
- An input's text reaches the server in one message, so `MaximumReceiveMessageSize` in `Program.cs` limits the length of a field
- Colors are variables at the top of `wwwroot/app.css`, each with a light and a dark value (`light-dark()`). Use those, and look at
  both themes after a change. `--blue` is a background for white text, `--link` is for blue text and lines. The 3D view is always dark
- Show item text through `MarkdownRenderer` only: it drops raw HTML, images and unsafe links. Its headings get numbered ids, never
  ids made from their text, which could clash with ids of the page
- A link to a heading needs the whole address before the `#`, because `<base href="/">` makes a bare `#id` lead to the start page
- The form of an item uses the whole page (`_wide` in `ProjectPage`) for documents and for what is edited while it is read; else it
  is beside the view. Going to another view always shows that view
- The address holds the view, selected item, path, type, search and the versions to compare; those (`from`, `to`) are dropped when
  another item or view is chosen. Blazor redraws a page only when a parameter changes, so read
  these as page parameters, not from `NavigationManager.Uri`
- Every behaviour change comes with a test
- Keep the build free of warnings (`TreatWarningsAsErrors` is on)
