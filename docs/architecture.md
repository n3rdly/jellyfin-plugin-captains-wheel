# Architecture

## Three ways to the wheel

1. **The page** at `/CaptainsWheel` is the actual wheel. The plugin serves it.
2. **Jellyfin's web client**, which the phone and desktop apps wrap, shows a tile on the home screen.
   A script that the plugin adds to the web client opens the page on top of it.
3. **TV apps** cannot open web pages. For them the plugin picks a movie, makes a video of the wheel
   landing on it, and presents both as one movie in two parts. Roku and Apple TV cannot play that, so
   they get a playlist with the same two items.

All of them get their titles from `WheelLibrary`, the only place that applies the parental controls. TV
apps only get movies.

What has been watched, and which episode is next, comes from Jellyfin: the wheel uses the same queries as
its own "Next Up".

## Folders

`Jellyfin.Plugin.CaptainsWheel`:

| Folder | Purpose | Start reading at |
| --- | --- | --- |
| `Api` | Serves the page, the titles and the settings | `WheelControllerBase` |
| `Titles` | Finds the movies and TV shows on an account's wheel, and the episodes to start with | `WheelLibrary` |
| `ParentalControls` | Stores what is off the wheel, for everyone and for each account | `ControlStore` |
| `HomeScreen` | Adds the tile to each client and handles the requests that follow | `TileFilter` |
| `Spins` | Decides which spin an account can play, and makes new ones | `SpinStore` |
| `Spins/Rendering` | Renders the videos | `SpinVideoRenderer` |
| `WebClient` | Adds the script and style to Jellyfin's web client | `WebClientInjector` |

`Jellyfin.Plugin.CaptainsWheel/Resources`, which is embedded in the assembly:

| Folder | Purpose |
| --- | --- |
| `page` | The page. `main.js` runs it, `wheel.js` draws, `filter.js` holds what people chose to spin, `session.js` sends requests |
| `client` | What is added to Jellyfin's web client |
| `dashboard` | The plugin's settings page in the Dashboard, with the parental controls |
| `tv` | Images of the tile, and the font for the videos |

Files in `page` and `client` are only served if they are listed in `Api/WebAssets.cs`. Jellyfin itself
serves the ones in `dashboard`, which `Plugin.cs` lists.

## The life of a spin on a TV

1. `PrepareSpinsTask` runs at startup and every hour. `SpinProducer` renders a video for each account,
   and another one in reserve.
2. A client requests the home screen. `TileFilter` adds the tile to Jellyfin's response.
3. Someone opens the tile and presses Play. The client plays the spin video and requests its second
   part. `TileFilter` responds with the winning movie, without anything that would reveal it.
4. Jellyfin reports the playback to `SpinStore`. The next time the tile is opened, the reserve takes
   the place of the video, and a new one is rendered.

A spin is discarded when the parental controls change, even if its winner is still allowed, because
other titles go past in the video. See `SpinPolicy`.

## Settings

`settings.js` talks to `WheelSettingsController`, which requires Jellyfin's administrator policy for
every action. The settings are deliberately not in Jellyfin's own plugin configuration: that starts
over with the defaults if its file is damaged, which would lift all parental controls.

## Saved files

Relative to Jellyfin's data folder. They have the plugin's name from before version 1.6, because a new
one would lose everybody's settings:

| Path | Content | If it is damaged |
| --- | --- | --- |
| `plugins/configurations/movie-wheel.json` | Parental controls | The wheel stops working |
| `plugins/configurations/movie-wheel-tv.json` | Whether tiles are on, and the created playlists | The tile is not shown |
| `data/movie-wheel/<account>/` | Videos, images, and `spins.json` that describes them | New videos are made |
