# wreq-ui

The web UI of [wreq](https://github.com/msforenter090/wreq), which keeps the requirements of software projects under control. It is a program of its own and uses only the API of wreq.

**State:** being built. Signing in, the account with the tokens for AI agents, and the list of projects work, and a project can be seen as a map. The list of items, their details in full and the forms follow. What the UI has to do is in the repository of wreq, in [`examples/wreq-ui`](https://github.com/msforenter090/wreq/tree/master/examples/wreq-ui).

## What has to be installed

- .NET 11 SDK, with the ASP.NET Core runtime
- [wreq](https://github.com/msforenter090/wreq) itself, with a user: its README says how to add one
- A browser from 2024 or newer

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
| `/account` | Your account: tokens for AI agents, and the password. The menu at your name leads there |

A new project needs a workflow. Load one with the command `seed-workflow` of wreq. To have a map to look at, load the requirements of wreq itself too: its README says how.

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

[MIT](LICENSE)
