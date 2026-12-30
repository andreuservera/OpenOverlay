## Changelog

All notable changes to OpenOverlay, newest first.

### [0.17.0] - 2026-12-30

#### Added
- Updates: the app asks before installing a new version instead of doing it silently at the next start, waits while iRacing is running, and Help has a "Check for updates" button.

#### Improved
- Tires and Cockpit are easier to read: tire wear and temperature are much larger, Cockpit values no longer touch their labels, and a new incident flashes with the points it cost (+1x, +2x, +4x).
- Control Panel: about 40% less text in every language, nothing is cut off in small windows, and the Track map widget is now called "Cars on track" (your layouts keep it where it was).

#### Changed
- Relative and Standings: position and car number share one plate, with the class colour as the line between them in multiclass, the iRating is larger, and the license can show its class without the points.

#### Fixed
- Timed races: the lap count and the fuel calculator no longer add a lap after the clock runs out, and the lap count is right on the grid, before the green flag.
- Relative and Standings: names with accents read correctly again, cars iRacing doesn't send keep their place, Standings gaps are right in big multiclass fields, and the iRating estimate counts drivers who left early.
- Weather: shows how hard it is raining instead of a chance of rain that was always 0% or 100%.

---

### [0.16.2] - 2026-11-29

#### Changed
- Timed races: the lap count now estimates where you'll be when the leader takes the chequered flag, a lap after their white flag at the first crossing after 0:00, with a decimal ("299/~300.7" means you finish lap 301); the fuel calculator fuels those laps too.

#### Fixed
- Incidents: in sessions with drive-through penalties the count runs to the next one ("13 / 50", then 70, 90…) instead of only to the disqualification limit, in the incident widget, the Cockpit and the tables.
- Relative: in big fields your position no longer reads better than it is when iRacing doesn't send the cars far up the road.
- Standings: cars too far away for iRacing to send keep counting their laps (the leaders no longer sit on lap 0) and keep their last tyre compound instead of it coming and going.
- Team races: while a teammate drives, the lap counter, the fuel history and the opening-lap blue flag follow your car instead of reading lap 0.
- Fuel calculator: the refuel asked for is never more than fits in the tank.
- The iRating estimate keeps its last good value after the flag instead of changing as drivers leave.


### [0.16.1] - 2026-11-27

#### Fixed
- The app no longer freezes and restarts about once a minute as soon as iRacing is running: the switched-off Circuit map stopped the overlays updating. An error in one update now can't stop the overlays from updating either.
- Widgets moved with Ctrl+Shift+F10 keep their new place: each one's position is saved as soon as you drop it, so a crash, a restart or Windows shutting down no longer brings them back to where they were.


### [0.16.0] - 2026-11-25

