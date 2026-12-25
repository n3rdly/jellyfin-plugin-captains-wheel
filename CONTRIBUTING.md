# Contributing

See [docs/architecture.md](docs/architecture.md) for how the plugin works and where things are.

## Build and test

You need the .NET 10 SDK and Node.js 22 (22.22.2 or newer).

```sh
dotnet test                                                   # everything in C#
dotnet test --filter "Category!=Integration&Category!=Smoke"  # only the fast unit tests

npm ci --ignore-scripts                                       # once
npm run lint                                                  # scripts and styles
npm test                                                      # the web pages
```

| Tests | What they cover |
| --- | --- |
| Unit | Single classes, without Jellyfin |
| `Category=Integration` | Complete HTTP requests and the life of a spin, with a mocked Jellyfin and a fake ffmpeg |
| `Category=Smoke` | A real video. Skipped without an ffmpeg that has libass |
| `tests/page` | The wheel, the filters, Play and the settings page, in a simulated browser |

GitHub runs all of this on every push, and checks the packages for known vulnerabilities every week.
How the pages look and how real TV apps behave isn't tested, so try those yourself if you change them.

## Conventions

- The layout and code style are those of Jellyfin's
  [plugin template](https://github.com/jellyfin/jellyfin-plugin-template) and
  [web client](https://github.com/jellyfin/jellyfin-web). Warnings are errors.
- Name things for what they're for. Services are named after their type (`_libraryManager`), booleans start
  with `is`, `has` or `can`, and asynchronous methods end in `Async`.
- Comments are for the why. Public classes need doc comments, or the build fails.
- Don't swallow errors. Catch what you can handle, and log it. Only catch everything where the plugin runs
  inside Jellyfin's own requests or in the background, because it must never break Jellyfin.
- If the parental controls can't be read, the wheel has to stop working. Never fall back to showing
  everything.
- Don't trust input, including files and the titles in the library. The classes in `Api/Models` validate
  requests. Titles are set as text and never as HTML, are cleaned before they go into a video script, and
  never become part of a command.
- Don't change the `JsonPropertyName` attributes. They're the names in files people already have.
- Packages and actions are pinned to exact versions and updated by hand. The npm packages are only for
  development. Nothing third-party ships with the plugin, except its font.

## Making a release

1. Raise the version in `build.yaml` and `Directory.Build.props`.
2. Describe the changes in `CHANGELOG.md`, and in one line in `build.yaml`.
3. If you changed the plugin's name or the pictures in `Resources/tv`, raise `CurrentAppearanceVersion` in
   `SpinVideoItems.cs` and `CurrentPlaylistVersion` in `TileStateStore.cs`. Otherwise, existing accounts
   keep the old ones.
4. Commit and push, then push a tag with the version: `git tag v1.2.3 && git push origin v1.2.3`.

GitHub then tests the version, builds the package and adds it to the plugin repository. To only build the
package, run `scripts/package.sh`. It needs `pip install jprm==1.1.0`.
