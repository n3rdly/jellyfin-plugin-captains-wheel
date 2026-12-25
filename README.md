# Captain's Wheel for Jellyfin

A Jellyfin plugin for when you can't decide what to watch. Spin the wheel and it picks one of the movies and
TV shows you can watch, and you can play it right from there. You can narrow it down to a few genres or
libraries, and admins can keep genres and ratings off the wheel for everyone or for one account.

Needs **Jellyfin 12**. It doesn't work on 10.11 or older.

## What makes it different

Other plugins pick something at random too. As of December 2026, none of the ones I found does these:

- The wheel spins on your TV. Press Play on the tile with your remote, and it spins, lands on a movie and
  starts it. You don't need a phone or computer, and the app doesn't have to support being controlled by
  Jellyfin.
- It has its own parental controls, on top of what Jellyfin already blocks.
- It asks where to start a TV show. If you've already started it, you can continue with the next episode or
  go back to the first one.
- It's wheel-y cool.

## Screenshots

| Choose what to spin | Spin |
| --- | --- |
| ![The wheel with a Spin button, buttons for movies, TV shows or everything, and the genres and libraries to choose from](docs/images/wheel.png) | ![The wheel while it is spinning, with the title that is passing the pointer](docs/images/spinning.png) |
| **It lands on a movie, ready to play** | **Or on a TV show, where you can continue or start over** |
| ![The winning movie with its poster, description and a Play button](docs/images/movie.png) | ![The winning TV show with a button to continue with season 2, episode 3 and one to start from the first episode](docs/images/tv-show.png) |

| On a phone | Parental controls, for administrators |
| --- | --- |
| <img src="docs/images/phone.png" alt="The wheel and the winning TV show on a phone" width="260"> | <img src="docs/images/parental-controls.png" alt="The settings page in the Dashboard, with genres and ratings unticked for the account Kids" width="560"> |

(The movies, shows and accounts in the pictures are made up.)

## Install

This is for whoever runs the server. Nobody else has to install anything.

1. In Jellyfin, open **Dashboard > Plugins > Manage Repositories** and add this address:
   `https://github.com/n3rdly/jellyfin-plugin-captains-wheel/releases/latest/download/manifest.json`
2. Install Captain's Wheel from the list of plugins, and restart Jellyfin.
3. Reload Jellyfin in the browser and restart the phone apps. Until you do, the wheel has a plain icon
   there and plays as a video.

Within a few minutes, everyone has a **Captain's Wheel** tile on their home screen, after their libraries.

Jellyfin installs updates on its own and starts using them after its next restart.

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

To update, delete the old `Captain's Wheel_...` folder and unpack the new one. Your parental controls stay.

### Removing it

Turn off the tile first (see "Using it"), so nothing is left behind. Then uninstall the plugin in the
Dashboard. If you want the parental controls gone too, delete
`*-wheel.json` and `*-wheel-tv.json` from `plugins/configurations`.

## Using it

| Where | What the tile does |
| --- | --- |
| Browser, phone and desktop apps | Opens the wheel over Jellyfin. Choose movies, TV shows or everything, and spin. |
| Android TV, Fire TV, LG, Samsung | Opens a page with a Play button. The wheel spins on the TV, then the movie it lands on starts. |
| Roku, Apple TV | Opens a short list with the spin and its movie, because these apps can't play the two as one item. Press Play. |

The wheel only has what your account can see. You can narrow that down on the page. "Unwatched only" leaves
out what you've already seen, and "Choose genres and libraries" keeps only the ones you pick. If you pick
Comedy and Family, you get everything that's a comedy, a family title or both. The numbers show how many
titles each one has. Each device remembers what you chose.

Play starts whatever the wheel lands on, or resumes it if you haven't finished it. For a show you've already
started, you can continue with the next episode or go back to the first one.

TV apps only spin movies, because the wheel and the movie are played as one video there. They follow the
parental controls, but not what you choose on the page. You get a new spin once you've watched the last one.
They may call the movie "The wheel's pick" so the answer isn't given away.

Admins can turn the tile off for the whole server under Dashboard > Captain's Wheel, which puts a link in the
menu instead. You can also go straight to the wheel by adding `/CaptainsWheel` to your Jellyfin address. It
can't play anything there, so you get a link to the winner.

The server makes the TV videos ahead of time with Jellyfin's own ffmpeg. They take about 20 MB per account.

## Parental controls

They're under **Dashboard > Captain's Wheel**. Choose everyone or one account, untick genres and ratings, and
save. Only admins can see or change them.

- A movie or TV show is off the wheel if *any* of its genres is unticked.
- The genres and ratings are the ones in Jellyfin. If you want to be strict, untick "No genre listed" and
  "No rating listed" as well.
- New genres start out ticked.
- Don't leave an admin signed in on a device your kids use.
- **This only changes the wheel, not Jellyfin.** Kids can still find and play the movie in Jellyfin itself. To
  stop that, use Dashboard > Users > Parental Control. The wheel follows those settings too.

## Security

- You have to be signed in to Jellyfin to see any titles or settings. The page itself is public, but there's
  nothing private in it.
- All rules are applied on the server. Anything outside an account's libraries, over its rating limit or off
  its wheel is never sent to it, whatever people choose on the page.
- The settings use the same check as Jellyfin's Dashboard, so the server refuses anyone who isn't an admin.
- The page has a strict content security policy, never treats text from your library as HTML, and can only be
  framed by Jellyfin itself. The plugin has no third-party code and doesn't contact any other server.
- Like every Jellyfin plugin, it runs with all of Jellyfin's own access. Only install copies you trust.
- If the settings file is damaged, the wheel stops working instead of showing everything.

## Development

How to build and test it is in [CONTRIBUTING.md](CONTRIBUTING.md), and how it works in
[docs/architecture.md](docs/architecture.md). The [changelog](CHANGELOG.md) has what's new.

## License

Captain's Wheel is licensed under the [GNU General Public License, version 3](LICENSE).

Its font is Big Shoulders, licensed under the
[SIL Open Font License](Jellyfin.Plugin.CaptainsWheel/Resources/tv/OFL.txt).