#### Added
- Standings: in a race, cars parked in the garage, retired or disconnected stay in the table, faded, once they stop completing laps, instead of looking like they're still racing; cars hidden by iRacing's max-cars setting aren't mistaken for them.
- Relative and Standings: an OUT tag on cars leaving the pits or the garage, until they complete that lap.
- Relative and Standings: in team events each row shows the team's name, in full as far as the column allows.
- Relative and Standings: a chequered flag on each car once it has finished the race, in place of its other tags.
- Control Panel: reorder any list with Alt+↑ / Alt+↓, click an info item to put it in the first free slot of the info bar, and better support for screen readers.
- Relative and Standings: choose how driver names are written: automatic (the whole name when it fits, shortened step by step when it doesn't), full name, initial and surname, surname only or a 3-letter code, with the surname in capitals if you like.

#### Changed
- Relative and Standings: your row stands out in amber with an outline, cars in the pits fade everything but their lap times, and lap times are easier to read.
- Relative and Standings: the PIT and OUT tags are dark with an orange edge, and the lap count shows its unit (14L, 14V in Spanish).
- Relative and Standings: the iRating sits in an outlined chip, and its gain or loss only shows in races, the only sessions that change it.
- Relative and Standings: column headers fit their columns in every language, and the places gained column is headed ±POS.
- Standings: in small sessions the widget keeps the size it was laid out at, with empty rows holding the space.
- Home shows which widgets are switched on but not on screen, and why, and offers the setup assistant when none are on.
- New app icon and logo.

#### Improved
- Diagnostics lists the problems of the current run, and update errors now say what happened and when the next check is, instead of a technical message.

#### Removed
- The Circuit map is unavailable for now: it only drew a track after a full clean lap there, so most tracks never got one. It will return once it can draw the track without that. Layouts that included it simply leave it out.


### [0.15.0] - 2026-11-13

#### Added
- Circuit map: a new widget with every car on the track's real shape. Drive one clean lap at a track and the map draws it, then keeps it for next time.
- Radar: a widget of its own showing the cars around you from above, who is alongside and on which side, and how close the cars behind and ahead are.
- Diagnostics: replay an .ibt recording into the overlays on a loop, as if you were driving, to try a layout without iRacing.
- Layouts can open by themselves for a kind of session (practice, qualifying, race), a car, or both, and close again when nothing matches.
- Coaching: compare a session with a faster driver's lap, from their .ibt or a lap file, corner by corner: where the gap is technique and where it is consistency, and what the faster lap does differently. Your best laps ever can be exported and imported as lap files.
- Coaching: with live coaching on, a short cue a few seconds before each corner you are working on ("brake later", "carry speed"), on screen by default or spoken, until the mistake stays away.
- Coaching: the advice adapts to the kind of car (GT, low power like the MX-5, or formula), so small cars and fast cars get thresholds that fit them.

#### Fixed
- Coaching: an online practice or race driven after a test session on the same track and car was added to that session's report, and the Coaching page couldn't open it. Each event and each session of an event now gets its own report, and the older mixed reports open again.
- The live coaching shortcut no longer switches straight back off when one press arrives twice.

### [0.14.0] - 2026-11-13

#### Added
- Coaching (beta): a new page that studies your laps corner by corner, after a session or from any .ibt telemetry file: best and theoretical best lap, where the time goes, the mistakes you repeat, and every corner against your own best. Corners touched by an off-track or incident are left out, the rest of the lap still counts.
- Corners are learnt once per track and named from real track data (La Source, Eau Rouge, 130R…), and each corner's type (flat, lift, braking, slow, complex) is kept per car, so your sessions stay comparable.
- Live coaching, off by default: switch it on in the Coaching page, or with a shortcut while driving, and hear a short debrief as you cross the line. While it is off, nothing of the coach runs with iRacing.
- Live coaching can compare against your best lap ever for the track and car instead of the session's best. Every quicker clean lap replaces it, and you can choose an .ibt as the reference.
- The Coaching page speaks all six app languages; the spoken debrief uses the free Windows voices and works offline.


### [0.13.0] - 2026-11-07

#### Changed
- Relative: your row is always the middle one, however many cars are ahead or behind, so your eyes find it in the same place. In small sessions, empty rows hold the space on the short side.

#### Fixed
- Standings: at the start of a race after qualifying, the whole grid shows in qualifying order straight away, instead of filling in as drivers get in their cars with the wrong positions meanwhile.
- Flags: on the opening laps the blue flag now shows when you are really being lapped, for example after a tow on lap 1, or when a faster class comes through; the stray one at rallycross starts stays hidden.
- Relative: at some rallycross starts, every driver no longer turns blue for an instant.
- Relative and Standings: drivers from a country or territory without a flag of its own show the globe instead of an empty cell.


### [0.12.0] - 2026-10-15

#### Added
- OpenOverlay in your language, widgets included: English, Spanish, French, German, Italian and Brazilian Portuguese. Pick one in Settings › General › Language, or leave it on Automatic to follow Windows. More languages can be added with a single file.
- Redesigned Control Panel: a Home page with your session and what's on screen, search for any setting, a sidebar that folds to icons, adjustable interface size and a reset to defaults for each widget.
- Setup assistant: pick your monitor and a preset (Essential, Complete or Streamer) and your widgets are placed for you. It opens on first run and from Home.

#### Changed
- Relative and Standings: while spectating or watching a replay, the tables centre on and highlight the car the camera is on.
- Widget size is now a percentage, from 65 % to 200 %, instead of fixed sizes. Saved widgets and layouts keep the size they had.
- Standings: the drivers shown around you no longer include yourself, so you see one more nearby car.

#### Improved
- OpenOverlay now runs on .NET 10, which keeps receiving security updates, and starts faster because the installer ships it precompiled.
- Track & session keeps a steady width instead of resizing as its readings change.

#### Fixed
- Standings: the estimated iRating change is more accurate, now within about a point of iRacing's, and in multiclass races it counts only the cars in your class.
- Standings: the running order is right on the grid and pace laps and at the finish, including rallycross and dirt ovals, and lap counts no longer drop by one while spectating.
- Driving as a spectator: you appear in Relative and Standings without a position, and no longer count towards anyone's place, the SOF or the iRating estimate.
- Flags: the green flag now shows on rolling starts, and the stray blue flag on the opening lap and the "one lap to green" in test drives or after the chequered flag no longer appear.
- Weather: no longer shows rain when the track is declared wet but it isn't actually raining.
- Closing the Control Panel now always quits the app, instead of sometimes leaving it running in the background with no window or tray icon.

#### Removed
- The second-monitor dashboard is unavailable while it is redesigned; it will return in a later version.

### [0.11.0] - 2026-10-06

#### Added
- Relative and Standings: new optional columns for each driver's country flag, their car's brand logo and the places gained or lost since the start of the race.
- Cockpit rebuilt as a modular dashboard: choose and reorder its readouts — gear, speed, RPM, ABS, fuel, inputs, water and oil temperatures, brake bias, traction control, incidents and delta — and turn the shift lights and proximity radar on or off.

#### Changed
- Cockpit opacity now fades only its background, like every other widget, so its readouts stay fully readable.

#### Improved
- Relative and Standings are easier to read, with a new condensed font and a wider driver name column.

#### Removed
- Cockpit themes. Your cockpit, including the ones saved in layouts, starts from the new default dashboard: pick and order its modules again in the Cockpit settings.

#### Fixed
- Layout editor: at low zoom, the "OFF SCREEN" badge no longer stretches a widget past the edge of the canvas and keeps itself showing.


### [0.10.0] - 2026-10-05

#### Added
- Layout shortcuts: give each layout its own hotkey, and use new ones to open or close the selected layout, switch to the next or previous one, or edit it.
- Auto-save in the layout editor: every change is saved as you make it, so an open layout updates on screen while you edit.
- Relative and Standings: reorder or hide columns by dragging, and place session info — session type, SOF, laps, time, temperatures, humidity, brake bias and your incidents — in any corner above or below the table.
- Standings split by class can show each class's driver count and SOF in its title bar.
- Pedal trace can now show gear, speed and steering, and Pedal trace, Track & session and Fuel calculator let you choose and reorder what they show.
- Control Panel and layout editor sections can be folded, and stay as you left them.

#### Fixed
- Widgets near the bottom of the screen no longer shift up and overlap others when you open or switch layouts.


### [0.9.0] - 2026-10-04

#### Added
- Layouts: save your widgets as presets — each with its own position, size and settings — and switch between them in one click.
  - A new Layouts page in the Control Panel to create, edit, rename, duplicate and delete layouts, with a preview of each one.
  - A layout editor with a canvas at the real resolution of the chosen monitor and a zoom bar (fit, 100% and steps in between).
  - Add widgets by dragging them from the catalog onto the canvas, or by double-clicking them.
  - Move the selected widget with the arrow keys, one pixel at a time, or one grid step with Shift.
  - Every widget keeps its own settings inside each layout, without touching how it's set up on its own.
  - A layout selector in the Control Panel toolbar: pick a layout to switch it on; while one is open, picking another switches straight to it.
  - Export layouts to a file and import them, choosing the monitor they go on.
- Track & session: choose which fields to show — track name, session, temperatures, wind, humidity, track usage, time left and lap.
- Relative and Standings: show or hide the strength of field (SOF) and the column headers; with the headers hidden, the widget gets shorter to match.
- Weather: choose how often the wind compass refreshes, from 10 to 60 Hz.

#### Improved
- Weather redesigned as four cards — track temperature, air temperature, rain and wind — side by side or stacked.
  - The wind compass now shows your car, with an arrow pointing to where the wind hits it.
  - Humidity sits next to the air temperature, and the track surface state under the chance of rain.
- Track & session uses the same icons as Weather for air temperature, track temperature, wind and humidity.
- Track map redesigned, with clearer markers and support for multiclass races.
- Fuel calculator can now be shown vertically, and its status is easier to read at a glance.
- Tire widget redesigned for easier reading.
- Relative and Standings:
  - Driver names keep their original capitalisation, in a bolder font that stays easy to read.
  - New tire compound icon, iRating gains and losses shown as up and down chevrons, and redesigned PIT, last pit stop and penalty flag tags.
  - When a driver has two penalty flags, they now show stacked rather than squeezed side by side.
  - Cars a lap down keep their blue as bright as every other colour in the table.
  - The header shows the session type (RACE, QUALIFYING, PRACTICE) and the SOF in short form, e.g. "SOF 2.9k".
- Pedal trace is more compact, with each pedal's bar lined up with its graph.

#### Changed
- Widget opacity now fades only the background, so the data on top stays fully readable. The Cockpit, which has no separate background, still fades as a whole.
- The wind compass refresh rate has moved from General › Performance to the Weather widget's settings.
- In Relative and Standings, "Show category name" is now "Show session type" and shows the session instead of your class.

#### Removed
- The Fuel widget, now covered by the Fuel calculator. Layouts that included it simply leave it out, and the Dashboard shows the Fuel calculator in its place.
- The "Show session number" option from Relative and Standings.
- Redundant titles inside the Pedal trace, Relative, Standings and Track map widgets.


---

### [0.8.0] - 2026-10-03

#### Added
- New ABOUT section in the Control Panel with What's New, Changelog and About OpenOverlay pages.
- What's New page showing the changes in the version you're running.
- Changelog page listing every release, newest first, with each version expandable.
- Current version always visible in the Control Panel status bar; clicking it opens About OpenOverlay.
- One-time notice after an update with the new version's main changes and a shortcut to What's New.
- About OpenOverlay page:
  - Version, build, release date and install date on this PC
  - Update channel and the result of the last update check
  - One-click copy of the version details for bug reports
  - Links to GitHub, the documentation, issue reporting and the license
- Clutch pedal trace added to the Pedal Trace widget for complete pedal input monitoring.
- Tire compound indicators.
- Build and update channel included in diagnostics reports.

#### Improved
- Relative gaps now follow each car's real pace around the lap, staying close to iRacing's own Relative, also in multiclass races and after pit stops.
- Relative shows live race positions while racing, so overtakes appear straight away instead of at the start/finish line.
- Standings works like a classic timing screen: the official order and gaps update at the start/finish line, while pit and penalty indicators stay live.
- Cockpit dashboard proximity detection improved, providing a more reliable view of nearby cars.
- Relative and Standings visuals redesigned for improved readability and quicker identification of important race information.
- Clearer handling of lapped cars, blue-flag situations and driver highlighting in Relative and Standings.
- Track & Session widget now displays lap progress as current lap versus total laps for easier race tracking.
- Penalty indicators redesigned with distinct visuals for black, furled black and meatball flags.
- General UI polish across all widgets with improved readability and visual consistency.
- Additional widget sizing options for greater flexibility when building custom layouts.
- Improved UI performance: OpenOverlay uses much less CPU and GPU with widgets open, leaving more frame rate for iRacing.
- Smoother Cockpit and Pedal Trace updates when many widgets are open.

#### Changed
- Builds take their version from the newest CHANGELOG.md entry instead of git tags.
- CHANGELOG.md is the single source for What's New, the Changelog page and the GitHub release notes.
- The release workflow stops when the version tag doesn't match the newest CHANGELOG.md entry.
- pack-installer.ps1 reads the version from CHANGELOG.md and no longer takes -Version.

---

### [0.7.0] - 2026-09-30

#### Added
- New Weather widget with environmental temperature and rain probability forecast.
- Last Pit Stop tracking widget and telemetry.
- Configurable metric/imperial units throughout the application.
- New cockpit theme system:
  - Casual
  - Classic Car
  - GT Sports
  - Hypercar
  - Pit Wall
  - Invisible
  - Default
  - Global hotkey management.
  - System tray icon integration.
  - Restart overlays action directly from the tray menu.
  - Single-instance enforcement to prevent multiple OpenOverlay processes.

#### Improved
- Complete flag management redesign through the new FlagCatalog, FlagOptions and FlagPresenter systems.
- Widget styling and layout consistency refactor across all panels.
- SDK connection resilience improvements.
- Session information parser hardening.
- Connection health monitoring and tracking.

#### Reliability
- Structured application logging with rolling log files.
- Global exception handler.
- Crash recovery mechanisms.
- UI watchdog monitoring.
- Run journal diagnostics.
- Diagnostics report generation.

---

### [0.6.0] - 2026-09-09

#### Improved
- Widget resize and layout system completely redesigned.
- Dynamic widget sizing.
- More accurate reference lap time calculations.
- Control Panel completely rewritten.
- New ControlPanel module.
- Schema-driven settings architecture.
- Live widget preview backdrop.
- Widget catalog management.
- Theme management system.

#### Added
- DriverTableOptions configuration for Relative and Standings visibility controls.

#### Refactored
- Major MainWindow.xaml and MainWindow.xaml.cs redesign replacing the previous menu implementation.

---

### [0.5.0] - 2026-08-28

#### Improved
- Complete UI refresh across all widgets.
- Consistent visual styling and layout improvements.
- Better usability and readability throughout the overlay suite.

---

### [0.4.0] - 2026-07-23

#### Improved
- Telemetry is processed faster: per-car data is read once per update and shared by every widget.
- The high-rate displays, the Cockpit bars and the Pedal trace, can refresh at up to 60 Hz.
- The Delta bar is solid green while you gain time and solid red while you lose it.
- The Control Panel status line shows update timings to help track down stutter.

#### Fixed
- New widgets follow "Edit layout" straight away before they have a saved position.
- The zoom buttons on floating widgets respond to clicks again.
- Relative gaps are correct in practice and qualifying sessions.
- The field no longer disappears during the player's first lap.
- Cockpit blinking and the pedal trace maintain the same speed at every refresh rate.
- Tire pressures now display garage-set values instead of remaining blank.
- Implausible tire temperature and pressure readings are ignored.

---

### [0.3.1] - 2026-07-23

#### Added
- Widgets can automatically hide when the driver is not actively controlling the car, including menus, garage screens, spectating and replay modes.

#### Changed
- "Hide in pit" functionality redesigned as "Hide outside car" behaviour.

#### Fixed
- Auto-hide logic now uses iRacing's IsOnTrack telemetry state for more accurate detection.

---

### [0.3.0] - 2026-07-23

#### Fixed
- Qualifying standings correctly rank drivers by their best lap time, including cars parked in their pit stalls.
- The dashboard keeps its fullscreen size when shown again after being hidden.

---

### [0.2.0] - 2026-07-22

#### Added
- Windows installer (OpenOverlay-win-Setup.exe).
- Desktop and Start Menu shortcuts.
- Add/Remove Programs integration.
- Automatic update system through Velopack.
- Installed copies automatically detect new releases and install updates on the next application launch.

---

### [0.1.0] - 2026-07-22

The first public release.

#### Added
- Floating widgets that read iRacing live telemetry:
  - Relative
  - Standings
  - Cockpit
  - Delta
  - Fuel
  - Flags
  - Tire Info
  - Pedal Trace
  - Incidents
  - Track Info
  - Track Map
- Fullscreen dashboard for a second monitor with three themes:
  - Classic
  - Digital HUD
  - Raw DIY
- Cockpit with speed, gear, RPM, shift lights, ABS indicator and spotter bars.
- Class-grouped standings for multiclass sessions.
- iRating, estimated iRating change and Safety Rating display.
- Purple highlight for session best lap.
- Delta comparison against session best, personal best and optimal lap.
- Multiple simultaneous flag displays.
- Per-panel dashboard zoom controls.
- Configurable Standings and Relative columns.
- Persistent widget visibility, sizing and dashboard preferences.