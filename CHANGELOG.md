# Changelog

## 1.7.0

- Play the winner right from the wheel. A movie or episode you have not finished resumes where you
  stopped, or starts over if you prefer. Links next to the buttons still lead to the page of the movie or
  episode. TV apps play their spins as before.
- Choose genres and libraries, for example only comedies and family movies. This is a choice of each
  person, remembered on the device. It cannot bring back what the parental controls take off.
- Names no longer cover each other near the middle of the wheel.
- After the update, reload Jellyfin in the browser and restart the phone apps. Until then, Play opens the
  page of the movie or episode instead.

## 1.6.0

- Movie Wheel is now called Captain's Wheel. If you had the old one, delete its `Movie Wheel_...` folder
  from the plugins folder, so that Jellyfin does not load both. All settings are kept.
- The wheel's address is now your Jellyfin address followed by `/CaptainsWheel`.
- It can be installed and updated from a plugin repository.
- The license is GPLv3.

## 1.5.0

- The wheel can hold movies, TV shows or everything. Choose it on the wheel's page.
- "Unwatched only" takes off what you have already watched. A TV show counts as watched once you have
  seen all of its episodes.
- If the wheel lands on a TV show you have started, you can continue with the next episode or start from
  the first one.
- The parental controls apply to TV shows as well.
- TV apps still only spin movies.

## 1.4.1

- Nothing changes in how the plugin works. The source code has standard linters for the pages, tests
  for the settings page, and uses ASP.NET Core to validate settings.

## 1.4.0

- The parental controls and the switch for the home screen tile are now on the plugin's settings page:
  Dashboard > Movie Wheel. The wheel's own page no longer shows them.
- Only administrators can see and change them. The server refuses everyone else.
- PINs are gone, because only accounts without administrator rights needed one. What parents blocked
  with a PIN stays blocked, and administrators can change it.

## 1.3.7

- Fixed a rare error that could make the server forget a spin it had prepared.
- Stopping Jellyfin also stops a video that is being made.
- Damaged files, unreadable posters and a missing ffmpeg are reported in Jellyfin's log.
- The source code follows the conventions of Jellyfin's own plugins, and has tests.

## 1.3.6

- The source code is reorganised and documented. Nothing changes in how the wheel works.
- "Prepare Movie Wheel spins", under Dashboard > Scheduled Tasks, goes back to its standard
  times: when Jellyfin starts, and every hour. This only matters if you had changed them.

## 1.3.5

- On phones, "Back to Jellyfin" has a bar of its own and no longer covers the wheel.
- The page fits phones held sideways and small phones.

## 1.3.4

- New artwork for the tile, and a wheel icon in Jellyfin's menus.
- The tile no longer shows the cover of version 1.2.

## 1.3.3

- The iPhone app opens the real wheel instead of a playlist.

## 1.3.2

- The mouse pointer stays visible over the wheel in the desktop app.

## 1.3.1

- The entry in Jellyfin's top bar opens the wheel.

## 1.3.0

- A Movie Wheel tile on everyone's home screen, which opens the wheel over Jellyfin.

## 1.2 and older

- The wheel's page, parental controls, and spin videos for TV apps in a playlist.
