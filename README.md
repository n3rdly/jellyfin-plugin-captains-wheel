# Captain's Wheel for Jellyfin

A Jellyfin plugin that adds a wheel holding every movie and TV show you can watch. Spin it and it
picks one, ready to play. Choose genres and libraries if you are in the mood for something in
particular. Administrators can take genres and ratings off the wheel, for everyone or for one account.

Needs **Jellyfin 12**. It does not work on 10.11 or older.

## What makes it different

Other plugins pick something at random too. As of December 2026, none of the ones we found does these:

- **The wheel spins on your TV.** Press Play on its tile with your remote. The wheel spins on the TV and
  lands on a movie, and then that movie plays. You need no phone or computer, and the app doesn't have to
  support being controlled by Jellyfin.
- **It has its own parental controls.** Administrators take genres and ratings off the wheel, for
  everyone or for one account. They work on top of the ones in Jellyfin, which the wheel follows as well.
- **It asks where to start a TV show.** If you have already started it, you can continue with the next
  episode or go back to the first one, right from the result.
- **It is a real wheel,** with a slice for every movie and TV show you can watch.

## Screenshots

| Choose what to spin | Spin |
| --- | --- |
| ![The wheel with a Spin button, buttons for movies, TV shows or everything, and the genres and libraries to choose from](docs/images/wheel.png) | ![The wheel while it is spinning, with the title that is passing the pointer](docs/images/spinning.png) |
| **It lands on a movie, ready to play** | **Or on a TV show, where you can continue or start over** |
| ![The winning movie with its poster, description and a Play button](docs/images/movie.png) | ![The winning TV show with a button to continue with season 2, episode 3 and one to start from the first episode](docs/images/tv-show.png) |

| On a phone | Parental controls, for administrators |
| --- | --- |
| <img src="docs/images/phone.png" alt="The wheel and the winning TV show on a phone" width="260"> | <img src="docs/images/parental-controls.png" alt="The settings page in the Dashboard, with genres and ratings unticked for the account Kids" width="560"> |

The movies, TV shows and accounts in the pictures are made up.

## Install

Only the person who runs the server does this. Everyone else just gets a new link.

1. In Jellyfin, open **Dashboard > Plugins > Manage Repositories** and add this address:
   `https://github.com/n3rdly/jellyfin-plugin-captains-wheel/releases/latest/download/manifest.json`
2. Install Captain's Wheel from the list of plugins, and restart Jellyfin.
3. Reload Jellyfin in the browser, and restart the phone apps. Until then the wheel has a plain icon
   there and plays as a video. Within a few minutes everyone has a **Captain's Wheel** tile on their home
   screen, after their libraries. (The first spins take a moment to make.)

Jellyfin installs updates by itself, and uses them after its next restart.

### Without the repository

Unpack `captains-wheel.tar.gz` from the
[latest release](https://github.com/n3rdly/jellyfin-plugin-captains-wheel/releases/latest) into
Jellyfin's plugins folder, so that you have a folder `plugins/Captain's Wheel_<version>/` with a `.dll`
and a `meta.json` in it. Then restart Jellyfin.

| Install | Plugins folder |
| --- | --- |
| Debian, Ubuntu | `/var/lib/jellyfin/plugins` |
| Docker | `plugins` inside the folder mounted as `/config` |
| Windows | `C:\ProgramData\Jellyfin\Server\plugins` |

On Debian or Ubuntu, also give it to Jellyfin's user:
`chown -R jellyfin:jellyfin "/var/lib/jellyfin/plugins/Captain's Wheel_"*`

**Updating:** delete the old `Captain's Wheel_...` folder from the plugins folder and
unpack the new one. Parental controls are kept.

**Coming from Movie Wheel,** its name before version 1.6: delete the `Movie Wheel_...` folder from the
plugins folder before you restart Jellyfin. All settings are kept.

**Removing it:** first turn off the tile (see "Using it"), so nothing is left behind. Then
uninstall it in the Dashboard. To also clear the parental controls, delete
`movie-wheel.json` and `movie-wheel-tv.json` from `plugins/configurations`.

## Using it

| Where | What the tile does |
| --- | --- |
| Browser, phone and desktop apps | Opens the wheel over Jellyfin. Choose movies, TV shows or everything, and spin. |
| Android TV, Fire TV, LG, Samsung | Opens a page with a Play button. The wheel spins on the TV, then the movie it lands on starts. |
| Roku, Apple TV | Opens a short list with the spin and its movie, because these apps can't play the two as one item. Press Play. |

Each account's wheel holds only what that account can see. You can narrow it down further:

- **Unwatched only** takes off what you have already watched.
- **Choose genres and libraries** leaves only the ones you select. With Comedy and Family, the wheel
  holds everything that is a comedy, a family title or both. The numbers show how many titles each has.

The wheel remembers this on each device, for the next time.

**Play** starts what the wheel lands on. If you have not finished it, it resumes where you stopped. With a
TV show you have started, you can continue with the next episode or start from the first one.

TV apps only spin movies, because the wheel and the movie play as one video there. They do not follow
what you choose on the page, only the parental controls. A new spin is ready after you have watched the
last one. TV apps may call the movie "The wheel's pick" so the answer isn't given away.

An administrator can turn the tile off for the whole server under Dashboard > Captain's Wheel; a menu
link to the wheel is shown instead. The wheel is always at your Jellyfin address followed by
`/CaptainsWheel`. Opened there, outside of Jellyfin, it has a link to the winner instead of a Play button.

The server makes the TV videos ahead of time with Jellyfin's own ffmpeg, using about 20 MB
of disk per account.

## Parental controls

Administrators find them under **Dashboard > Captain's Wheel**. Choose everyone or one account, untick
genres and ratings, and save. Other accounts neither see the controls nor can change them.

Good to know:

- A movie or TV show goes if *any* of its genres is unticked.
- It relies on the genres and ratings in Jellyfin. To be strict, also untick "No genre
  listed" and "No rating listed".
- Genres that turn up later start out ticked.
- Don't leave an administrator signed in on a device that a child uses.
- **It changes the wheel, not Jellyfin.** The child can still find and play it in
  Jellyfin. The settings under Dashboard > Users > Parental Control do stop that, and the
  wheel follows them too.

## Security

- Titles and controls need a valid Jellyfin sign-in. The page itself is public but
  holds nothing private.
- All rules are applied on the server. The choice of genres and libraries on the wheel can only narrow down
  what is left. Movies and shows outside an account's libraries, over its
  Jellyfin rating limit, or off its wheel are never sent to it.
- The settings use the same check as Jellyfin's own Dashboard: the server refuses anyone who is not
  an administrator.
- The page has a strict content security policy, never treats movie text as HTML, and
  can only be framed by Jellyfin itself. The plugin has no third-party code and contacts no other server.
- Like any Jellyfin plugin, it runs with all of Jellyfin's own access. Install only copies
  you trust.
- If the settings file is damaged, the wheel stops working rather than showing everything.

## Development

[CONTRIBUTING.md](CONTRIBUTING.md) explains how to build and test the plugin, and
[docs/architecture.md](docs/architecture.md) how it works. Changes are listed in
[CHANGELOG.md](CHANGELOG.md).

## License

Captain's Wheel is licensed under the [GNU General Public License, version 3](LICENSE).

Its font is Big Shoulders, licensed under the
[SIL Open Font License](Jellyfin.Plugin.CaptainsWheel/Resources/tv/OFL.txt).
