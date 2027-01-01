# wreq-ui

The web UI of wreq: Blazor pages that run on the server. The API is in the repository `wreq`, and the UI knows nothing of wreq but its HTTP API.

What the UI must do is in the repository of wreq, in `examples/wreq-ui/seed.yaml` and `examples/wreq-ui/requirements/`; decisions are there too (`ADR-…`). Read the requirement before you change the code. `status: approved` means agreed and built. A path with `planned` means wanted, but not now.

## This branch

`main-v2` is the second version of the web UI. The first one is on `main`. On 31 December 2026 a second agent wrote this one again from the beginning, as a trial: from the requirements, decisions and advice in wreq, and without the code of the first version. Its commits were then copied here, on top of the first commit of `main`. `README.md` has the whole story.

- **Never merge `main`, `main-v2` or a later `main-v3` into one another**, in any direction, and no branch of one version into another version. They are different programs that have only their first commit in common.
- A branch for a change starts from `main-v2` and goes back to it. GitHub suggests `main` as the base of a pull request: it has to be `main-v2`.
- This branch belongs to `main-v2` of `wreq`. Where this file or the README speaks of `wreq`, that branch is meant.

## Rules of the author

- A question or an agreement is not yet the order to build something. Say what you would do, and ask.
- Commit and push only when asked. Each feature has its own branch, and the author merges.
- C# and Blazor. No Python, no TypeScript, and only a few lines of JavaScript, where a page cannot do without. Dependency injection everywhere.
- Tests mock the API, and check which method was called, with what, and how many times.
- `README.md` and this file are kept up to date.
- The repository is public: no email address, token or path of someone's computer in it.

## How the code is built

| Folder in `src/Wreq.Web` | Has |
|---|---|
| `Api` | The requests to the API, and the UI's own models of the answers |
| `Auth` | The sign-in: cookie, session of an open page, signing out |
| `Projects` | A project as it was read: all items and links, what is found in it, its address, and the words for the names in its workflow |
| `Editing` | An item in a form: what was typed, and how it is compared with a change that was made elsewhere |
| `History` | The versions of an item, and what is different between two of them |
| `Texts` | Markdown, made into safe HTML with Markdig |
| `Map` | What there is to draw on the map, without drawing it |
| `Graph` | What there is to draw in the 3D view, without drawing it |
| `Components/Pages` | The pages, and the boxes that belong to one page |
| `Components/Shared` | What several pages use |
| `Components/Layout` | What is around each page |
| `wwwroot` | `app.css`, `theme.js` (colors, before the page is drawn), `start.js` (everything else in the browser), and `lib` with the library for 3D |

`WebApp.cs` puts it all together.

