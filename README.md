# wreq-ui

The web UI of [wreq](https://github.com/msforenter090/wreq), which keeps the requirements of software projects under control. It is a program of its own and uses only the API of wreq.

**State:** being built. Signing in, the account with the tokens for AI agents, and the list of projects work. The items of a project can be seen as a map, a list or a tree in 3D, searched and read, and their status can be changed. The forms to create and edit items follow. What the UI has to do is in the repository of wreq, in [`examples/wreq-ui`](https://github.com/msforenter090/wreq/tree/master/examples/wreq-ui).

## What has to be installed

- .NET 11 SDK, with the ASP.NET Core runtime
- [wreq](https://github.com/msforenter090/wreq) itself, with a user: its README says how to add one
- A browser from 2024 or newer. The 3D view also needs WebGL, which nearly every browser has

## Start

Start wreq first, then the UI:

```sh
dotnet run --project src/Wreq.Web
```

The UI is then at http://localhost:5090. Sign in with the email address and the password that you have given to wreq.

| Page | For |
|---|---|
| `/` | All projects: open, create or delete one |
| `/projects/{key}` | The map of a project: the types of its workflow, and below them the items of each path with what links to them |
| `/projects/{key}/items` | The same items as a list, limited to a path, a type, or those that nothing links to yet |
| `/projects/{key}/3d` | The whole project as a tree in space. Drag to turn it, use the wheel to zoom, and click a dot for its details |
| `/projects/{key}/read?item={id}` | The texts of one item in full width, with a table of contents. **Read** in the details leads there |
| `/account` | Your account: tokens for AI agents, and the password. The menu at your name leads there |

The search box is in every view, and what is shown is in the address. So an address can be a bookmark, or be sent to somebody.

A new project needs a workflow. Load one with the command `seed-workflow` of wreq.

To have something to look at, stop wreq and run `scripts/reseed.sh` in its repository. It makes a new database with two projects, the requirements of wreq and those of this UI. It keeps the users, and the old database as a file beside it.

## Settings

As an environment variable, or with `--` behind the command:

| Environment variable | On the command line | Without it |
|---|---|---|
| `WreqApi__BaseUrl` | `--WreqApi:BaseUrl=http://localhost:5081` | `http://localhost:5080` |
| `ASPNETCORE_URLS` | `--urls http://localhost:5091` | `http://localhost:5090` |

## Only on this computer

The UI only answers requests for `localhost` or `127.0.0.1`, because there is no HTTPS yet: on a network, passwords could be read on their way.

Your sign-in is in an encrypted cookie. The keys for it are in `~/.aspnet/DataProtection-Keys`. Without them, everybody has to sign in again.

## Tests

```sh
dotnet test
```

## License

[MIT](LICENSE). The 3D view is drawn with [3d-force-graph](https://github.com/vasturiano/3d-force-graph), which is part of this repository. Its license, and those of what it contains, are in [`LICENSES.txt`](src/Wreq.Web/wwwroot/lib/3d-force-graph/LICENSES.txt).
