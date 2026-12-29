# wreq-ui

The web UI of wreq, a requirements management platform. It is a separate program that only talks to the wreq API.
Read-only so far.

- **Projects:** the list of projects; a project opens on its map
- **Map:** the workflow's item types and links on top, and below them the items grouped by path. Open a path, a requirement
  and its acceptance criteria to follow the links. A requirement that derives from another is indented under it, in a
  branch that can be closed; when the other one is in a different path, a label above the requirement names it and takes you
  there. Suspect links are red
- **3D:** the whole project as a tree you can turn: the project in the middle, a branch per path, and every item under the one
  it links to. The more depends on an item, the larger its dot. Needs a browser with WebGL
- **Items:** a path tree, search, a type filter, and a filter for items nothing links to yet
- **Details:** the fields and links of the selected item
- The address holds the view, the selected item and the filters, so bookmarks and the back button work

Next: creating and editing items, then reviewing suspect links and version history.

## Running it

Prerequisites: the .NET 11 SDK with the ASP.NET Core targeting pack. On Arch Linux:
`sudo pacman -S dotnet-sdk aspnet-runtime aspnet-targeting-pack`.

Start the wreq API first, in the `wreq` repository (http://localhost:5080):

```sh
dotnet run --project src/Wreq.Api
```

Then, in this folder, start the UI and open http://localhost:5090:

```sh
dotnet run --project src/Wreq.Web
```

To use an API at another address, set `WreqApi__BaseUrl`. The UI accepts only requests to `localhost`: there is no login
yet, so do not expose it to a network.

Tests: `dotnet test`

## Libraries in this repository

The 3D view uses [3d-force-graph](https://github.com/vasturiano/3d-force-graph) 1.80.3 and, for the glow,
[three.js](https://threejs.org) 0.187.0. Both have the MIT license; their files are unchanged copies from npm in
`src/Wreq.Web/wwwroot/lib`, so the UI works without internet access.