- The UI repeats no rule of the API. It sends what was typed, and shows the message of the API at the field it is about. When a message has no field, change the API.
- Pages use `IProjectApi`, `IAccountApi` and so on. An `ApiResult` has a value or an `ApiError`. That the API refuses something or does not run is no exception.
- A page that reads something uses `Loaded`, which shows failures and "Try again". A page that sends something uses `ApiForm` with fields: `TextField`, `MarkdownField`, or another `FormField`. After a change, read the list again (ADR-6). When `Loaded` is asked twice, only the newer answer counts.
- `ApiConnection` sends a refused request again after the user has signed in again. No page has to think of it. A new class for a part of the API uses `ApiConnection`, never `ApiClient`.
- **The token never gets to the browser** (ADR-5): not into a page, an address, a script or a log. An open page cannot change the cookie, so it sends a ticket (`SignInTickets`).
- How long a sign-in lasts is a rule of the API. The cookie lasts longer, and each page that is loaded asks the API.
- A page is closed until it says otherwise (`Components/Pages/_Imports.razor`). `SiteTests` has the list of the open ones.
- Pages are not drawn on the server first (`prerender: false`), because then everything would be read twice. Pages that change the cookie are answers to plain requests: `[ExcludeFromInteractiveRouting]`.
- What a component calls after an event must be an `EventCallback`, not a `Func`. Only then does Blazor draw the parent again.
- A page about a project reads all of it with `IProjectReader`, and gets a `ProjectContent`. That is never corrected, but read again (ADR-6).
- All views of a project are one page (`ProjectPage`, `ProjectViews`), so another view reads nothing again. What is limited and selected is only in the address (REQ-29): make each link from `ProjectAddress`, `Address with { … }`.
- Tools that belong to one view are in its `SectionContent` named `tools`, and appear in the bar.
- The search runs on what was read (`ItemFilter`), and has to find the same as the API.
- `FormattedText` is the only place that makes HTML from a text, and links in it are written by `SafeLinks`. Never use `MarkupString` anywhere else (REQ-16).
- A link on the page selects an item. A click on the map shows its effect at once and changes the address afterwards; `MapView` tells the two ways apart.
- How the map is made is in `examples/wreq-ui/docs/drawing-a-project.md`. `ProjectMap` knows where an item belongs, `MapState` what is open, and `MapLayout` what there is to draw. Rules belong there and not into `MapView.razor`. The lines are borders in `app.css`, because only the browser knows how high a box is.
- The 3D view: `GraphData` decides what there is and what stays bright, `GraphView.razor.js` only draws it, and `GraphView.razor` loads both the script and the library when the view is opened. An error in the script must not end the page (REQ-14). Tests see only what the script is asked for, so look at every change of it in a browser, also with the setting for less motion.
- `lib/3d-force-graph` is unchanged from npm. A new version needs a new `LICENSES.txt`, because it contains other packages.
- An input is bound with `@bind`, in a field for forms to `TypedField.Text`. With `value` and `@oninput`, or with the parameter itself, letters get lost when somebody types fast. Tests do not see that, only a browser does.
- The form for an item (`ItemForm`) is made from the workflow. `ProjectViews` keeps its `ItemDraft`, so it stays open when the view beside it changes. When something was typed, `NavigationLock` asks before another item is selected (REQ-23), and the map must not show a click before that (`MapView.HasToAsk`).
- `start.js` sends the text of a `textarea` only after a pause, or before the next click, because it always travels as a whole. It can have 900 KB (REQ-26), which `WebApp.MaxMessageBytes` allows.
- A change is sent with the revision that the user has seen. When somebody else was faster (`ApiError.IsChangedElsewhere`), read the project again and say so. `StatusSteps` shows how, and `ItemDraft.GoOnFrom` for a form. For a link it is the version of its target.
- The history (`HistoryView`) is only about the versions that the address names, and reads them from the API when they change. `TextDiff` compares two texts, first by lines, then by words, and knows nothing of the page. `ChangedFields` shows the result, also in the review.
- The review (`ReviewView`): `ReviewList` decides which links are listed, which one is open, and which one comes next. A link is confirmed at the version that was on the screen, and only after its difference was shown. Never add a button for several links (REQ-35).
- An item can be gone when the project is read again. What keeps the id of an item meanwhile, such as a form or a box, asks with `ProjectContent.Find`, and not with `Content[id]`. After removing one, change the address first and then read the project again (`ProjectViews.LeaveRemovedAsync`).
- In a place where every space counts (`white-space: pre-wrap`), Razor must not add any: look at it in a browser after a change.
- A color has one name in `app.css`, with a light and a dark value. `ColorTests` checks that, and that it can be read.
- The browser refuses everything from other servers, and scripts that are not files of the UI (`AddSafetyHeaders`). So no `<script>` with code and no `onclick="..."` in a page.
- Names of item types, fields, roles and links are never in the code, except for the words of `derivesFrom` (REQ-28). The four statuses are the same in every project. What can follow a status is in the workflow (`Workflow.NextOf`), and `StatusSteps` has the words for each step.
- Times are shown in the time zone of the server, which is the computer of the user. When the UI runs elsewhere one day, only `Time.razor` has to change.
- Comments say why, not what.

## A change

1. Find the requirement. If there is none, propose one with its criteria.
2. Write the test, and name the criterion in it: `// AC-58`.
   A project for a test is made with `SmallProject`. `PageTest.OpenProject` opens its page by the address, so links to other views work too.
3. See the new test fail once: break the code on purpose and look whether it notices.
4. **Try it in a real browser.** Tests of components do not notice when Blazor does not draw something again, or when the browser refuses a script.
5. When the API changes too, change it in the same step, on a branch with the same name.
6. When a requirement is done, set it and its criteria to `status: approved` in the seed file in the repository of wreq. It counts when the author merges.

## Try it without disturbing anyone

Ports 5080 and 5090 belong to the author. Use others, and never stop a program that you did not start. The `CLAUDE.md` of wreq says how to start the API with a database of its own:

```sh
WreqApi__BaseUrl=http://localhost:5081 dotnet run --project src/Wreq.Web -- --urls http://localhost:5091
```
