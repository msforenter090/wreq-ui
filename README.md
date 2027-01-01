# wreq-ui

The web UI of [wreq](https://github.com/msforenter090/wreq), which keeps the requirements of software projects under control. It is a program of its own and uses only the API of wreq.

**State:** being built. Signing in, the account with the tokens for AI agents, and the list of projects work. The items of a project can be seen as a map, a list or a tree in 3D, searched and read. Items can be created and edited, linked with each other, and get another status. All versions of an item can be read and compared, suspect links can be reviewed, and obsolete items can be removed. What the UI has to do is in the repository of wreq, in [`examples/wreq-ui`](https://github.com/msforenter090/wreq/tree/main-v2/examples/wreq-ui).

## This branch

`main-v2` is the second version of the web UI, written again from the beginning. It came to be like this:

1. The first version is on the branch `main`. An AI agent built it together with the author, one step at a time. The requirements and decisions for it were kept in wreq itself.
2. On 31 December 2026 a second agent was asked to build wreq and its web UI again. It was a trial: how does a new agent do when it starts with better conditions? It worked from what was written in wreq, which was the requirements, the decisions and the advice of the first agent, and from written answers to its questions. It was told not to look at the code of the first version. The requirements were corrected first, and the API was allowed to change.
3. The second agent worked in repositories of its own. On 1 January 2027 its commits were copied to this one, one by one, on top of the first commit of `main`. That first commit already has a small UI of the first version, which the next commit replaces.

**The main branches are never merged into one another.** `main` is version 1, `main-v2` is version 2, and a next one would be `main-v3`. They have only the first commit in common, and are different programs for the same purpose.

A change of this version starts from `main-v2` and goes back to `main-v2`. GitHub suggests `main` for a pull request, so choose `main-v2` as its base. The branch `main-v2` of [wreq](https://github.com/msforenter090/wreq/tree/main-v2) belongs to this one.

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
| `/projects/{key}/history?item={id}` | The versions of one item, with who made and approved them, and what is different between two of them. **History** in the details leads there |
| `/projects/{key}/review` | The links that are suspect, because the item they point to has changed since somebody looked at them. Each one is shown with what has changed, and can be confirmed with **Still valid** |
| `/account` | Your account: tokens for AI agents, and the password. The menu at your name leads there |

The search box is in every view, and what is shown is in the address. So an address can be a bookmark, or be sent to somebody.

**New item** is in every view too, and **Edit** in the details of a draft. There are also buttons such as **Add acceptance criterion**, which store the new item together with its link. The form opens beside the view, or in full width with a preview of the text beside it. Which fields it has follows from the workflow. When somebody else has changed the item in the meantime, nothing is overwritten, and the form shows both texts.

Beside the status of an item are buttons such as **Send to review** and **Approve**, for the steps that the workflow of the project allows. Only a draft can be edited. To change an approved item, move it to draft: this starts its next version. **Make obsolete** asks first, because it is final.

An obsolete item has the button **Remove** in its details. Its links go with it, and it cannot be brought back. An item that another one needs has to stay, and the page says which one that is.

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
