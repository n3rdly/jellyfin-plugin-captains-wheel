# Contributing

[docs/architecture.md](docs/architecture.md) explains how the plugin works and where to find things.

## Build and test

You need the .NET 10 SDK and Node.js 22.22.2 or newer.

```sh
dotnet test                             # everything in C#
dotnet test --filter "Category!=Integration&Category!=Smoke"  # only the fast unit tests

npm ci --ignore-scripts                 # once
npm run lint                            # scripts and styles
npm test                                # the web pages
```

| Tests | What they cover |
| --- | --- |
| Unit | Single classes: parental controls, saved files, spin motion, video script |
| `Category=Integration` | Complete HTTP requests to the plugin, and the life of a spin, with a mocked Jellyfin and a fake ffmpeg |
| `Category=Smoke` | A real video with a real ffmpeg. Skipped if there is none with libass |
| `tests/page` | The odds, that the wheel stops at the right movie, and the settings page in a simulated browser (jsdom) |

The workflow runs all of this, the linters and a check for known vulnerabilities on every push.

Not covered: how the pages look, and real TV apps. Check those by hand if you change them.

## Conventions

**Follow Jellyfin.** The layout, `.editorconfig` and analyzers are those of
[Jellyfin's plugin template](https://github.com/jellyfin/jellyfin-plugin-template), and warnings are
errors. Scripts use the recommended rules of ESLint and the code style of
[jellyfin-web](https://github.com/jellyfin/jellyfin-web), and styles the standard rules of stylelint.

**Names** say what something is for. Services are named after their type (`_libraryManager`), booleans
start with `is` or `has`, and asynchronous methods end in `Async`.

**Comments** explain why, not what. Everything public has a doc comment.

**Errors** are never swallowed. Catch only what you can handle, and log what you catch. Catching
everything is only right where the plugin runs inside one of Jellyfin's own requests or in the
background: an error of the plugin must never break Jellyfin.

**Parental controls fail closed.** If they cannot be read, the wheel stops working. It must not show
everything.

**Input is untrusted.** That includes requests, file contents, and titles from the library. Requests are
validated by ASP.NET Core, with the rules on the classes in `Api/Models`. Titles are
set as text and never as HTML, cleaned before they go into a video script, and never become part of a
command.

**Saved files stay readable.** The `JsonPropertyName` attributes hold the names in files that people
already have. Tests with files from older versions guard them.

**Packages** are pinned to exact versions, and so are the actions in the workflow. Renovate proposes
updates, and the build reports known vulnerabilities. The npm packages are only for development: the
plugin ships without any third-party code except its font.

## Making a release

1. Raise the version in `build.yaml` and `Directory.Build.props`.
2. Describe the changes in `CHANGELOG.md`, and in one line in `build.yaml`.
3. If you changed the plugin's name or the pictures in `Resources/tv`, also raise `CurrentAppearanceVersion` in
   `SpinVideoItems.cs` and `CurrentPlaylistVersion` in `TileStateStore.cs`. Existing accounts keep the
   old ones otherwise.
4. Commit, then push a tag with the version, for example `git tag v1.6.0 && git push origin v1.6.0`.

The release workflow tests it, builds the package and publishes both the package and the manifest of the
plugin repository. To only build the package, run `scripts/package.sh`. It needs
`pip install jprm==1.1.0`.
