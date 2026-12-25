# Architecture

## Three ways to the wheel

1. **The page** at `/CaptainsWheel` is the actual wheel.
2. **Jellyfin's web client,** which the phone and desktop apps wrap, shows a tile on the home screen. A
   script that the plugin adds to the web client opens the page on top of it.
3. **TV apps** cannot open web pages. For them the plugin picks a movie, makes a video of the wheel
   landing on it, and presents both as one movie in two parts. Roku and Apple TV cannot play that, so
   they get a playlist with the same two items.

All of them get their titles from `WheelLibrary`, the only place that applies the parental controls. What
has been watched, which episode is next and what is in a library comes from Jellyfin's own queries.

## Folders

`Jellyfin.Plugin.CaptainsWheel`:

| Folder | Purpose | Start reading at |
| --- | --- | --- |
| `Api` | Serves the page, the titles and the settings | `WheelControllerBase` |
| `Titles` | Finds the titles on an account's wheel, and the episodes to start with | `WheelLibrary` |
| `ParentalControls` | Stores what is off the wheel, for everyone and for each account | `ControlStore` |
| `HomeScreen` | Adds the tile to each client and handles the requests that follow | `TileFilter` |
| `Spins` | Decides which spin an account can play on a TV, and makes new ones | `SpinStore` |
| `Spins/Rendering` | Renders the videos | `SpinVideoRenderer` |
| `WebClient` | Adds the script and style to Jellyfin's web client | `WebClientInjector` |
| `Resources/page` | The page | `main.js` |
| `Resources/client` | What is added to Jellyfin's web client | `home.js` |
| `Resources/dashboard` | The settings page in the Dashboard | `settings.js` |
| `Resources/tv` | Pictures of the tile, and the font for the videos | |

Files in `page` and `client` are only served if they are listed in `WebAssets.cs`, and the ones in
`dashboard` if they are listed in `Plugin.cs`.

## Playing the winner on the page

Plugins cannot reach the player of Jellyfin's web client. But a play button works anywhere in the web
client, as long as it has the same attributes as the ones on its tiles. So `play.js` sends a message to
`home.js`, which opens the page of the movie or episode and clicks such a button. If a future version of
Jellyfin changes that, people still end up on the right page.

Jellyfin's API to control players remotely is no alternative. It needs a WebSocket connection, which some
reverse proxies block, and it could start the movie in another tab.

## The life of a spin on a TV

1. `PrepareSpinsTask` runs at startup and every hour. `SpinProducer` renders a video for each account,
   and another one in reserve.
2. A client requests the home screen. `TileFilter` adds the tile to Jellyfin's response.
3. Someone opens the tile and presses Play. The client plays the video and requests its second part.
   `TileFilter` responds with the winning movie, without anything that would reveal it.
4. Jellyfin reports the playback to `SpinStore`. The next time the tile is opened, the reserve takes
   the place of the video, and a new one is rendered.

A spin is discarded when the parental controls change, even if its winner is still allowed, because
other titles go past in the video. See `SpinPolicy`.

## Saved files

| Content | Saved by | If it is damaged |
| --- | --- | --- |
| Parental controls | `ControlStore` | The wheel stops working |
| Whether tiles are on, and the created playlists | `TileStateStore` | The tile is not shown |
| Videos and what is in them | `SpinStore` | New videos are made |

Keep the names of these files. With new ones, everybody would lose their settings.

The settings are deliberately not in Jellyfin's own plugin configuration. That starts over with the
defaults if its file is damaged, which would lift all parental controls.
