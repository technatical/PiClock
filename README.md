# PiClock 🕐🐭

A clock for the **Raspberry Pi 5** with a **WaveShare 8-DSI-TOUCH-A** display (1280×800), built with [Avalonia UI](https://avaloniaui.net/) and .NET 8.

Three display modes (the default is the calendar):

- **Analog** — clean white clock face with capsule hands, dimmed dial, bold blue day/date text
- **Digital** — seven-segment time digits with sixteen-segment day-of-week and seven-segment date
- **Calendar** — month grid with today highlighted, analog clock alongside

**In December** a Christmas face takes over: the time and date in the middle of a blue sky, snowmen and penguins on either side, a snow bed and flurries (a dark evening sky during the night dimming, which waits until 12:30 AM on New Year's Eve). The mouse wears a red scarf. It goes back to the usual face on January 1.

**Toddler mode:** tapping the screen brings up five big round buttons (three over two) that bounce in and animate: a bus with turning wheels, a rippling rainbow, a spider bobbing on its thread, a kid touching head, shoulders, knees and toes, and a bouncing beach ball. Tapping one plays that song with its own full-screen scene through a Bluetooth speaker (an Echo Studio). The bus drives in with *Wheels on the Bus* (or a random pick from a library) and parks. Then it acts out each verse as it is sung: the wheels spin, the people bounce, the driver waves everyone back ("Move on back!") as the door opens, the baby cries ("Wah!"), the mommy shushes it to sleep ("Shh!") and the horn beeps. On "all through the town" it drives off. The verse times come from notes taken while listening, in a table at the top of `WheelsOnTheBus.cs`. Tap again to end a song early (once it has played 15 seconds). Taps beside the buttons are ignored, and the picker closes by itself after 15 seconds. Swipe gestures (cycle modes, dismiss the bus) exist in the code but are commented out so small hands can't get lost.

**Spotify songs with their own scenes:** the rainbow, spider, kid and ball buttons play songs from Spotify. For Ms. Rachel's *I Love a Rainbow*, a rainbow paints itself in band by band on the same sunny backdrop as the bus, ripples and shimmers with smiling clouds on its feet, then wipes away as the song ends. It follows the song: each colour's band pops wide and glows as its name is sung (the name pops up at the top), hearts pop up through each "I love a rainbow" with the whole arc swelling on the last word, a ripple runs through it on the "oh"s, and in the middle grey clouds roll in, it rains, the colours flash and the sun swells back out. The times come from notes taken while listening, in a table at the top of `ILoveARainbow.cs`. For *Itsy Bitsy Spider*, a friendly spider climbs the water spout of a little house. Down comes the rain (grey sky, raindrops, water gushing from the spout) and washes it out onto the grass, the sun comes out smiling and dries it off, and it climbs up again. Each moment happens as it is sung, from verse times noted while listening (a table at the top of `ItsyBitsySpider.cs`), and the spider does a little jig at the top in the music between verses. For Super Simple Songs' *Head Shoulders Knees & Toes (Learn It)*, a cartoon kid waves hello, then touches each body part as it is sung (squatting down for knees and toes, sparkles where the hands land) with the word at the top: one at a time while they're taught, then through the song itself, throwing their arms up at the end. The touch times come from notes taken while listening, in a table at the top of `HeadShouldersKneesToes.cs`. For Ms. Rachel's *Up and Down*, a beach ball does what the song says, on its beat: it floats up into the sky ("Up!") and drops back down with a squash and a couple of smaller bounces ("Down!"), rolls side to side, turns round (squeezing to a sliver side-on), squats flat for "down low" and hops. It bounces through the long up-and-down ending and away off the edge as the music stops. Each move starts at a time noted while listening, in a cue table at the top of `UpAndDown.cs`. The Hue lights dance through each scene's own colours instead of yellow. Spotify plays through [Spotify Soloist](https://developer.spotify.com/documentation/soloist), Spotify's own Connect player for Linux, on the Pi.

**Nap time:** three plays that all start within 5 minutes put the bus to sleep for 90 seconds (both numbers are settings). A sleeping bus with a shrinking bar appears along the bottom (small digits in the corner for grown-ups), and tapping during the nap plays a short "come back soon" clip instead of the song. A grown-up can end the nap early by holding one finger still on the screen for 3 seconds; that also clears the play count. All of it is set in `assets/songs.json`.

A little gray mouse with pink ears scurries across the bottom of the screen every few minutes. Sometimes it crosses all the way, sometimes it stops to look around, and sometimes it hesitates and runs back the way it came.

## Prerequisites

| What | Install |
|------|---------|
| .NET 8 SDK | [dot.net/download](https://dot.net/download) |
| VS Code | [code.visualstudio.com](https://code.visualstudio.com) |
| C# Dev Kit extension | `ms-dotnettools.csdevkit` in VS Code |
| Avalonia for VS Code | `avaloniateam.vscode-avalonia` in VS Code |

## Development (Windows)

```bash
dotnet run
```

| Key | Action |
|-----|--------|
| `F11` | Toggle fullscreen |
| `Escape` | Exit |
| Click/tap / `B` / `Up` | Show the song picker; while a song plays, end it |
| `1` - `5` | Play the bus / rainbow / spider / head-shoulders-knees-and-toes / ball straight away (scenes play silently without mpv or Soloist) |
| `X` | Preview the Christmas face, or leave it in December |
| One-finger hold (3 s) / `R` | End the nap early and clear the play count; while the TV is on, the hold also opens the song picker |

## Deploy to Raspberry Pi 5

### One-command deploy

From Windows, with SSH key auth set up:

```powershell
.\deploy.ps1
```

This publishes for `linux-arm64`, stops the PiClock service on the Pi, copies the files, and restarts it. Defaults to `mgibson@192.168.7.113` — override with `.\deploy.ps1 -Pi <ip> -User <name>`.

### First-time Pi setup

#### 1. Install .NET 8

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 8.0
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.bashrc
echo 'export PATH=$PATH:$HOME/.dotnet' >> ~/.bashrc
source ~/.bashrc
```

#### 2. WaveShare DSI display

Add to `/boot/firmware/config.txt`:

```
dtoverlay=vc4-kms-dsi-waveshare-panel-v2,8_0_inch_a
```

#### 3. Landscape rotation (Wayland)

The display is natively portrait (800×1280). Rotate it via labwc autostart:

```bash
mkdir -p ~/.config/labwc
echo 'wlr-randr --output DSI-2 --transform 270' >> ~/.config/labwc/autostart
```

#### 4. Hide the system cursor

```bash
echo 'XCURSOR_SIZE=1' >> ~/.config/labwc/environment
```

#### 5. Auto-start on boot

```bash
sudo tee /etc/systemd/system/piclock.service << 'EOF'
[Unit]
Description=PiClock Display
After=graphical.target

[Service]
Environment=DISPLAY=:0
Environment=XAUTHORITY=/home/mgibson/.Xauthority
ExecStart=/home/mgibson/PiClock/PiClock --kiosk
User=mgibson
Restart=always
RestartSec=5

[Install]
WantedBy=graphical.target
EOF

sudo systemctl enable piclock
sudo systemctl start piclock
```

#### 6. Bluetooth audio (Wheels on the Bus)

Audio is best-effort: if any of this is missing the bus still drives, just silently.

Install the players the app shells out to (`mpv` plays, `ffprobe` reads the song length so the animation matches it):

```bash
sudo apt install mpv ffmpeg
```

Pair and trust the speaker once (the app uses the Echo Studio's MAC, set in `Views/MainWindow.axaml.cs`):

```bash
bluetoothctl
# in the bluetoothctl prompt, with the Echo in pairing mode:
scan on
pair B8:5F:98:E4:FD:B1
trust B8:5F:98:E4:FD:B1
connect B8:5F:98:E4:FD:B1
quit
```

**Tell WirePlumber the Pi only sends audio.** By default the Pi advertises itself as a Bluetooth *speaker* too, and the Echo Studio will happily connect *to* the Pi and stream into it. When that happens PipeWire has no Echo output sink, `bluetoothctl connect` fails with `br-connection-busy`, and mpv plays into a dummy device. Restricting the role prevents it:

```bash
mkdir -p ~/.config/wireplumber/wireplumber.conf.d
cat > ~/.config/wireplumber/wireplumber.conf.d/50-bluez-roles.conf << 'EOF'
monitor.bluez.properties = {
  bluez5.roles = [ a2dp_source ]
}
EOF
systemctl --user restart wireplumber
bluetoothctl disconnect B8:5F:98:E4:FD:B1
bluetoothctl connect B8:5F:98:E4:FD:B1
```

Check it: `wpctl status` should list **Echo Studio** under Sinks (not "Dummy Output"), and `pactl list cards | grep "Active Profile"` should show `a2dp-sink` for the Bluetooth card.

**Keep the stream open between plays.** By default PipeWire releases the Bluetooth audio stream a few seconds after a song ends, and the Echo announces "Playing from PiClock" every time the next song re-opens it. Disabling suspend on the Echo sink keeps the (silent) stream open, so the Echo stays quiet:

```bash
cat > ~/.config/wireplumber/wireplumber.conf.d/51-bluez-no-suspend.conf << 'EOF'
monitor.bluez.rules = [
  {
    matches = [ { node.name = "~bluez_output.*" } ]
    actions = { update-props = { session.suspend-timeout-seconds = 0 } }
  }
]
EOF
systemctl --user restart wireplumber
```

If Alexa ever complains that Bluetooth is in use, delete that file and restart WirePlumber to go back to the default.

Copy the MP3s into the app folder. They are not in the repo (copyrighted) and `deploy.ps1` never touches them, so keep a copy somewhere safe:

```bash
mkdir -p ~/PiClock/assets
# scp your MP3s to ~/PiClock/assets/  (the song(s) plus the "come back soon" clip)
```

`play-audio.sh` (in the repo, deployed next to the binary) wraps mpv because the app runs from a system service with no user environment; without `XDG_RUNTIME_DIR` mpv cannot find the user's PipeWire socket. Test from a shell (Ctrl+C to stop):

```bash
~/PiClock/play-audio.sh ~/PiClock/assets/wheels-on-the-bus.mp3
```

Before each play the app runs `bluetoothctl connect` so an idle-disconnected Echo comes back on its own; nothing needs to be reconnected by hand.

#### 7. Song library and nap settings

`assets/songs.json` (in the repo, deployed with the app) lists the songs and the play limit:

```jsonc
{
  "songs": [
    // start/end = seconds into the file to play from/to (end trims a silent tail)
    // fadeIn/fadeOut = seconds of ramp at each end
    { "file": "wheels-on-the-bus.mp3", "start": 6.5, "fadeIn": 1.5, "end": 86, "fadeOut": 1 },
    { "file": "old-macdonald.mp3", "gain": -3 },  // gain = dB, optional
    // Spotify songs: Share > Copy Song Link; see step 10.
    { "spotify": "https://open.spotify.com/track/3bblDd2pNGaTSWGOT6lf3y", "animation": "rainbow" },
    { "spotify": "https://open.spotify.com/track/2t03vqSeWEX0HjtdozYSpr", "animation": "spider" },
    { "spotify": "https://open.spotify.com/track/26ttRJvXaeTK4qEnAMTuSC", "animation": "head" },
    { "spotify": "https://open.spotify.com/track/0XQK2PKER5EmnnagQ5uWpg", "animation": "ball" }
  ],
  "spotify": { "soloist": "ws://127.0.0.1:9090", "volume": 0 },
  "speaker": {
    "bluetooth": "B8:5F:98:E4:FD:B1",  // reconnected before each play; "" for a wired output
    "songStart": "",                     // optional URL POSTed before each song
    "songEnd": "",                       // optional URL POSTed after it
    "tvState": "",                       // optional URL saying whether the TV is on (see below)
    "tvPollSeconds": 5
  },
  "limit": {
    "plays": 3,               // this many plays...
    "spanMinutes": 5,         // ...all starting within this window...
    "cooldownMinutes": 10,    // ...and the bus naps for this long
    "comeBackLater": "come-back-soon.mp3",
    "comeBackLaterGain": 0,   // dB adjustment for the clip
    "clipEverySeconds": 20,   // don't replay the clip faster than this
    "tapDebounceSeconds": 2,  // during a song or nap, a tap counts only after this many quiet seconds
    "songGraceSeconds": 15,   // a tap can't end a song until it has played this long
    "grownUpHoldSeconds": 3   // one still finger held this long ends the nap
  }
}
```

`gain` is applied by mpv with no peak limiting, so it is for small corrections. A clip that is far too quiet (a text-to-speech export, say) is better normalized once with ffmpeg, keeping the original:

```bash
cd ~/PiClock/assets
cp come-back-soon.mp3 come-back-soon.orig.mp3
ffmpeg -y -i come-back-soon.orig.mp3 -af "loudnorm=I=-12:TP=-1.0:LRA=7" -ar 44100 -b:a 128k come-back-soon.mp3
```

`speaker` says where the music goes. With `bluetooth` set, PiClock reconnects that speaker before each play if it has dropped. With a wired output (a USB sound card into an amplifier, say), leave it empty and make that output PipeWire's default. `songStart` and `songEnd` let something else get the amplifier ready: PiClock POSTs to `songStart` before a song and waits up to `waitSeconds` (6) for the reply. A JSON reply of `{ "play": false }` means "not now", and the scene plays without music (a Spotify song without `end` then runs `silentSceneSeconds`, 60). Any other reply, an error, or no reply in time plays the song as usual, so a broken hook never silences the clock. `songEnd` is POSTed when the song ends; the "come back soon" clip uses both too.

`tvState` is read every `tvPollSeconds` in the background. It expects PiRemote's `/api/state` reply, `{ "tv": { "power": "on" } }`. While the TV is on, taps on the clock (and during a nap) do nothing beyond their ripple, so the picker can't pop up over a show. A grown-up hold of `grownUpHoldSeconds` still opens the picker, and "play over the TV" (see Remote control) lets taps through; whether that song gets sound is PiRemote's call (`ClockAudio:PlayWhenTvOn`). A song already playing can be tapped away as usual. If the URL is empty, fails or doesn't answer, the TV counts as off, so a broken service never locks the clock. TV on and off changes go in the tap log.

`tvIgnore` lists weekly windows when the TV is ignored and taps play as usual, e.g. `{ "day": "Thursday", "from": "08:00", "to": "17:00" }` (the Pi's local time; `day` may be the full name or its first three letters; `from` up to but not including `to`). Within about `tvPollSeconds` of a window opening the clock unlocks, and the tap log's `tv-off` row says `tvIgnore window`. Sound during a window still needs PiRemote to lend the soundbar with the TV on (`ClockAudio:PlayWhenTvOn`).

Every finger gets a coloured ripple the moment it lands, whether or not the touch does anything, and a tap that picks or ends a song gets a bigger one. On the plain clock the first tap opens the song picker at once: the screen dims in a circle spreading from the finger, then the buttons bounce in (taps on the picker count only once they have). The tapped button swells and stays on screen while the soundbar gets ready, until the scene has slid in under it, so the clock doesn't flash up in between. During a song or the nap, taps are debounced: every tap resets a timer and only a tap that follows `tapDebounceSeconds` of quiet is acted on, so a flurry of taps cannot dismiss the song. Taps while the speaker is getting ready count too, and a song can't be tapped away until it has played `songGraceSeconds`. Only one finger is tracked: if a second finger or a palm lands while one is down, that touch does nothing (it still resets the debounce timer). Ending the nap needs a still, one-finger hold of `grownUpHoldSeconds`; shorter holds are ordinary taps.

**Tap log:** every touch is written to `logs/taps-YYYY-MM-DD.csv` next to the app (`~/PiClock/logs` on the Pi; deploys leave it alone, and files older than 30 days are deleted). Each row has the time to the millisecond, the pointer id and type, where the finger lifted, how long it was held and how far it moved, the time since the previous tap, how far into the song it was, what was on screen (`clock`, `picker`, `starting`, `moving`, `song`, `nap`) and what the clock did with it (`opened picker`, `picked bus`, `ended song`, `ignored: debounce`, `ignored: song grace period`, `ignored: more than one finger`, …). A second finger landing gets its own `press` row, and song starts and ends and naps are logged too, so a burst of taps can be lined up with what was playing. To fetch the logs:

```powershell
scp mgibson@192.168.7.113:~/PiClock/logs/*.csv .
```

`animation` picks the scene for a song: `bus` (the default), `rainbow`, `spider`, `head` or `ball`. The picker shows one button per scene: the bus first (always, so it drives silently even without an MP3), then the others in the order songs.json first names them, up to five.

Each button picks a random song for its scene (never the same one twice in a row) and the bus animation adapts to the trimmed length (`end`, or the file length, minus `start`), so the bus's exit drive lands when the music actually stops. To find a silent tail: `ffmpeg -i song.mp3 -af silencedetect=n=-40dB:d=0.5 -f null -`. Songs listed but missing on the Pi are skipped with a note on stderr (`journalctl -u piclock`). If the file is absent, every MP3 in `assets/` is a song with no offset. The fade is done by mpv's `afade` filter; note that it runs on the file's own clock, so the app starts the fade at the offset rather than at zero.

#### 8. Hue lights (optional)

With a Philips Hue Bridge (Pro or the older square bridge) on the same network, the lights in one room or zone turn school-bus yellow when the bus arrives, shimmer through shades of yellow while the song plays, and go back to exactly how they were (on/off, brightness, colour or white temperature) when it leaves. Without `assets/hue.json` nothing changes.

Pair once on the Pi. Find the bridge's IP in the Hue app (Settings > Bridges > ⓘ), run this, and press the round button on the bridge within 60 seconds:

```bash
sudo systemctl stop piclock
~/PiClock/PiClock --hue-pair 192.168.7.50 "Nursery"
sudo systemctl start piclock
```

It lists the bridge's rooms and zones and writes `~/PiClock/assets/hue.json`. That file holds the bridge key, so it is not in the repo and `deploy.ps1` never overwrites it. Leave the room name off to see the list first, then edit the file:

```jsonc
{
  "bridge": "192.168.7.50",
  "appKey": "…",               // from pairing
  "room": "Nursery",           // Hue room or zone name (case doesn't matter)
  "color": "#FFC20E",          // while the bus is on screen
  "brightness": 80,            // 1-100 %
  "transitionSeconds": 1.5,    // fade in both directions
  // Optional: while the song plays, each colour bulb drifts to a different shade and
  // brightness every few seconds. These are the defaults; "danceSeconds": 0 holds "color".
  "danceColors": ["#FFC20E", "#FFD700", "#FFB300", "#FFE45C", "#FFA000", "#FFF06A"],
  "danceSeconds": 2,
  "danceBrightnessMin": 45     // dance brightness is between this and "brightness"
}
```

In the rainbow scene the room follows the song instead: all the lights turn each colour together as it is sung (`HueCues` in `ILoveARainbow.cs`) and dance through the rainbow in between. White-only bulbs just change brightness. Any changes made to the lights while a song plays are overwritten when the bus leaves. Errors (bridge unreachable, room not found) go to `journalctl -u piclock`; the clock carries on without the lights.

#### 9. Christmas tree (optional)

A tree run by ESPHome (two-colour strings on an H-bridge: multicolour one way, white the other) can play along through Home Assistant. Every scene has its own cues, made from the same time table as its drawing (`TreeCues` in each scene's file):

- **Bus:** goes round from colour to white with the wheels, up and down with the people, cries with the babies, hushes for the mommies and beeps with the horn.
- **Rainbow:** swells with each colour and on "I love a rainbow", turns white on the "oh"s, dims for the clouds, shimmers faintly for the rain and fills back up with the sun.
- **Spider:** brightens as the spider climbs, shimmers white for the rain and fills with colour for the sun.
- **Head, Shoulders:** a swell for every touch, multicolour and white in turn.
- **Up and Down:** as bright as the ball is high, leaning between colour and white side to side.

The tree's ESPHome config needs two API actions, `song_cue` (`white`, `peak`, `rest`, `rise_ms`, `fall_ms`, `twinkle`, `hold_s`, all `int`) and `song_end`. The tree shows the cues on top of its normal look and fades back by itself when the song ends or the cues stop. A tree that is off stays off.

In Home Assistant, make a long-lived access token (your profile > Security), then create `~/PiClock/assets/tree.json` on the Pi, `chmod 600` it and restart the service. It holds the token, so it is not in the repo and `deploy.ps1` never overwrites it. Without it nothing changes.

```jsonc
{
  "homeAssistant": "http://192.168.7.60:8123",   // your Home Assistant address
  "token": "…",
  "device": "xmas_tree",       // the ESPHome name, with _ for -
  "leadMs": 100                // send cues this early; raise it if the tree lags the song
}
```

Errors (Home Assistant unreachable, bad token) go to `journalctl -u piclock`.

#### 10. Spotify songs (optional)

Spotify songs are played by **Spotify Soloist**, Spotify's headless Connect player. It streams into PipeWire like mpv does, so the music reaches the Echo over the same Bluetooth link, and PiClock drives it over Soloist's local WebSocket API (play this track, start here, pause). PiClock holds no Spotify secrets. Needs Spotify Premium.

1. In the [Spotify for Developers dashboard](https://developer.spotify.com/dashboard), open **Spotify Soloist API Key**, accept the terms and generate a key. Keep it private.
2. Download the **arm64** build from Soloist's [downloads page](https://developer.spotify.com/documentation/soloist/reference/downloads-and-updates) (Spotify asks that the binary not be redistributed, so it is not in this repo) and put it on the Pi:

```bash
mkdir -p ~/soloist && tar -xzf soloist_release_arm64.tar.gz -C ~/soloist
~/soloist/soloist --version
```

3. Keep the key in a file only you can read. This asks for it without echoing it, so it stays out of the shell history:

```bash
mkdir -p ~/.config/soloist && chmod 700 ~/.config/soloist
install -m 600 /dev/null ~/.config/soloist/env
read -rs -p "Soloist API key: " k && printf 'SOLOIST_API_KEY=%s\n' "$k" > ~/.config/soloist/env && unset k && echo
```

4. Run it as a *user* service, so it shares the PipeWire session with the Bluetooth sink:

```bash
mkdir -p ~/.config/systemd/user
cat > ~/.config/systemd/user/soloist.service << 'EOF'
[Unit]
Description=Spotify Soloist (Spotify Connect player for PiClock)
After=pipewire.service wireplumber.service

[Service]
EnvironmentFile=%h/.config/soloist/env
ExecStart=%h/soloist/soloist --device-name PiClock --api-key ${SOLOIST_API_KEY} --ws 127.0.0.1:9090
Restart=on-failure
RestartSec=10
# Exit code 10 = this build has expired; download a newer one
RestartPreventExitStatus=10

[Install]
WantedBy=default.target
EOF
systemctl --user daemon-reload
systemctl --user enable --now soloist
sudo loginctl enable-linger $USER     # start it at boot, before anyone logs in
```

5. Pair it once: on a phone on the same Wi-Fi, open Spotify, tap the devices icon and pick **PiClock**. Soloist stores the login in `~/.local/share/soloist` and restores it on every restart.

Check it with `journalctl --user -u soloist -f`. If PiClock cannot reach Soloist or it is not paired, the scene still plays and the reason goes to `journalctl -u piclock`.

**Soloist builds expire 90 days after they are built.** When the service stops with exit code 10, download the new arm64 build, replace `~/soloist/soloist` and `systemctl --user restart soloist`.

Notes:
- `start`/`end` work for Spotify songs; `fadeIn`, `fadeOut` and `gain` do not. `"volume"` in the `spotify` section (1-100) sets Soloist's volume before each play.
- Without `end`, the scene's length comes from Soloist once the track loads (the scene starts assuming 3 minutes and adjusts).
- A play starts from the song's beginning and then jumps to `start`, so a fraction of a second of the intro can be heard.
- Spotify playing on the Echo *itself* (through Alexa) still takes the Echo off Bluetooth; Soloist avoids that by playing through the Pi.

#### 11. Remote control (optional)

With `"remote": { "listen": "http://127.0.0.1:8091/" }` in `assets/songs.json`, another service on the Pi can play songs without a tap. There is no login, so leave it on `127.0.0.1`; `""` turns it off.

| Method | Path | |
|---|---|---|
| GET | `/state` | What's on screen, the scenes, whether the TV is on, time left in the nap |
| POST | `/play?scene=bus` | Play that scene's song. Add `&overrideTv=true` to play while the TV is on, `&overrideNap=true` to end a nap first |
| POST | `/tv-override?on=true` | "Play over the TV": taps and songs work while the TV is on, until `on=false`, the TV turns off or the clock restarts |
| POST | `/stop` | End the song |
| POST | `/end-nap` | End the nap and clear the play count |

A request the clock turns down answers 409 with `{ "ok": false, "reason": "tv" | "nap" | "busy" | "scene" | "idle", "error": "…" }`. Remote plays count towards the nap like taps do.

```bash
curl -X POST 'http://127.0.0.1:8091/play?scene=bus'
```

#### 12. Publish and copy (manual alternative to deploy.ps1)


```bash
# On Windows
dotnet publish -c Release -r linux-arm64 --self-contained true
scp -r bin/Release/net8.0/linux-arm64/publish/* user@pi-ip:~/PiClock/

# On the Pi
chmod +x ~/PiClock/PiClock
~/PiClock/PiClock --kiosk
```

## Project Structure

```
PiClock/
├── Controls/
│   ├── AnalogClock.cs           # Analog clock face with diamond hands
│   ├── SevenSegmentDigit.cs     # Seven-segment digit renderer (0-9)
│   ├── SixteenSegmentChar.cs    # Sixteen-segment character renderer (A-Z, 0-9)
│   ├── ColonDisplay.cs          # Blinking colon between HH and MM
│   ├── ChristmasFace.cs         # December clock face: snowmen, penguins, flurries
│   ├── RunningMouse.cs          # Animated mouse with personality
│   ├── SongScene.cs             # Base for song scenes: play/stop, song length, shared sky/sun/clouds/grass
│   ├── WheelsOnTheBus.cs        # Bus scene, timing derived from the song length
│   ├── ILoveARainbow.cs         # Rainbow scene: paints in, shimmers, wipes away at the song's end
│   ├── ItsyBitsySpider.cs       # Spider scene: climb, rain, sun, climb again, verse by verse
│   ├── HeadShouldersKneesToes.cs # Kid touching each body part, speeding up with the song
│   ├── UpAndDown.cs             # Beach ball doing the song's moves (up, down, sway, turn, low)
│   ├── SongPicker.cs            # Animated scene buttons shown after a tap
│   └── NapCountdown.cs          # Sleeping bus + shrinking bar shown during the nap
├── Audio/
│   ├── SongLibrary.cs           # songs.json loader, random pick per scene without repeats
│   ├── SpotifyPlayer.cs         # Spotify songs via Spotify Soloist's local WebSocket API
│   └── PlayLimiter.cs           # "3 plays in 5 minutes → 10 minute nap" rule
├── Lights/
│   ├── HueLights.cs             # Hue CLIP v2: room goes bus-yellow, then restored
│   ├── HuePairing.cs            # `PiClock --hue-pair <ip> "Room"` → assets/hue.json
│   └── TreeLights.cs            # Christmas tree: a scene's cues, through Home Assistant
├── Remote/
│   └── RemoteServer.cs          # Local HTTP API: play, stop, end the nap
├── ViewModels/
│   ├── ViewModelBase.cs         # INotifyPropertyChanged base
│   └── ClockViewModel.cs        # Clock logic, mode toggle, 500ms timer
├── Views/
│   ├── MainWindow.axaml         # Layout — analog/digital/calendar + bus overlay
│   └── MainWindow.axaml.cs      # Kiosk mode, tap/swipe handling, mpv + Bluetooth audio
├── App.axaml / App.axaml.cs     # Application entry, dark theme
├── Program.cs                   # Main entry point
├── assets/songs.json            # Song list (offset/fade per song) + nap settings
├── play-audio.sh                # mpv wrapper with the PipeWire environment
├── PiClock.csproj               # .NET 8 + Avalonia 11
└── deploy.ps1                   # One-command publish & deploy to Pi

On the Pi only (not in the repo):
~/PiClock/assets/*.mp3
~/PiClock/assets/hue.json        (optional, written by --hue-pair)
~/PiClock/assets/tree.json       (optional, Home Assistant token for the Christmas tree)
~/soloist/soloist                (optional, Spotify Soloist arm64 build)
~/.config/soloist/env            (Soloist API key, mode 600)
~/.config/systemd/user/soloist.service
~/.config/wireplumber/wireplumber.conf.d/50-bluez-roles.conf
~/.config/wireplumber/wireplumber.conf.d/51-bluez-no-suspend.conf
```

## Hardware

- Raspberry Pi 5 (with 5A USB-C power supply)
- WaveShare 8-DSI-TOUCH-A (8" 1280×800 capacitive touchscreen)
- Philips Hue Bridge Pro (optional) for the bus-coloured lights
- Amazon Echo Studio as the Bluetooth speaker (any A2DP speaker works; change the MAC in `MainWindow.axaml.cs`)
- Raspberry Pi OS (64-bit, Bookworm) with Wayland/labwc, PipeWire + WirePlumber

## License

MIT
