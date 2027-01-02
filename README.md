# Captain's Wheel for Jellyfin

Captain's Wheel is a Jellyfin plugin for when you can't decide what to watch. It puts your movies and TV shows
on a wheel. Give it a spin, then play whatever it lands on. You can stick to certain genres or libraries, and
admins can keep genres and ratings off the wheel, for everyone or just for one account.

You need **Jellyfin 12**. The plugin doesn't work on 10.11 or older.

## What makes it different

There are other random pickers for Jellyfin, but as of December 2026 I haven't found one that does this:

- The wheel spins on your TV. Press Play on the tile with your remote, and it spins, lands on a movie and
  starts it. You don't need your phone or a computer, and the TV app doesn't have to let Jellyfin control it.
- It has its own parental controls, on top of what Jellyfin already blocks.
- It asks where you want to start a TV show. If you're partway through, you can carry on with the next episode
  or go back to the first one.

And it's wheel-y cool.

## Screenshots

https://github.com/user-attachments/assets/4f2065c2-1f50-4d58-a2ae-4ee0cb2c8862

| Pick what goes on the wheel | Spin it |
| --- | --- |
| ![The wheel with a Spin button, buttons for movies, TV shows or everything, and the genres and libraries to choose from](docs/images/wheel.png) | ![The wheel while it is spinning, with the title that is passing the pointer](docs/images/spinning.png) |
| **Play the movie it lands on** | **Continue a TV show, or start it over** |
| ![The winning movie with its poster, description and a Play button](docs/images/movie.png) | ![The winning TV show with a button to continue with season 2, episode 3 and one to start from the first episode](docs/images/tv-show.png) |

| On a phone | Parental controls, for admins |
| --- | --- |
| <img src="docs/images/phone.png" alt="The wheel and the winning TV show on a phone" width="260"> | <img src="docs/images/parental-controls.png" alt="The settings page in the Dashboard, with genres and ratings unticked for the account Kids" width="560"> |

(The movies, shows and accounts in the pictures are made up.)

## Install

Only the person who runs the server has to do this.

1. In Jellyfin, open **Dashboard > Plugins > Manage Repositories** and add this address:
   `https://github.com/n3rdly/jellyfin-plugin-captains-wheel/releases/latest/download/manifest.json`
2. Install Captain's Wheel from the list of plugins, and restart Jellyfin.
3. Reload Jellyfin in the browser and restart the phone apps. Until you do, you'll see a plain icon there, and
   the wheel plays as a video.

Within a few minutes, a **Captain's Wheel** tile shows up on everyone's home screen, after their libraries.

Jellyfin installs updates by itself. They kick in the next time it restarts.

### Without the repository

Download `captains-wheel.tar.gz` from the
[latest release](https://github.com/n3rdly/jellyfin-plugin-captains-wheel/releases/latest) and unpack it in
Jellyfin's plugins folder. You should end up with a folder called `plugins/Captain's Wheel_<version>/` with a
`.dll` and a `meta.json` in it. Then restart Jellyfin.

| Install | Plugins folder |
| --- | --- |
| Debian, Ubuntu | `/var/lib/jellyfin/plugins` |
| Docker | `plugins` inside the folder mounted as `/config` |
| Windows | `C:\ProgramData\Jellyfin\Server\plugins` |

On Debian or Ubuntu, the folder also has to belong to Jellyfin's user:
`chown -R jellyfin:jellyfin "/var/lib/jellyfin/plugins/Captain's Wheel_"*`

To update, delete the old `Captain's Wheel_...` folder and unpack the new one. Your parental controls stay.

### Removing it

Turn off the tile first (see "Using it"), so nothing is left behind. Then uninstall the plugin in the
Dashboard. If you want the parental controls gone too, delete
`*-wheel.json` and `*-wheel-tv.json` from `plugins/configurations`.

## Using it

| Where | What the tile does |
| --- | --- |
| Browser, phone and desktop apps | Opens the wheel on top of Jellyfin. Pick movies, TV shows or everything, and spin. |
| Android TV, Fire TV, LG, Samsung | Opens a page with a Play button. The wheel spins on the TV, then the movie it lands on starts. |
| Roku, Apple TV | Opens a short list with the spin and its movie, because these apps can't play the two as one item. Press Play. |

The wheel only has movies and shows that your account can watch, and you can narrow it down on the page.
"Unwatched only" leaves out what you've already seen. "Choose genres and libraries" keeps only the ones you
pick, so Comedy and Family gets you everything that's a comedy, a family title or both. The number next to
each one is how many titles it has. Pick a genre a second time to leave it out: Comedy without Horror skips
horror comedies too. Your choices are saved on the device you're using.

Hit Play to start whatever the wheel lands on. If you haven't finished it, it picks up where you left off. For
a show you've already started, you can carry on with the next episode or go back to the first one.

TV apps only spin movies, because the wheel is a video there, and the movie plays right after it. Parental
controls still apply, but what you chose on the page doesn't. You get a new spin once you've watched the last
one. The movie may show up as "The wheel's pick", so the app doesn't spoil the result.

Admins can turn the tile off for the whole server under Dashboard > Captain's Wheel. The menu gets a link to
the wheel instead. You can also open the wheel directly by adding `/CaptainsWheel` to your Jellyfin address.
It can't play anything from there, so you get a link to the winner.

The server makes the TV videos ahead of time with Jellyfin's own ffmpeg. They take up about 20 MB per account.

## Parental controls

You'll find these under **Dashboard > Captain's Wheel**. Pick everyone or a single account, untick the genres
and ratings you don't want, and save. Only admins can see or change them.

- Untick a genre, and every movie and show that has it is off the wheel, even if its other genres are ticked.
- The wheel goes by the genres and ratings in Jellyfin, so anything without them can slip through. If you want
  to be strict, untick "No genre listed" and "No rating listed" too.
- If a new genre turns up later, it starts out ticked.
- Don't leave an admin signed in on a device your kids use.
- **This only changes the wheel, not Jellyfin.** Kids can still find and play the movie in Jellyfin itself. To
  stop that, use Dashboard > Users > Parental Control. The wheel follows those settings too.

## Security

- You have to be signed in to Jellyfin to see any titles or settings. Anyone can open the page itself, but
  there's nothing private on it.
- The server enforces all the rules. Anything outside an account's libraries, over its rating limit or off its
  wheel is never sent to it, no matter what's chosen on the page.
- The settings use the same check as Jellyfin's Dashboard, so the server refuses anyone who isn't an admin.
- The page has a strict content security policy, never treats text from your library as HTML, and can only be
  framed by Jellyfin itself.
- The plugin has no third-party code and doesn't contact any other server.
- Like any Jellyfin plugin, it can do anything Jellyfin can, so only install copies you trust.
- If the settings file gets damaged, the wheel stops working instead of showing everything.

## Development

[CONTRIBUTING.md](CONTRIBUTING.md) covers building and testing, [docs/architecture.md](docs/architecture.md)
explains how it works, and the [changelog](CHANGELOG.md) lists what's new in each version.

## License

Captain's Wheel is licensed under the [GNU General Public License, version 3](LICENSE).

The font is Big Shoulders, licensed under the
[SIL Open Font License](Jellyfin.Plugin.CaptainsWheel/Resources/tv/OFL.txt).
