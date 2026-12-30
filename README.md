# wreq-ui

The web UI of [wreq](https://github.com/msforenter090/wreq), a requirements management platform. It is a separate program that
only talks to the wreq API.

- **Signing in:** with the email address and password of a user of wreq. Afterwards the page you asked for opens. If the sign-in ends
  while a page is open, a box asks for the password, and nothing on the page is lost
- **Account:** behind your name at the top right. Change your password, and create or withdraw the tokens with which AI agents read
  the requirements
- **Projects:** the list of projects; a project opens on its map. A new one needs a name, a key and one of the workflows the API
  has. Deleting one is permanent, so you type its key to confirm
- **Map:** the workflow's item types and links on top, and below them the items grouped by path. Open a path, a requirement
  and its acceptance criteria to follow the links. A requirement that derives from another is indented under it, in a
  branch that can be closed; when the other one is in a different path, a label above the requirement names it and takes you
  there. Suspect links are red
- **3D:** the whole project as a tree you can turn: the project in the middle, a branch per path, and every item under the one
  it links to. The more depends on an item, the larger its dot. Needs a browser with WebGL
- **Items:** a path tree, search, a type filter, and a filter for items nothing links to yet
- **Details:** the fields and links of the selected item, and its status, which can be changed right there
- **Review:** the items that changed since the links to them were reviewed, with what is different. Each link that still fits is
  confirmed with "Still valid"; the item it comes from can be edited beside the change
- **History:** the versions of an item, with what changed between any two of them, or one old version in full
- **Reading:** "Read" opens the Markdown texts of an item in full width, with a table of contents
- **Creating and editing:** a form with the fields the project's workflow declares, with a preview for Markdown. In full width the
  preview is beside the text and follows while typing; documents open that way. A new item
  can be started from the one it belongs to ("Add acceptance criterion"), and is stored together with its link. Links between
  existing items can be added and removed
- **Nothing gets lost:** what the API refuses is explained at the field, and unsaved text is not dropped without asking. If
  the item was changed elsewhere in the meantime, both texts are shown before anything is replaced
- **Light and dark:** follows the computer until you choose with the button at the top right; the choice is kept in the browser
- The address holds the view, the selected item, the versions to compare and the filters, so bookmarks and the back button work

Items cannot be deleted yet; set the status to `obsolete` if the workflow has it.

## Running it

Prerequisites: the .NET 11 SDK with the ASP.NET Core targeting pack. On Arch Linux:
`sudo pacman -S dotnet-sdk aspnet-runtime aspnet-targeting-pack`.

The UI needs a running wreq API. Clone both repositories, next to each other or anywhere else:

```sh
git clone git@github.com:msforenter090/wreq.git
git clone git@github.com:msforenter090/wreq-ui.git
```

In the `wreq` folder, load the example projects and add yourself as a user, once. It asks for a password with at least 12 characters:

```sh
scripts/reseed.sh
dotnet run --project src/Wreq.Api -- add-user <email> "<name>"
```

Then start the API there (http://localhost:5080):

```sh
dotnet run --project src/Wreq.Api
```

And the UI in the `wreq-ui` folder. It opens http://localhost:5090 in the browser, where you sign in:

```sh
dotnet run --project src/Wreq.Web
```

To use an API at another address, set `WreqApi__BaseUrl`. The UI accepts only requests to `localhost`: there is no HTTPS
yet, so do not expose it to a network. Passwords could be read on their way.

Tests: `dotnet test`

## Requirements for AI agents

The requirements of this UI are in wreq, in the example project `WREQUI`, and Claude Code can read them through wreq's MCP server
while it works on the code:

1. Start the wreq API, and leave it running
2. Create a token: in this UI, click your name, then **Account** and **New token**. Put it in the environment variable `WREQ_TOKEN`,
   for example in `~/.bashrc`, and open a new terminal: `export WREQ_TOKEN=<token>`. One token is enough for both repositories
3. Start `claude` in this folder, in that terminal. It finds the server in `.mcp.json` and asks whether to use it: allow it
4. Type `/mcp` to check: `wreq` is listed as connected, with 5 tools
5. Ask, for example, "What does WREQUI require for deleting a project?"

If the API runs at another address, change it in `.mcp.json` too. If it does not connect, `claude mcp list` says what is wrong, and
[wreq](https://github.com/msforenter090/wreq#if-it-does-not-connect) what to do about it. More about the server, and how to connect
other programs: [wreq](https://github.com/msforenter090/wreq#use-it-from-an-ai-agent).

## Libraries in this repository

The 3D view uses [3d-force-graph](https://github.com/vasturiano/3d-force-graph) 1.80.3 and, for the glow,
[three.js](https://threejs.org) 0.187.0. Both have the MIT license too; their files are unchanged copies from npm in
`src/Wreq.Web/wwwroot/lib`, so the UI works without internet access.

## License

MIT, see [LICENSE](LICENSE).
